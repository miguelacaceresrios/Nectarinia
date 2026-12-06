namespace Nectarinia;

/// <summary>Textos de duración para la interfaz.</summary>
public static class Duration
{
    /// <summary>"2 h 05 min" o "35 min". Con <paramref name="roundUp"/>, un tiempo restante de 30 s es "1 min".</summary>
    public static string Short(TimeSpan t, bool roundUp = false)
    {
        var minutes = Math.Max(0, roundUp ? (int)Math.Ceiling(t.TotalMinutes) : (int)t.TotalMinutes);
        return minutes >= 60 ? $"{minutes / 60} h {minutes % 60:00} min" : $"{minutes} min";
    }

    /// <summary>"1 hora", "2,5 horas" o "30 minutos".</summary>
    public static string Long(TimeSpan t)
    {
        if (t.TotalMinutes < 60)
        {
            var m = Math.Max(1, (int)Math.Round(t.TotalMinutes));
            return m == 1 ? "1 minuto" : $"{m} minutos";
        }
        return t.TotalHours == 1 ? "1 hora" : $"{t.TotalHours:0.#} horas";
    }
}
