// Nectarinia.Worker — tres modos:
//
//   Nectarinia.Worker <appid> --idle [--minutes <n>]
//       Idle independiente: suma horas hasta que se le pida parar (evento con nombre
//       Local\Nectarinia.Stop.<appid>), se cumpla el tiempo elegido o se cierre Steam.
//       Sobrevive al cierre de la interfaz. Salida: READY | ALREADY | ERROR\t<msg>
//
//   Nectarinia.Worker <appid>
//       Modo interactivo (logros) por stdin/stdout, una línea por mensaje, campos con tabulador:
//         -> (al arrancar)  READY | ERROR\t<msg>
//         <- ACH            -> A\t<id>\t<0|1>\t<unix>\t<oculto>\t<protegido>\t<nombre>\t<desc>\t<icono>\t<iconoGris> ... END
//         <- SET\t<id>\t<0|1>  -> OK | ERR\t<msg>
//         <- STORE          -> OK | ERR\t<msg>
//       Sale al cerrarse stdin.
//
//   Nectarinia.Worker --owned <archivo>
//       Lee AppIDs (uno por línea) y devuelve los que posee el usuario: G\t<id>\t<nombre> ... END

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using Nectarinia.Core;

var utf8 = new UTF8Encoding(false);
try { Console.OutputEncoding = utf8; Console.InputEncoding = utf8; } catch { /* sin consola */ }

if (args.Length == 2 && args[0] == "--owned")
    return RunOwned(args[1]);

if (args.Length < 1 || !uint.TryParse(args[0], NumberStyles.None, CultureInfo.InvariantCulture, out var appId) || appId == 0)
{
    Console.Error.WriteLine("Uso: Nectarinia.Worker <appid> [--idle [--minutes <n>]] | --owned <archivo>");
    return 1;
}

if (args.Length > 1 && args[1] == "--idle")
{
    var minutes = args.Length > 3 && args[2] == "--minutes"
        && int.TryParse(args[3], NumberStyles.None, CultureInfo.InvariantCulture, out var m) ? m : 0;
    return RunIdle(appId, minutes);
}
return RunInteractive(appId);

// ---------------------------------------------------------------------------------------------

static int RunIdle(uint appId, int minutes)
{
    using var mutex = new Mutex(true, IdleNames.Mutex(appId), out var created);
    if (!created)
    {
        Console.WriteLine("ALREADY");
        return 0;
    }

    using var stop = new EventWaitHandle(false, EventResetMode.ManualReset, IdleNames.StopEvent(appId));
    using var steam = new SteamClient();
    try { steam.Initialize(appId); }
    catch (Exception e)
    {
        Console.WriteLine("ERROR\t" + Clean(e.Message));
        return 2;
    }

    var stateFile = IdleNames.StateFile(appId);
    var started = DateTime.UtcNow;
    var until = minutes > 0 ? started.AddMinutes(minutes).Ticks : 0L;
    try { new IdleState(Environment.ProcessId, started.Ticks, until).Write(stateFile); }
    catch { /* solo informativo */ }

    Console.WriteLine("READY");
    Console.Out.Flush();

    try
    {
        // Se despierta cada 30 s (o justo al cumplirse el tiempo): vacía la cola de Steam
        // y comprueba que siga abierto.
        while (true)
        {
            // La interfaz puede cambiar o quitar el límite mientras tanto: se relee en cada vuelta.
            if (IdleState.TryRead(stateFile) is { } state) until = state.UntilTicks;

            var wait = TimeSpan.FromSeconds(30);
            if (until > 0)
            {
                var left = new DateTime(until, DateTimeKind.Utc) - DateTime.UtcNow;
                if (left <= TimeSpan.Zero) break;
                if (left < wait) wait = left;
            }
            if (stop.WaitOne(wait)) break;

            steam.RunCallbacks();
            if (!SteamClient.IsSteamRunning()) break;
        }
    }
    finally
    {
        try { File.Delete(stateFile); } catch { /* da igual */ }
        mutex.ReleaseMutex();
    }
    return 0;
}

static int RunOwned(string listPath)
{
    using var steam = new SteamClient();
    try { steam.Initialize(0); }
    catch (Exception e)
    {
        Console.WriteLine("ERROR\t" + Clean(e.Message));
        return 2;
    }

    var sb = new StringBuilder();
    foreach (var line in File.ReadLines(listPath))
    {
        if (!uint.TryParse(line.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var id) || id == 0) continue;
        if (!steam.IsSubscribedApp(id)) continue;
        var name = steam.GetAppData(id, "name");
        sb.Append("G\t").Append(id.ToString(CultureInfo.InvariantCulture)).Append('\t')
          .Append(Clean(string.IsNullOrWhiteSpace(name) ? $"App {id}" : name)).Append('\n');
    }
    sb.Append("END");
    Console.WriteLine(sb.ToString());
    return 0;
}

static int RunInteractive(uint appId)
{
    using var steam = new SteamClient();
    try { steam.Initialize(appId); }
    catch (Exception e)
    {
        Console.WriteLine("ERROR\t" + Clean(e.Message));
        return 2;
    }
    Console.WriteLine("READY");

    var inbox = new BlockingCollection<string?>();
    new Thread(() =>
    {
        try
        {
            string? line;
            while ((line = Console.ReadLine()) != null) inbox.Add(line);
        }
        catch { /* stdin cerrado */ }
        inbox.Add(null);
    }) { IsBackground = true }.Start();

    string? language = null;
    var steamCheck = Stopwatch.StartNew();

    while (true)
    {
        if (inbox.TryTake(out var line, 1000))
        {
            if (line is null) break;
            try { Handle(line); }
            catch (Exception e) { Console.WriteLine("ERR\t" + Clean(e.Message)); }
        }

        steam.RunCallbacks();

        if (steamCheck.Elapsed > TimeSpan.FromSeconds(30))
        {
            steamCheck.Restart();
            if (!SteamClient.IsSteamRunning()) break;
        }
    }
    return 0;

    void Handle(string line)
    {
        var parts = line.TrimStart('﻿').Split('\t'); // algunos shells envían BOM
        switch (parts[0])
        {
            case "ACH":
            {
                if (!steam.LoadUserStats(TimeSpan.FromSeconds(15)))
                {
                    Console.WriteLine("ERR\tNo se pudieron cargar las estadísticas del juego.");
                    return;
                }
                language ??= steam.GetCurrentGameLanguage();
                var defs = AchievementSchema.Load(appId, language);
                if (defs.Count == 0)
                {
                    Console.WriteLine("ERR\tEste juego no tiene logros (o Steam aún no ha descargado su esquema).");
                    return;
                }
                var sb = new StringBuilder();
                foreach (var d in defs)
                {
                    steam.GetAchievement(d.Id, out var achieved, out var unlockTime);
                    sb.Append("A\t").Append(Clean(d.Id))
                      .Append('\t').Append(achieved ? '1' : '0')
                      .Append('\t').Append(unlockTime.ToString(CultureInfo.InvariantCulture))
                      .Append('\t').Append(d.Hidden ? '1' : '0')
                      .Append('\t').Append(d.IsProtected ? '1' : '0')
                      .Append('\t').Append(Clean(d.Name))
                      .Append('\t').Append(Clean(d.Description))
                      .Append('\t').Append(Clean(d.Icon))
                      .Append('\t').Append(Clean(d.IconGray))
                      .Append('\n');
                }
                sb.Append("END");
                Console.WriteLine(sb.ToString());
                return;
            }
            case "SET" when parts.Length >= 3:
                Console.WriteLine(steam.SetAchievement(parts[1], parts[2] == "1")
                    ? "OK"
                    : "ERR\tSteam rechazó el cambio de " + Clean(parts[1]));
                return;
            case "STORE":
                Console.WriteLine(steam.StoreStats() ? "OK" : "ERR\tSteam no pudo guardar los cambios.");
                return;
            case "PING":
                Console.WriteLine("PONG");
                return;
            default:
                Console.WriteLine("ERR\tComando desconocido: " + Clean(parts[0]));
                return;
        }
    }
}

static string Clean(string s) => s.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
