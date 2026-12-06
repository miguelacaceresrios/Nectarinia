using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Nectarinia;

public partial class MainWindow : Window
{
    private readonly Dictionary<uint, AchievementsWindow> _achievementWindows = [];

    // Un solo selector de tiempo para todas las portadas y para la barra de marcados.
    private readonly DurationPicker _durationPicker = new();
    private readonly Flyout _durationFlyout;
    private GameItem? _durationTarget; // null = los juegos marcados

    public MainWindow()
    {
        InitializeComponent();
        _durationFlyout = new Flyout { Content = _durationPicker, Placement = PlacementMode.BottomEdgeAlignedRight };
        _durationPicker.Picked += OnDurationPicked;
        Opened += async (_, _) =>
        {
            await Vm.LoadAsync();
            await Vm.CheckForUpdatesAsync(manual: false);
        };
    }

    private MainViewModel Vm => (MainViewModel)DataContext!;

    private static GameItem? ItemOf(object? source) => (source as Control)?.DataContext as GameItem;

    private async void OnReload(object? sender, RoutedEventArgs e) => await Vm.LoadAsync();

    protected override async void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled) return;
        var ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        switch (e.Key)
        {
            case Key.F when ctrl:
                SettingsView.IsPaneOpen = false;
                SearchBox.Focus(); SearchBox.SelectAll();
                break;
            case Key.OemComma when ctrl:
                SettingsView.IsPaneOpen = !SettingsView.IsPaneOpen;
                if (SettingsView.IsPaneOpen) AppIdBox.Focus();
                break;
            case Key.F5: await Vm.LoadAsync(); break;
            case Key.Escape when SettingsView.IsPaneOpen: SettingsView.IsPaneOpen = false; break;
            case Key.Escape when SearchBox.IsFocused && !string.IsNullOrEmpty(Vm.Filter): Vm.Filter = ""; break;
            default: return;
        }
        e.Handled = true;
    }

    private async void OnAddAppId(object? sender, RoutedEventArgs e)
    {
        if (!await Vm.AddAppIdAsync(AppIdBox.Text ?? "")) return;
        AppIdBox.Text = "";
        SettingsView.IsPaneOpen = false;
    }

    private void OnOpenSettings(object? sender, RoutedEventArgs e)
    {
        SettingsView.IsPaneOpen = true;
        AppIdBox.Focus();
    }

    private void OnNavAll(object? sender, RoutedEventArgs e) => Vm.ViewIndex = 0;
    private void OnNavIdle(object? sender, RoutedEventArgs e) => Vm.ViewIndex = 1;

    // Cada portada ocupa unos 176 px; las columnas se ajustan al ancho disponible.
    private void OnGridSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        const double cell = 176, padding = 40 + 16; // márgenes de la lista y la barra de scroll
        Vm.Columns = (int)Math.Max(1, (e.NewSize.Width - padding) / cell);
    }

    private void OnCloseSettings(object? sender, RoutedEventArgs e) => SettingsView.IsPaneOpen = false;

    private void OnAppIdKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) OnAddAppId(sender, e);
        else if (e.Key == Key.Escape) SettingsView.IsPaneOpen = false;
    }

    private void OnOpenUpdate(object? sender, RoutedEventArgs e) => Vm.OpenUpdate();
    private void OnOpenRepository(object? sender, RoutedEventArgs e) => Vm.OpenRepository();
    private async void OnCheckUpdates(object? sender, RoutedEventArgs e) => await Vm.CheckForUpdatesAsync(manual: true);

    private void OnOpenDataFolder(object? sender, RoutedEventArgs e) => Vm.OpenDataFolder();
    private async void OnClearCache(object? sender, RoutedEventArgs e) => await Vm.ClearImageCacheAsync();

    private async void OnStartChecked(object? sender, RoutedEventArgs e) => await Vm.StartCheckedAsync();
    private async void OnStopAll(object? sender, RoutedEventArgs e) => await Vm.StopAllAsync();

    private async void OnToggleIdle(object? sender, RoutedEventArgs e)
    {
        if (ItemOf(sender) is { } game) await Vm.ToggleIdleAsync(game);
    }

    private void OnTileDuration(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control anchor || ItemOf(sender) is not { } game) return;
        _durationTarget = game;
        if (game.IsIdling) _durationPicker.Configure("Parar dentro de", "Aplicar", canClear: game.HasIdleLimit);
        else _durationPicker.Configure("Farmear durante", "Farmear", canClear: false);
        _durationFlyout.ShowAt(anchor);
    }

    private void OnCheckedDuration(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control anchor) return;
        _durationTarget = null;
        _durationPicker.Configure("Farmear marcados durante", "Farmear", canClear: false);
        _durationFlyout.ShowAt(anchor);
    }

    private async void OnDurationPicked(object? sender, TimeSpan? limit)
    {
        _durationFlyout.Hide();
        if (_durationTarget is { } game) await Vm.FarmForAsync(game, limit);
        else await Vm.StartCheckedAsync(limit);
    }

    private async void OnRowAchievements(object? sender, RoutedEventArgs e)
    {
        if (ItemOf(sender) is { } game) await OpenAchievementsAsync(game);
    }

    private async void OnListDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (e.Source is Control c && c.FindAncestorOfType<Button>(includeSelf: true) is not null) return;
        if (ItemOf(e.Source) is { } game) await OpenAchievementsAsync(game);
    }

    private async Task OpenAchievementsAsync(GameItem game)
    {
        if (_achievementWindows.TryGetValue(game.AppId, out var open))
        {
            open.Activate();
            return;
        }

        WorkerProcess worker;
        Vm.Status = $"Abriendo logros de {game.Name}…";
        try { worker = await Vm.OpenAchievementsAsync(game.AppId); }
        catch (Exception ex)
        {
            Vm.Status = $"{game.Name}: {ex.Message}";
            return;
        }
        Vm.Status = "";

        var avm = new AchievementsViewModel(game.Name, game.AppId, worker);
        var window = new AchievementsWindow { DataContext = avm };
        _achievementWindows[game.AppId] = window;
        window.Closed += async (_, _) =>
        {
            _achievementWindows.Remove(game.AppId);
            await Vm.CloseAchievementsAsync(game.AppId);
        };
        window.Show(this);
        _ = avm.LoadArtAsync();
        await avm.LoadAsync();
    }
}
