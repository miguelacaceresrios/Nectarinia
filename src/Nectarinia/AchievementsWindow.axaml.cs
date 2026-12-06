using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Nectarinia;

public partial class AchievementsWindow : Window
{
    public AchievementsWindow() => InitializeComponent();

    private AchievementsViewModel Vm => (AchievementsViewModel)DataContext!;

    private void OnViewAll(object? sender, RoutedEventArgs e) => Vm.View = 0;
    private void OnViewLocked(object? sender, RoutedEventArgs e) => Vm.View = 1;
    private void OnViewUnlocked(object? sender, RoutedEventArgs e) => Vm.View = 2;

    private void OnAll(object? sender, RoutedEventArgs e) => Vm.SetAll(true);
    private void OnNone(object? sender, RoutedEventArgs e) => Vm.SetAll(false);
    private void OnInvert(object? sender, RoutedEventArgs e) => Vm.Invert();
    private void OnRevert(object? sender, RoutedEventArgs e) => Vm.Revert();
    private async void OnReload(object? sender, RoutedEventArgs e) => await Vm.LoadAsync();
    protected override async void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled) return;
        var ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        switch (e.Key)
        {
            case Key.F when ctrl: SearchBox.Focus(); SearchBox.SelectAll(); break;
            case Key.S when ctrl: if (Vm.CanSave) await Vm.SaveAsync(); break;
            case Key.Z when ctrl && !(FocusManager?.GetFocusedElement() is TextBox): if (Vm.CanSave) Vm.Revert(); break;
            case Key.F5: if (Vm.IsNotBusy) await Vm.LoadAsync(); break;
            case Key.Escape:
                if (SearchBox.IsFocused && !string.IsNullOrEmpty(Vm.Filter)) Vm.Filter = "";
                else Close();
                break;
            default: return;
        }
        e.Handled = true;
    }

    private async void OnSave(object? sender, RoutedEventArgs e) => await Vm.SaveAsync();
}
