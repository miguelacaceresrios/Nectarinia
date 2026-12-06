using System.Globalization;

namespace Nectarinia.Core;

/// <summary>
/// Archivo de estado de un idle: "pid\ninicioUtcTicks\nfinUtcTicks" (fin 0 = sin límite).
/// Lo crea el worker al arrancar; la interfaz puede reescribir el fin para cambiar cuándo se para.
/// </summary>
public readonly record struct IdleState(int Pid, long StartTicks, long UntilTicks)
{
    public DateTime StartUtc => new(StartTicks, DateTimeKind.Utc);
    public DateTime? UntilUtc => UntilTicks > 0 ? new DateTime(UntilTicks, DateTimeKind.Utc) : null;

    public static IdleState? TryRead(string path)
    {
        try
        {
            var lines = File.ReadAllLines(path);
            if (lines.Length < 2
                || !int.TryParse(lines[0], NumberStyles.None, CultureInfo.InvariantCulture, out var pid)
                || !long.TryParse(lines[1], NumberStyles.None, CultureInfo.InvariantCulture, out var start))
                return null;
            long until = 0;
            if (lines.Length > 2) long.TryParse(lines[2], NumberStyles.None, CultureInfo.InvariantCulture, out until);
            return new IdleState(pid, start, until);
        }
        catch { return null; }
    }

    /// <summary>Se escribe en un temporal y se reemplaza, para que el otro proceso nunca lea un archivo a medias.</summary>
    public void Write(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, string.Join('\n',
            Pid.ToString(CultureInfo.InvariantCulture),
            StartTicks.ToString(CultureInfo.InvariantCulture),
            UntilTicks.ToString(CultureInfo.InvariantCulture)));
        File.Move(tmp, path, overwrite: true);
    }
}
