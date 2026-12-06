using System.Globalization;
using Microsoft.Win32;
using Nectarinia.Core;

namespace Nectarinia;

public readonly record struct PlayStat(int Minutes, long LastPlayed);

/// <summary>
/// Horas jugadas y última partida de cada juego, tal como las guarda Steam en
/// userdata\&lt;cuenta&gt;\config\localconfig.vdf. Solo lectura: nunca se modifica el archivo.
/// </summary>
public static class PlayStats
{
    public static Dictionary<uint, PlayStat> Load()
    {
        var result = new Dictionary<uint, PlayStat>();
        try
        {
            if (FindLocalConfig() is not { } path) return result;
            var root = Vdf.Parse(File.ReadAllText(path));
            var apps = root.Get("UserLocalConfigStore")?.Get("Software")?.Get("Valve")?.Get("Steam")?.Get("apps");
            if (apps is null) return result;

            foreach (var (key, node) in apps.Children)
            {
                if (!uint.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out var appId)) continue;
                var minutes = node.Int("Playtime") ?? node.Int("PlaytimeDisconnected") ?? 0;
                var last = node.Long("LastPlayed") ?? 0;
                if (minutes > 0 || last > 0) result[appId] = new PlayStat(minutes, last);
            }
        }
        catch { /* sin estadísticas la biblioteca se ordena por nombre */ }
        return result;
    }

    /// <summary>El localconfig.vdf de la cuenta con sesión iniciada (o el más reciente si Steam está cerrado).</summary>
    private static string? FindLocalConfig()
    {
        if (SteamClient.GetInstallPath() is not { } steam) return null;
        var userdata = Path.Combine(steam, "userdata");
        if (!Directory.Exists(userdata)) return null;

        if (Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam\ActiveProcess", "ActiveUser", null) is int user && user != 0)
        {
            var active = Path.Combine(userdata, ((uint)user).ToString(CultureInfo.InvariantCulture), "config", "localconfig.vdf");
            if (File.Exists(active)) return active;
        }
        return Directory.EnumerateDirectories(userdata)
            .Select(d => Path.Combine(d, "config", "localconfig.vdf"))
            .Where(File.Exists)
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .FirstOrDefault();
    }

    /// <summary>Lector mínimo del formato de texto VDF de Valve ("clave" "valor" y "clave" { ... }).</summary>
    private sealed class Vdf
    {
        public Dictionary<string, Vdf> Children { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, string> Values { get; } = new(StringComparer.OrdinalIgnoreCase);

        public Vdf? Get(string key) => Children.GetValueOrDefault(key);
        public int? Int(string key) => Values.TryGetValue(key, out var v) && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : null;
        public long? Long(string key) => Values.TryGetValue(key, out var v) && long.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : null;

        public static Vdf Parse(string text)
        {
            var root = new Vdf();
            var stack = new Stack<Vdf>();
            stack.Push(root);
            string? pendingKey = null;
            var i = 0;
            while (i < text.Length)
            {
                var c = text[i];
                if (char.IsWhiteSpace(c)) { i++; continue; }
                if (c == '/' && i + 1 < text.Length && text[i + 1] == '/') { while (i < text.Length && text[i] != '\n') i++; continue; }
                if (c == '{')
                {
                    var child = new Vdf();
                    if (pendingKey is not null) stack.Peek().Children[pendingKey] = child;
                    stack.Push(child);
                    pendingKey = null;
                    i++;
                    continue;
                }
                if (c == '}')
                {
                    if (stack.Count > 1) stack.Pop();
                    pendingKey = null;
                    i++;
                    continue;
                }
                if (c == '"')
                {
                    var sb = new System.Text.StringBuilder();
                    i++;
                    while (i < text.Length && text[i] != '"')
                    {
                        if (text[i] == '\\' && i + 1 < text.Length) { sb.Append(text[i + 1]); i += 2; continue; }
                        sb.Append(text[i++]);
                    }
                    i++; // comilla de cierre
                    if (pendingKey is null) pendingKey = sb.ToString();
                    else { stack.Peek().Values[pendingKey] = sb.ToString(); pendingKey = null; }
                    continue;
                }
                i++; // carácter inesperado: se ignora
            }
            return root;
        }
    }
}
