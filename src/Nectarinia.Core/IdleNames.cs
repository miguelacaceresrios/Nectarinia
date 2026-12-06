using System.Globalization;

namespace Nectarinia.Core;

/// <summary>Nombres compartidos entre la interfaz y los workers de idle.</summary>
public static class IdleNames
{
    public static string DataDir { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Nectarinia");

    public static string StateDir => Path.Combine(DataDir, "idle");

    /// <summary>Lo posee el worker mientras hace idle: existe ⇔ el juego está en idle.</summary>
    public static string Mutex(uint appId) => $@"Local\Nectarinia.Idle.{appId.ToString(CultureInfo.InvariantCulture)}";

    /// <summary>La interfaz lo activa para pedir al worker que pare.</summary>
    public static string StopEvent(uint appId) => $@"Local\Nectarinia.Stop.{appId.ToString(CultureInfo.InvariantCulture)}";

    /// <summary>Archivo de estado (ver <see cref="IdleState"/>). El mutex sigue siendo la fuente de verdad.</summary>
    public static string StateFile(uint appId) => Path.Combine(StateDir, appId.ToString(CultureInfo.InvariantCulture));
}
