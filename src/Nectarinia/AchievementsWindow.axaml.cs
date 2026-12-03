using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Nectarinia;

public partial class AchievementsWindow : Window
{
    public AchievementsWindow() => InitializeComponent();

    private AchievementsViewModel Vm => (AchievementsViewModel)DataContext!;

    private void OnAll(object? sender, RoutedEventArgs e) => Vm.SetAll(true);
    private void OnNone(object? sender, RoutedEventArgs e) => Vm.SetAll(false);
    private void OnInvert(object? sender, RoutedEventArgs e) => Vm.Invert();
    private void OnRevert(object? sender, RoutedEventArgs e) => Vm.Revert();
    private async void OnReload(object? sender, RoutedEventArgs e) => await Vm.LoadAsync();
    private async void OnSave(object? sender, RoutedEventArgs e) => await Vm.SaveAsync();
}
