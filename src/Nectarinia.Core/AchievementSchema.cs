using System.Globalization;
using System.Text;

namespace Nectarinia.Core;

public sealed record AchievementDefinition(
    string Id, string Name, string Description, bool Hidden, int Permission, string Icon, string IconGray)
{
    /// <summary>Los logros con permiso (bits 0-1) solo los puede tocar el servidor del juego.</summary>
    public bool IsProtected => (Permission & 3) != 0;
}

/// <summary>
/// Lee appcache\stats\UserGameStatsSchema_{appid}.bin (KeyValues binario de Valve),
/// que Steam descarga al pedir las estadísticas de un juego.
/// </summary>
public static class AchievementSchema
{
    public static List<AchievementDefinition> Load(uint appId, string language)
    {
        var result = new List<AchievementDefinition>();
        var steamDir = SteamClient.GetInstallPath();
        if (steamDir is null) return result;

        var path = Path.Combine(steamDir, "appcache", "stats", $"UserGameStatsSchema_{appId}.bin");
        if (!File.Exists(path)) return result;

        KvNode root;
        try
        {
            using var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var reader = new BinaryReader(stream);
            root = new KvNode { Children = ReadChildren(reader) };
        }
        catch (Exception) { return result; }

        var stats = root[appId.ToString(CultureInfo.InvariantCulture)]?["stats"];
        if (stats?.Children is null) return result;

        foreach (var stat in stats.Children)
        {
            var type = GetStatType(stat);
            if (type is not (4 or 5)) continue; // Achievements / GroupAchievements
            if (stat.Children is null) continue;

            foreach (var bits in stat.Children.Where(c => c.Name.Equals("bits", StringComparison.OrdinalIgnoreCase)))
            {
                if (bits.Children is null) continue;
                foreach (var bit in bits.Children)
                {
                    var id = bit["name"]?.Str ?? "";
                    if (id.Length == 0) continue;
                    var display = bit["display"];
                    result.Add(new AchievementDefinition(
                        id,
                        Localized(display?["name"], language, id),
                        Localized(display?["desc"], language, ""),
                        (display?["hidden"]?.Int ?? 0) != 0,
                        bit["permission"]?.Int ?? 0,
                        display?["icon"]?.Str ?? "",
                        display?["icon_gray"]?.Str ?? ""));
                }
            }
        }
        return result;
    }

    private static int GetStatType(KvNode stat)
    {
        var typeNode = stat["type"];
        if (typeNode?.Value is string s)
        {
            switch (s.ToLowerInvariant())
            {
                case "achievements": return 4;
                case "groupachievements": return 5;
                case "int" or "integer": return 1;
                case "float": return 2;
                case "avgrate" or "averagerate": return 3;
            }
            if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n)) return n;
        }
        return stat["type_int"]?.Int ?? typeNode?.Int ?? 0;
    }

    private static string Localized(KvNode? node, string language, string fallback)
    {
        if (node is null) return fallback;
        if (node[language]?.Str is { Length: > 0 } a) return a;
        if (node["english"]?.Str is { Length: > 0 } b) return b;
        if (node.Value is string { Length: > 0 } c) return c;
        return fallback;
    }

    // --- KeyValues binario --------------------------------------------------------------------

    private sealed class KvNode
    {
        public string Name = "";
        public object? Value;
        public List<KvNode>? Children;

        public KvNode? this[string key]
            => Children?.FirstOrDefault(c => c.Name.Equals(key, StringComparison.OrdinalIgnoreCase));

        public string? Str => Value switch
        {
            null => null,
            string s => s,
            IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
            _ => Value.ToString(),
        };

        public int Int => Value switch
        {
            int i => i,
            uint u => (int)u,
            ulong l => (int)l,
            float f => (int)f,
            string s when int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var x) => x,
            string s when bool.TryParse(s, out var b) => b ? 1 : 0,
            _ => 0,
        };
    }

    private static List<KvNode> ReadChildren(BinaryReader r)
    {
        var list = new List<KvNode>();
        var stream = r.BaseStream;
        while (stream.Position < stream.Length)
        {
            var type = r.ReadByte();
            if (type == 8) break; // End

            var node = new KvNode { Name = ReadCString(r) };
            switch (type)
            {
                case 0: node.Children = ReadChildren(r); break;           // subárbol
                case 1: node.Value = ReadCString(r); break;               // string
                case 2: node.Value = r.ReadInt32(); break;                // int32
                case 3: node.Value = r.ReadSingle(); break;               // float
                case 4: case 6: node.Value = r.ReadUInt32(); break;       // pointer / color
                case 7: node.Value = r.ReadUInt64(); break;               // uint64
                default: throw new InvalidDataException($"Tipo KeyValue desconocido: {type}");
            }
            list.Add(node);
        }
        return list;
    }

    private static string ReadCString(BinaryReader r)
    {
        var bytes = new List<byte>(32);
        byte b;
        while ((b = r.ReadByte()) != 0) bytes.Add(b);
        return Encoding.UTF8.GetString(bytes.ToArray());
    }
}
