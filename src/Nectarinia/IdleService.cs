using System.Diagnostics;
using System.Globalization;
using Nectarinia.Core;

namespace Nectarinia;

/// <summary>
/// Controla los workers de idle, que viven por su cuenta (sobreviven al cierre de la interfaz).
/// El mutex con nombre de cada worker es la fuente de verdad de "este juego está en idle".
/// </summary>
public static class IdleService
{
    public static string WorkerExe => Path.Combine(AppContext.BaseDirectory, "Nectarinia.Worker.exe");

    public static bool IsIdling(uint appId)
    {
        if (!Mutex.TryOpenExisting(IdleNames.Mutex(appId), out var m)) return false;
        m.Dispose();
        return true;
    }

    /// <summary>Desde cuándo está en idle un juego y, si tiene límite, cuándo se parará (hora local).</summary>
    public readonly record struct IdleInfo(DateTime Since, DateTime? Until);

    /// <summary>Juegos en idle ahora mismo.</summary>
    public static Dictionary<uint, IdleInfo> GetRunning()
    {
        var result = new Dictionary<uint, IdleInfo>();
        if (!Directory.Exists(IdleNames.StateDir)) return result;

        foreach (var file in Directory.EnumerateFiles(IdleNames.StateDir))
        {
            if (!uint.TryParse(Path.GetFileName(file), NumberStyles.None, CultureInfo.InvariantCulture, out var appId)) continue;
            if (!IsIdling(appId))
            {
                try { File.Delete(file); } catch { /* lo borrará otro */ }
                continue;
            }
            result[appId] = IdleState.TryRead(file) is { } state
                ? new IdleInfo(state.StartUtc.ToLocalTime(), state.UntilUtc?.ToLocalTime())
                : new IdleInfo(DateTime.Now, null);
        }
        return result;
    }

    /// <summary>Cambia cuándo se para un idle en marcha (null = sin límite). El worker lo nota en menos de 30 s.</summary>
    public static async Task<bool> SetLimitAsync(uint appId, DateTime? untilUtc)
    {
        var path = IdleNames.StateFile(appId);
        for (var attempt = 0; attempt < 5; attempt++)
        {
            if (IdleState.TryRead(path) is not { } state) return false;
            try
            {
                (state with { UntilTicks = untilUtc?.Ticks ?? 0 }).Write(path);
                return true;
            }
            catch (IOException) { await Task.Delay(60); } // el worker lo está leyendo justo ahora
        }
        return false;
    }

    /// <param name="limit">Tiempo tras el que el worker se para solo; null = hasta que se pare a mano.</param>
    public static async Task StartAsync(uint appId, TimeSpan? limit = null)
    {
        var exe = WorkerExe;
        if (!File.Exists(exe)) throw new FileNotFoundException("No se encontró Nectarinia.Worker.exe junto a la aplicación.", exe);

        var psi = new ProcessStartInfo(exe)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            WorkingDirectory = AppContext.BaseDirectory,
        };
        psi.ArgumentList.Add(appId.ToString(CultureInfo.InvariantCulture));
        psi.ArgumentList.Add("--idle");
        if (limit is { } l)
        {
            psi.ArgumentList.Add("--minutes");
            psi.ArgumentList.Add(Math.Max(1, (int)Math.Round(l.TotalMinutes)).ToString(CultureInfo.InvariantCulture));
        }
        psi.Environment.Remove("SteamAppId");

        using var process = Process.Start(psi) ?? throw new InvalidOperationException("No se pudo iniciar el worker.");
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        string? first;
        try { first = await process.StandardOutput.ReadLineAsync(cts.Token); }
        catch (OperationCanceledException) { first = null; }

        switch (first)
        {
            case "READY":
                return; // el proceso sigue vivo por su cuenta
            case "ALREADY":
                // Ya estaba en idle (otro clic se adelantó): se le aplica el tiempo pedido.
                if (limit is { } wanted) await SetLimitAsync(appId, DateTime.UtcNow + wanted);
                return;
            case not null when first.StartsWith("ERROR\t", StringComparison.Ordinal):
                throw new InvalidOperationException(first[6..]);
            default:
                try { process.Kill(); } catch { /* ya terminó */ }
                throw new InvalidOperationException("El worker no respondió.");
        }
    }

    public static async Task StopAsync(uint appId)
    {
        if (EventWaitHandle.TryOpenExisting(IdleNames.StopEvent(appId), out var stop))
        {
            using (stop) stop.Set();
        }

        // Espera a que suelte el mutex; si se resiste, se mata por PID.
        for (var i = 0; i < 30 && IsIdling(appId); i++) await Task.Delay(100);
        if (!IsIdling(appId)) return;

        try
        {
            var lines = await File.ReadAllLinesAsync(IdleNames.StateFile(appId));
            if (int.TryParse(lines[0], NumberStyles.None, CultureInfo.InvariantCulture, out var pid))
            {
                using var p = Process.GetProcessById(pid);
                if (p.ProcessName.StartsWith("Nectarinia.Worker", StringComparison.OrdinalIgnoreCase)) p.Kill();
            }
        }
        catch { /* ya no existe */ }
    }
}
