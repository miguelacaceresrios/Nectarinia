using System.Globalization;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Nectarinia;

/// <summary>Elige cuánto tiempo farmear. <see cref="Picked"/> da el tiempo elegido, o null para quitar el límite.</summary>
public partial class DurationPicker : UserControl
{
    public event EventHandler<TimeSpan?>? Picked;

    public DurationPicker()
    {
        InitializeComponent();
        // Enter en la casilla de horas equivale a pulsar el botón (después de que el control lea el número).
        HoursBox.AddHandler(KeyDownEvent, OnHoursKeyDown, RoutingStrategies.Bubble, handledEventsToo: true);
    }

    /// <param name="title">Encabezado, p. ej. "Farmear durante" o "Parar dentro de".</param>
    /// <param name="action">Texto del botón de la cantidad a medida.</param>
    /// <param name="canClear">Muestra "Quitar límite" (solo si el juego ya tiene uno).</param>
    public void Configure(string title, string action, bool canClear)
    {
        TitleText.Text = title.ToUpper(CultureInfo.CurrentCulture);
        CustomButton.Content = action;
        ClearButton.IsVisible = canClear;
    }

    private void OnPreset(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string tag } && int.TryParse(tag, NumberStyles.None, CultureInfo.InvariantCulture, out var minutes))
            Picked?.Invoke(this, TimeSpan.FromMinutes(minutes));
    }

    private void OnCustom(object? sender, RoutedEventArgs e)
    {
        if (HoursBox.Value is { } hours && hours > 0)
            Picked?.Invoke(this, TimeSpan.FromHours((double)hours));
    }

    private void OnClear(object? sender, RoutedEventArgs e) => Picked?.Invoke(this, null);

    private void OnHoursKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        OnCustom(sender, e);
        e.Handled = true;
    }
}
