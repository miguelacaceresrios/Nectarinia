using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace Nectarinia.Core;

public sealed class SteamException(string message) : Exception(message);

/// <summary>
/// Puente mínimo con el cliente de Steam instalado (steamclient64.dll), igual que hace SAM.
/// Las interfaces de Steam son clases C++: se llaman a través de su vtable por índice.
/// Los índices están tomados de las interfaces que usa SAM (ISteamClient018, ISteamUserStats013, etc.).
/// </summary>
public sealed unsafe partial class SteamClient : IDisposable
{
    // --- Exports de steamclient64.dll ---------------------------------------------------------
    private static nint s_module;
    private static delegate* unmanaged<byte*, int*, nint> s_createInterface;
    private static delegate* unmanaged<int, CallbackMsg*, int*, byte> s_getCallback;
    private static delegate* unmanaged<int, byte> s_freeLastCallback;

    [StructLayout(LayoutKind.Sequential)]
    private struct CallbackMsg
    {
        public int User;
        public int Id;
        public nint Param;
        public int Size;
    }

    [LibraryImport("kernel32.dll", EntryPoint = "SetDllDirectoryW", StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetDllDirectory(string? path);

    [LibraryImport("kernel32.dll", EntryPoint = "LoadLibraryExW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    private static partial nint LoadLibraryEx(string path, nint file, uint flags);

    private const uint LoadWithAlteredSearchPath = 0x8;
    private const int UserStatsReceivedId = 1101;

    // --- Estado de la conexión ------------------------------------------------------------------
    private nint _client, _utils, _userIface, _stats, _apps1, _apps8;
    private int _pipe, _user;

    public uint AppId { get; private set; }

    public static string? GetInstallPath()
    {
        var path = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string
                   ?? Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath", null) as string
                   ?? Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam", "InstallPath", null) as string;
        if (string.IsNullOrWhiteSpace(path)) return null;
        path = Path.GetFullPath(path);
        return Directory.Exists(path) ? path : null;
    }

    public static bool IsSteamRunning()
    {
        var procs = Process.GetProcessesByName("steam");
        foreach (var p in procs) p.Dispose();
        return procs.Length > 0;
    }

    private static void LoadLibrary()
    {
        if (s_module != 0) return;
        if (!Environment.Is64BitProcess) throw new SteamException("Se requiere un proceso de 64 bits.");

        var dir = GetInstallPath() ?? throw new SteamException("No se encontró la instalación de Steam.");
        var dll = Path.Combine(dir, "steamclient64.dll");
        if (!File.Exists(dll)) throw new SteamException($"No existe {dll}.");

        SetDllDirectory(dir);
        var module = LoadLibraryEx(dll, 0, LoadWithAlteredSearchPath);
        if (module == 0)
            throw new SteamException($"No se pudo cargar steamclient64.dll (error {Marshal.GetLastPInvokeError()}).");

        s_createInterface = (delegate* unmanaged<byte*, int*, nint>)NativeLibrary.GetExport(module, "CreateInterface");
        s_getCallback = (delegate* unmanaged<int, CallbackMsg*, int*, byte>)NativeLibrary.GetExport(module, "Steam_BGetCallback");
        s_freeLastCallback = (delegate* unmanaged<int, byte>)NativeLibrary.GetExport(module, "Steam_FreeLastCallback");
        s_module = module;
    }

    /// <summary>Conecta con Steam. Con appId != 0, Steam muestra al usuario "jugando" a ese juego.</summary>
    public void Initialize(uint appId)
    {
        if (_client != 0) throw new InvalidOperationException("Ya inicializado.");
        if (appId != 0)
            Environment.SetEnvironmentVariable("SteamAppId", appId.ToString(CultureInfo.InvariantCulture));

        LoadLibrary();

        fixed (byte* v = U8("SteamClient018"))
            _client = s_createInterface(v, null);
        if (_client == 0) throw new SteamException("No se pudo crear ISteamClient018.");

        _pipe = ((delegate* unmanaged<nint, int>)V(_client, 0))(_client); // CreateSteamPipe
        if (_pipe == 0) throw new SteamException("No se pudo conectar con Steam. ¿Está abierto y con sesión iniciada?");

        _user = ((delegate* unmanaged<nint, int, int>)V(_client, 2))(_client, _pipe); // ConnectToGlobalUser
        if (_user == 0) throw new SteamException("No se pudo conectar con el usuario de Steam. ¿Has iniciado sesión?");

        _utils = GetPipeInterface(9, "SteamUtils005");
        if (_utils == 0) throw new SteamException("No se pudo obtener ISteamUtils.");

        var reported = ((delegate* unmanaged<nint, uint>)V(_utils, 9))(_utils); // GetAppID
        if (appId != 0 && reported != appId)
            throw new SteamException($"Steam reporta el AppID {reported} en vez de {appId}.");

        _userIface = GetUserInterface(5, "SteamUser012");
        _stats = GetUserInterface(13, "STEAMUSERSTATS_INTERFACE_VERSION013");
        _apps1 = GetUserInterface(15, "STEAMAPPS_INTERFACE_VERSION001");
        _apps8 = GetUserInterface(15, "STEAMAPPS_INTERFACE_VERSION008");
        if (_userIface == 0 || _stats == 0 || _apps1 == 0 || _apps8 == 0)
            throw new SteamException("No se pudieron obtener las interfaces de Steam.");

        AppId = appId;
    }

    // --- Apps -----------------------------------------------------------------------------------

    public bool IsSubscribedApp(uint appId)
        => ((delegate* unmanaged<nint, uint, byte>)V(_apps8, 6))(_apps8, appId) != 0;

    public string GetCurrentGameLanguage()
        => FromU8(((delegate* unmanaged<nint, byte*>)V(_apps8, 4))(_apps8)) is { Length: > 0 } s ? s : "english";

    public string? GetAppData(uint appId, string key)
    {
        const int size = 1024;
        byte* buffer = stackalloc byte[size];
        int result;
        fixed (byte* k = U8(key))
            result = ((delegate* unmanaged<nint, uint, byte*, byte*, int, int>)V(_apps1, 0))(_apps1, appId, k, buffer, size);
        return result == 0 ? null : FromU8(buffer);
    }

    // --- Usuario y estadísticas -------------------------------------------------------------

    public ulong GetSteamId()
    {
        // MSVC devuelve CSteamID por puntero oculto (this, ret*). Si no, llega en RAX: cubrimos ambos casos.
        ulong id = 0;
        var ret = ((delegate* unmanaged<nint, ulong*, ulong*>)V(_userIface, 2))(_userIface, &id);
        return id != 0 ? id : (ulong)ret;
    }

    /// <summary>Pide a Steam las estadísticas del usuario para el juego actual y espera la respuesta.</summary>
    public bool LoadUserStats(TimeSpan timeout)
    {
        var steamId = GetSteamId();
        if (steamId == 0) return false;

        ((delegate* unmanaged<nint, ulong, ulong>)V(_stats, 15))(_stats, steamId); // RequestUserStats

        bool done = false, ok = false;
        var sw = Stopwatch.StartNew();
        while (!done && sw.Elapsed < timeout)
        {
            RunCallbacks((id, param) =>
            {
                if (id != UserStatsReceivedId) return;
                var gameId = *(ulong*)param;
                var result = *(int*)(param + 8);
                if ((uint)(gameId & 0xFFFFFF) != AppId) return;
                done = true;
                ok = result == 1; // k_EResultOK
            });
            if (!done) Thread.Sleep(50);
        }
        return ok;
    }

    public bool GetAchievement(string id, out bool achieved, out uint unlockTime)
    {
        byte a = 0;
        uint t = 0;
        byte r;
        fixed (byte* n = U8(id))
            r = ((delegate* unmanaged<nint, byte*, byte*, uint*, byte>)V(_stats, 8))(_stats, n, &a, &t);
        achieved = r != 0 && a != 0;
        unlockTime = t;
        return r != 0;
    }

    public bool SetAchievement(string id, bool unlocked)
    {
        fixed (byte* n = U8(id))
            return ((delegate* unmanaged<nint, byte*, byte>)V(_stats, unlocked ? 6 : 7))(_stats, n) != 0;
    }

    public bool StoreStats() => ((delegate* unmanaged<nint, byte>)V(_stats, 9))(_stats) != 0;

    // --- Callbacks ------------------------------------------------------------------------------

    /// <summary>Vacía la cola de mensajes de Steam (hay que llamarlo periódicamente).</summary>
    public void RunCallbacks(Action<int, nint>? handler = null)
    {
        if (_pipe == 0) return;
        CallbackMsg msg;
        int call;
        while (s_getCallback(_pipe, &msg, &call) != 0)
        {
            try { handler?.Invoke(msg.Id, msg.Param); }
            finally { s_freeLastCallback(_pipe); }
        }
    }

    public void Dispose()
    {
        if (_client == 0 || _pipe == 0) return;
        if (_user != 0)
        {
            ((delegate* unmanaged<nint, int, int, void>)V(_client, 4))(_client, _pipe, _user); // ReleaseUser
            _user = 0;
        }
        ((delegate* unmanaged<nint, int, byte>)V(_client, 1))(_client, _pipe); // ReleaseSteamPipe
        _pipe = 0;
    }

    // --- Utilidades -----------------------------------------------------------------------------

    private static nint V(nint obj, int index) => (*(nint**)obj)[index];

    private nint GetPipeInterface(int index, string version)
    {
        fixed (byte* v = U8(version))
            return ((delegate* unmanaged<nint, int, byte*, nint>)V(_client, index))(_client, _pipe, v);
    }

    private nint GetUserInterface(int index, string version)
    {
        fixed (byte* v = U8(version))
            return ((delegate* unmanaged<nint, int, int, byte*, nint>)V(_client, index))(_client, _user, _pipe, v);
    }

    private static byte[] U8(string s)
    {
        var bytes = new byte[Encoding.UTF8.GetByteCount(s) + 1];
        Encoding.UTF8.GetBytes(s, bytes);
        return bytes;
    }

    private static string? FromU8(byte* p) => p == null ? null : Marshal.PtrToStringUTF8((nint)p);
}
