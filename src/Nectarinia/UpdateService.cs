using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;

namespace Nectarinia;

/// <summary>Consulta la última versión publicada en GitHub. No envía ningún dato del usuario.</summary>
public static class UpdateService
{
    public const string RepoUrl = "https://github.com/miguelacaceresrios/Nectarinia";
    public const string ReleasesUrl = RepoUrl + "/releases/latest";
    private const string ApiUrl = "https://api.github.com/repos/miguelacaceresrios/Nectarinia/releases/latest";

    public static Version Current { get; } =
        typeof(UpdateService).Assembly.GetName().Version is { } v ? new Version(v.Major, v.Minor, v.Build) : new Version(0, 0, 0);

    public sealed record Release(Version Version, string Url);

    /// <summary>Devuelve la versión publicada si es más nueva que la instalada; null si no hay o si falla.</summary>
    public static async Task<Release?> CheckAsync(CancellationToken ct = default)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd($"Nectarinia/{Current}");
        http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");

        using var response = await http.GetAsync(ApiUrl, ct);
        if (!response.IsSuccessStatusCode) return null; // 404: aún no hay ningún release
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var json = await JsonDocument.ParseAsync(stream, cancellationToken: ct);

        var tag = json.RootElement.GetProperty("tag_name").GetString() ?? "";
        if (!Version.TryParse(tag.TrimStart('v', 'V'), out var latest)) return null;
        var url = json.RootElement.TryGetProperty("html_url", out var u) ? u.GetString() ?? ReleasesUrl : ReleasesUrl;
        return latest > Current ? new Release(latest, url) : null;
    }

    public static void OpenInBrowser(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch { /* sin navegador predeterminado: no hay nada más que hacer */ }
    }
}
