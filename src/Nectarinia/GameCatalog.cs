using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Nectarinia.Core;

namespace Nectarinia;

public sealed record GameInfo(uint AppId, string Name);

/// <summary>
/// Construye la lista de juegos de tu cuenta: candidatos (lista pública de SAM + juegos instalados
/// + AppIDs añadidos a mano) filtrados por los que Steam dice que posees. La consulta a Steam la hace
/// un worker de corta vida, así la interfaz nunca carga steamclient64.dll.
/// </summary>
public static partial class GameCatalog
{
    private const string ListUrl = "https://gib.me/sam/games.xml";
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20) };

    private static string CachedListPath => Path.Combine(IdleNames.DataDir, "games.xml");
    private static string ExtraIdsPath => Path.Combine(IdleNames.DataDir, "extra-appids.txt");

    // Herramientas que Steam marca como "poseídas" pero no son juegos.
    private static readonly HashSet<uint> Ignored = [7, 228980, 1070560, 1391110, 1628350, 1493710, 2180100];

    public static async Task<List<GameInfo>> LoadAsync(Action<string> progress)
    {
        var candidates = new HashSet<uint>();

        progress("Descargando lista de juegos…");
        foreach (var (id, type) in await GetKnownGamesAsync())
            if (type != "junk") candidates.Add(id);
        foreach (var id in GetInstalledAppIds()) candidates.Add(id);
        foreach (var id in LoadExtraIds()) candidates.Add(id);
        candidates.ExceptWith(Ignored);

        progress($"Comprobando {candidates.Count:N0} juegos en tu cuenta…");
        var result = await QueryOwnedAsync(candidates);
        result.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
        return result;
    }

    /// <summary>Pregunta a Steam (vía worker) cuáles de estos AppIDs posee el usuario.</summary>
    public static async Task<List<GameInfo>> QueryOwnedAsync(IEnumerable<uint> appIds)
    {
        var exe = IdleService.WorkerExe;
        if (!File.Exists(exe)) throw new FileNotFoundException("No se encontró Nectarinia.Worker.exe.", exe);

        var listFile = Path.Combine(Path.GetTempPath(), $"nectarinia-{Environment.ProcessId}-{Guid.NewGuid():N}.txt");
        await File.WriteAllLinesAsync(listFile, appIds.Select(i => i.ToString(CultureInfo.InvariantCulture)));
        try
        {
            var psi = new ProcessStartInfo(exe)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                StandardOutputEncoding = Encoding.UTF8,
                WorkingDirectory = AppContext.BaseDirectory,
            };
            psi.ArgumentList.Add("--owned");
            psi.ArgumentList.Add(listFile);
            psi.Environment.Remove("SteamAppId");

            using var process = Process.Start(psi) ?? throw new InvalidOperationException("No se pudo iniciar el worker.");
            var output = await process.StandardOutput.ReadToEndAsync();
            await process.WaitForExitAsync();

            var games = new List<GameInfo>();
            foreach (var line in output.Split('\n', StringSplitOptions.TrimEntries))
            {
                if (line.StartsWith("ERROR\t", StringComparison.Ordinal)) throw new InvalidOperationException(line[6..]);
                var p = line.Split('\t');
                if (p.Length == 3 && p[0] == "G" && uint.TryParse(p[1], NumberStyles.None, CultureInfo.InvariantCulture, out var id))
                    games.Add(new GameInfo(id, p[2]));
            }
            return games;
        }
        finally
        {
            try { File.Delete(listFile); } catch { /* temporal */ }
        }
    }

    private static async Task<List<(uint Id, string Type)>> GetKnownGamesAsync()
    {
        string? xml = null;
        try
        {
            // La lista cambia poco: si la caché tiene menos de un día, ni se descarga.
            if (File.Exists(CachedListPath) && DateTime.Now - File.GetLastWriteTime(CachedListPath) < TimeSpan.FromDays(1))
                xml = await File.ReadAllTextAsync(CachedListPath);
            else
            {
                xml = await Http.GetStringAsync(ListUrl);
                Directory.CreateDirectory(IdleNames.DataDir);
                await File.WriteAllTextAsync(CachedListPath, xml);
            }
        }
        catch
        {
            if (File.Exists(CachedListPath)) xml = await File.ReadAllTextAsync(CachedListPath);
        }

        var list = new List<(uint, string)>();
        if (xml is null) return list;
        try
        {
            foreach (var game in XDocument.Parse(xml).Root?.Elements("game") ?? [])
            {
                if (uint.TryParse(game.Value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var id))
                    list.Add((id, (string?)game.Attribute("type") is { Length: > 0 } t ? t : "normal"));
            }
        }
        catch { /* lista corrupta: seguimos con lo demás */ }
        return list;
    }

    private static IEnumerable<uint> GetInstalledAppIds()
    {
        var steamDir = SteamClient.GetInstallPath();
        if (steamDir is null) yield break;

        var libraries = new List<string> { steamDir };
        var vdf = Path.Combine(steamDir, "steamapps", "libraryfolders.vdf");
        if (File.Exists(vdf))
        {
            foreach (Match m in LibraryPathRegex().Matches(File.ReadAllText(vdf)))
                libraries.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
        }

        foreach (var lib in libraries.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var apps = Path.Combine(lib, "steamapps");
            if (!Directory.Exists(apps)) continue;
            foreach (var file in Directory.EnumerateFiles(apps, "appmanifest_*.acf"))
            {
                var name = Path.GetFileNameWithoutExtension(file)["appmanifest_".Length..];
                if (uint.TryParse(name, NumberStyles.None, CultureInfo.InvariantCulture, out var id)) yield return id;
            }
        }
    }

    public static IEnumerable<uint> LoadExtraIds()
    {
        if (!File.Exists(ExtraIdsPath)) return [];
        return File.ReadAllLines(ExtraIdsPath)
            .Select(l => uint.TryParse(l.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : 0)
            .Where(id => id != 0);
    }

    public static void SaveExtraId(uint appId)
    {
        Directory.CreateDirectory(IdleNames.DataDir);
        if (!LoadExtraIds().Contains(appId))
            File.AppendAllText(ExtraIdsPath, appId.ToString(CultureInfo.InvariantCulture) + Environment.NewLine);
    }

    [GeneratedRegex("\"path\"\\s+\"([^\"]+)\"")]
    private static partial Regex LibraryPathRegex();
}
