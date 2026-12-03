using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Threading.Channels;

namespace Nectarinia;

public sealed record AchievementState(
    string Id, bool Achieved, uint UnlockTime, bool Hidden, bool Protected, string Name, string Description,
    string Icon, string IconGray);

/// <summary>Un Nectarinia.Worker.exe en marcha para un juego (hace idle mientras vive).</summary>
public sealed class WorkerProcess : IAsyncDisposable
{
    private readonly Process _process;
    private readonly Channel<string> _lines = Channel.CreateUnbounded<string>();
    private readonly SemaphoreSlim _lock = new(1, 1);
    private int _disposed;

    public uint AppId { get; }

    private WorkerProcess(uint appId, Process process)
    {
        AppId = appId;
        _process = process;
    }

    public static async Task<WorkerProcess> StartAsync(uint appId)
    {
        var exe = IdleService.WorkerExe;
        if (!File.Exists(exe)) throw new FileNotFoundException("No se encontró Nectarinia.Worker.exe junto a la aplicación.", exe);

        var psi = new ProcessStartInfo(exe, appId.ToString(CultureInfo.InvariantCulture))
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardInputEncoding = new UTF8Encoding(false),
            WorkingDirectory = AppContext.BaseDirectory,
        };
        psi.Environment.Remove("SteamAppId");

        var process = Process.Start(psi) ?? throw new InvalidOperationException("No se pudo iniciar el worker.");
        var worker = new WorkerProcess(appId, process);
        worker.StartReading();

        var first = await worker.ReadLineAsync(TimeSpan.FromSeconds(20));
        if (first == "READY") return worker;

        await worker.DisposeAsync();
        throw new InvalidOperationException(first is not null && first.StartsWith("ERROR\t", StringComparison.Ordinal)
            ? first[6..]
            : "El worker no respondió.");
    }

    private void StartReading() => _ = Task.Run(async () =>
    {
        try
        {
            string? line;
            while ((line = await _process.StandardOutput.ReadLineAsync()) != null)
                await _lines.Writer.WriteAsync(line);
        }
        catch { /* proceso terminado */ }
        finally { _lines.Writer.TryComplete(); }
    });

    private async Task<string?> ReadLineAsync(TimeSpan timeout)
    {
        using var cts = new CancellationTokenSource(timeout);
        try { return await _lines.Reader.ReadAsync(cts.Token); }
        catch (OperationCanceledException) { return null; }
        catch (ChannelClosedException) { return null; }
    }

    private async Task<List<string>> RequestAsync(string command, Func<string, bool> isLast, TimeSpan timeout)
    {
        await _lock.WaitAsync();
        try
        {
            await _process.StandardInput.WriteLineAsync(command);
            await _process.StandardInput.FlushAsync();
            var result = new List<string>();
            while (true)
            {
                var line = await ReadLineAsync(timeout) ?? throw new TimeoutException("El worker no respondió a tiempo.");
                result.Add(line);
                if (isLast(line)) return result;
            }
        }
        finally { _lock.Release(); }
    }

    private static void ThrowIfError(string line)
    {
        if (line.StartsWith("ERR", StringComparison.Ordinal))
            throw new InvalidOperationException(line.Length > 4 ? line[4..] : "Error desconocido.");
    }

    public async Task<List<AchievementState>> GetAchievementsAsync()
    {
        var lines = await RequestAsync("ACH", l => l == "END" || l.StartsWith("ERR", StringComparison.Ordinal), TimeSpan.FromSeconds(30));
        ThrowIfError(lines[^1]);

        var list = new List<AchievementState>();
        foreach (var line in lines)
        {
            var p = line.Split('\t');
            if (p.Length < 10 || p[0] != "A") continue;
            list.Add(new AchievementState(
                p[1], p[2] == "1",
                uint.TryParse(p[3], NumberStyles.None, CultureInfo.InvariantCulture, out var t) ? t : 0,
                p[4] == "1", p[5] == "1", p[6], p[7], p[8], p[9]));
        }
        return list;
    }

    public async Task SetAchievementAsync(string id, bool unlocked)
    {
        var lines = await RequestAsync($"SET\t{id}\t{(unlocked ? 1 : 0)}", _ => true, TimeSpan.FromSeconds(10));
        ThrowIfError(lines[0]);
    }

    public async Task StoreAsync()
    {
        var lines = await RequestAsync("STORE", _ => true, TimeSpan.FromSeconds(10));
        ThrowIfError(lines[0]);
    }

    /// <summary>Cierra stdin para que el worker salga limpio; si no responde, lo mata.</summary>
    public void BeginStop()
    {
        try { _process.StandardInput.Close(); } catch { /* ya cerrado */ }
    }

    public void Kill()
    {
        try { if (!_process.HasExited) _process.Kill(); } catch { /* ya terminó */ }
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1) return;
        BeginStop();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        try { await _process.WaitForExitAsync(cts.Token); }
        catch (OperationCanceledException) { Kill(); }
        _process.Dispose();
    }

    public bool WaitForExit(int milliseconds)
    {
        try { return _process.WaitForExit(milliseconds); } catch { return true; }
    }
}
