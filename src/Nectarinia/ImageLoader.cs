using System.Collections.Concurrent;
using Avalonia.Media.Imaging;
using Nectarinia.Core;

namespace Nectarinia;

/// <summary>
/// Carga imágenes pequeñas bajo demanda: primero la caché local de Steam, luego la nuestra en disco,
/// y si no, las descarga. Se decodifican ya reducidas para gastar poca memoria.
/// </summary>
public static class ImageLoader
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };
    private static readonly SemaphoreSlim Throttle = new(6, 6);
    private static readonly ConcurrentDictionary<string, Task<Bitmap?>> Pending = new();
    private static readonly string CacheDir = Path.Combine(IdleNames.DataDir, "img");
    private static readonly string? SteamLibraryCache =
        SteamClient.GetInstallPath() is { } s ? Path.Combine(s, "appcache", "librarycache") : null;

    /// <summary>Borra las imágenes descargadas (no toca la caché de Steam). Devuelve los bytes liberados.</summary>
    public static long ClearDiskCache()
    {
        long freed = 0;
        if (!Directory.Exists(CacheDir)) return 0;
        foreach (var f in Directory.EnumerateFiles(CacheDir))
        {
            try
            {
                var len = new FileInfo(f).Length;
                File.Delete(f);
                freed += len;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        return freed;
    }

    public static Task<Bitmap?> GetGameHeaderAsync(uint appId) =>
        Pending.GetOrAdd($"h{appId}", _ => LoadAsync(
            () => FindLocal(appId, "header.jpg", "library_header.jpg") ?? FindLegacyHeader(appId),
            Path.Combine(CacheDir, $"h{appId}.jpg"),
            $"https://cdn.cloudflare.steamstatic.com/steam/apps/{appId}/header.jpg",
            decodeWidth: 336));

    /// <summary>Portada vertical de la biblioteca de Steam (600x900).</summary>
    public static Task<Bitmap?> GetCoverAsync(uint appId) =>
        Pending.GetOrAdd($"c{appId}", _ => LoadAsync(
            () => FindLocal(appId, "library_600x900.jpg") ?? FindLegacyCover(appId),
            Path.Combine(CacheDir, $"c{appId}.jpg"),
            $"https://cdn.cloudflare.steamstatic.com/steam/apps/{appId}/library_600x900.jpg",
            decodeWidth: 300));

    /// <summary>Imagen panorámica de la biblioteca de Steam (para la cabecera de logros).</summary>
    public static Task<Bitmap?> GetHeroAsync(uint appId) =>
        Pending.GetOrAdd($"hero{appId}", _ => LoadAsync(
            () => FindLocal(appId, "library_hero.jpg"),
            Path.Combine(CacheDir, $"hero{appId}.jpg"),
            $"https://cdn.cloudflare.steamstatic.com/steam/apps/{appId}/library_hero.jpg",
            decodeWidth: 1280));

    /// <summary>Logo transparente del juego.</summary>
    public static Task<Bitmap?> GetLogoAsync(uint appId) =>
        Pending.GetOrAdd($"logo{appId}", _ => LoadAsync(
            () => FindLocal(appId, "logo.png"),
            Path.Combine(CacheDir, $"logo{appId}.png"),
            $"https://cdn.cloudflare.steamstatic.com/steam/apps/{appId}/logo.png",
            decodeWidth: 480));

    public static Task<Bitmap?> GetAchievementIconAsync(uint appId, string icon)
    {
        if (string.IsNullOrEmpty(icon)) return Task.FromResult<Bitmap?>(null);
        var safe = string.Concat(icon.Where(c => char.IsLetterOrDigit(c) || c is '.' or '_' or '-'));
        return Pending.GetOrAdd($"a{appId}/{safe}", _ => LoadAsync(
            () => null,
            Path.Combine(CacheDir, "ach", appId.ToString(), safe),
            $"https://cdn.cloudflare.steamstatic.com/steamcommunity/public/images/apps/{appId}/{icon}",
            decodeWidth: 64));
    }

    // Steam guarda las imágenes en librarycache\<appid>\ (a veces en subcarpetas con hash).
    private static string? FindLocal(uint appId, params string[] names)
    {
        if (SteamLibraryCache is null) return null;
        var dir = Path.Combine(SteamLibraryCache, appId.ToString());
        if (!Directory.Exists(dir)) return null;
        foreach (var name in names)
        {
            var direct = Path.Combine(dir, name);
            if (File.Exists(direct)) return direct;
            var nested = Directory.EnumerateFiles(dir, name, SearchOption.AllDirectories).FirstOrDefault();
            if (nested is not null) return nested;
        }
        return null;
    }

    private static string? FindLegacyCover(uint appId)
    {
        if (SteamLibraryCache is null) return null;
        var legacy = Path.Combine(SteamLibraryCache, $"{appId}_library_600x900.jpg");
        return File.Exists(legacy) ? legacy : null;
    }

    private static string? FindLegacyHeader(uint appId)
    {
        if (SteamLibraryCache is null) return null;
        var legacy = Path.Combine(SteamLibraryCache, $"{appId}_header.jpg");
        return File.Exists(legacy) ? legacy : null;
    }

    private static async Task<Bitmap?> LoadAsync(Func<string?> local, string cachePath, string url, int decodeWidth)
    {
        await Throttle.WaitAsync();
        try
        {
            var path = local();
            if (path is null && File.Exists(cachePath)) path = cachePath;
            if (path is null)
            {
                var bytes = await Http.GetByteArrayAsync(url);
                Directory.CreateDirectory(Path.GetDirectoryName(cachePath)!);
                await File.WriteAllBytesAsync(cachePath, bytes);
                path = cachePath;
            }
            return await Task.Run(() =>
            {
                using var stream = File.OpenRead(path);
                return Bitmap.DecodeToWidth(stream, decodeWidth, BitmapInterpolationMode.MediumQuality);
            });
        }
        catch
        {
            return null; // sin imagen: se muestra el marcador de posición
        }
        finally { Throttle.Release(); }
    }
}
