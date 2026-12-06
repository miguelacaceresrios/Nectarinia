using System.Collections.ObjectModel;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace Nectarinia;

public sealed class AchievementItem : ObservableObject
{
    private readonly uint _appId;
    private readonly string _icon, _iconGray;

    public AchievementItem(uint appId, AchievementState s)
    {
        _appId = appId;
        _icon = s.Icon;
        _iconGray = s.IconGray;
        Id = s.Id;
        Name = s.Name;
        Description = s.Description.Length > 0 ? s.Description : (s.Hidden ? "Logro oculto" : "");
        IsHidden = s.Hidden;
        IsProtected = s.Protected;
        UnlockTime = s.Achieved ? s.UnlockTime : 0;
        OriginalAchieved = s.Achieved;
        _isAchieved = s.Achieved;
        UnlockedText = s.Achieved && s.UnlockTime > 0
            ? DateTimeOffset.FromUnixTimeSeconds(s.UnlockTime).LocalDateTime.ToString("d MMM yyyy, HH:mm")
            : "";
    }

    public string Id { get; }
    public string Name { get; }
    public string Description { get; }
    public string UnlockedText { get; }
    public long UnlockTime { get; }
    public bool HasUnlockedText => UnlockedText.Length > 0;
    public bool IsHidden { get; }
    public bool IsProtected { get; }
    public bool CanEdit => !IsProtected;
    public bool OriginalAchieved { get; }
    public bool IsChanged => _isAchieved != OriginalAchieved;

    private bool _isAchieved;
    public bool IsAchieved
    {
        get => _isAchieved;
        set
        {
            if (!Set(ref _isAchieved, value)) return;
            Raise(nameof(IsChanged));
            Raise(nameof(Icon));
            Raise(nameof(IconOpacity));
        }
    }

    public double IconOpacity => _isAchieved ? 1.0 : 0.55;

    // Icono en color si está (o quedará) desbloqueado, gris si no. Se carga al hacerse visible.
    private Bitmap? _iconColor, _iconGrayBmp;
    private bool _colorRequested, _grayRequested;
    public Bitmap? Icon
    {
        get
        {
            if (_isAchieved)
            {
                if (!_colorRequested) { _colorRequested = true; _ = LoadAsync(_icon, b => _iconColor = b); }
                return _iconColor ?? _iconGrayBmp;
            }
            if (!_grayRequested) { _grayRequested = true; _ = LoadAsync(_iconGray, b => _iconGrayBmp = b); }
            return _iconGrayBmp ?? _iconColor;
        }
    }

    private async Task LoadAsync(string icon, Action<Bitmap> store)
    {
        var bmp = await ImageLoader.GetAchievementIconAsync(_appId, icon);
        if (bmp is null) return;
        Dispatcher.UIThread.Post(() =>
        {
            store(bmp);
            Raise(nameof(Icon));
        });
    }
}

public sealed class AchievementsViewModel(string gameName, uint appId, WorkerProcess worker) : ObservableObject
{
    private readonly List<AchievementItem> _all = [];

    public string GameName { get; } = gameName;
    public string Title => $"Logros — {GameName}";

    // --- Arte del juego (cabecera) -------------------------------------------------------------
    private Bitmap? _hero, _logo;
    public Bitmap? Hero { get => _hero; private set => Set(ref _hero, value); }
    public Bitmap? Logo
    {
        get => _logo;
        private set
        {
            if (!Set(ref _logo, value)) return;
            Raise(nameof(HasLogo));
            Raise(nameof(HasNoLogo));
        }
    }
    private Bitmap? _cover;
    public Bitmap? Cover { get => _cover; private set => Set(ref _cover, value); }

    public bool HasLogo => _logo is not null;
    public bool HasNoLogo => _logo is null;

    public async Task LoadArtAsync()
    {
        var hero = ImageLoader.GetHeroAsync(appId);
        var logo = ImageLoader.GetLogoAsync(appId);
        var cover = ImageLoader.GetCoverAsync(appId);
        Hero = await hero ?? await ImageLoader.GetGameHeaderAsync(appId);
        Logo = await logo;
        Cover = await cover ?? await ImageLoader.GetGameHeaderAsync(appId);
    }
    public ObservableCollection<AchievementItem> Items { get; } = [];

    private string _filter = "";
    public string Filter
    {
        get => _filter;
        set { if (Set(ref _filter, value)) ApplyFilter(); }
    }

    private int _view; // 0 = todos, 1 = bloqueados, 2 = desbloqueados
    public int View
    {
        get => _view;
        set
        {
            if (!Set(ref _view, value)) return;
            Raise(nameof(IsViewAll));
            Raise(nameof(IsViewLocked));
            Raise(nameof(IsViewUnlocked));
            Raise(nameof(ViewTitle));
            ApplyFilter();
        }
    }

    public bool IsViewAll => _view == 0;
    public bool IsViewLocked => _view == 1;
    public bool IsViewUnlocked => _view == 2;
    public string ViewTitle => _view switch { 1 => "Bloqueados", 2 => "Desbloqueados", _ => "Todos los logros" };
    public int VisibleCount => Items.Count;
    public int LockedCount => TotalCount - UnlockedCount;

    private int _sort; // 0 = orden del juego, 1 = recientes, 2 = nombre, 3 = bloqueados primero
    public int Sort
    {
        get => _sort;
        set { if (Set(ref _sort, value)) ApplyFilter(); }
    }

    public bool HasNoResults => !_isBusy && Items.Count == 0;
    public string EmptyTitle => _all.Count == 0 ? "Este juego no tiene logros"
        : _filter.Trim().Length > 0 ? "Sin resultados"
        : _view == 1 ? "¡Todo desbloqueado!" : "Aún no hay logros desbloqueados";
    public string EmptyHint => _all.Count == 0 ? "O Steam no ha podido cargar su esquema. Prueba a recargar (F5)."
        : _filter.Trim().Length > 0 ? $"Ningún logro coincide con «{_filter.Trim()}»."
        : _view == 1 ? "Has conseguido todos los logros de este juego." : "Cuando desbloquees alguno aparecerá aquí.";

    private void RaiseEmpty()
    {
        Raise(nameof(HasNoResults));
        Raise(nameof(VisibleCount));
        Raise(nameof(EmptyTitle));
        Raise(nameof(EmptyHint));
    }

    private string _status = "";
    public string Status
    {
        get => _status;
        set
        {
            _statusTimer?.Stop();
            if (value.Length > 0) { ToastText = value; (_statusTimer ??= NewStatusTimer()).Start(); }
            if (Set(ref _status, value)) Raise(nameof(HasStatus));
        }
    }
    public bool HasStatus => _status.Length > 0;

    private string _toastText = "";
    public string ToastText { get => _toastText; private set => Set(ref _toastText, value); }

    // Los avisos se ocultan solos a los 6 s (salvo mientras se carga o guarda).
    private DispatcherTimer? _statusTimer;
    private DispatcherTimer NewStatusTimer()
    {
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(6) };
        t.Tick += (_, _) =>
        {
            if (_isBusy) return;
            t.Stop();
            Status = "";
        };
        return t;
    }

    private bool _isBusy;
    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (!Set(ref _isBusy, value)) return;
            Raise(nameof(IsNotBusy));
            Raise(nameof(CanSave));
            RaiseEmpty();
        }
    }
    public bool IsNotBusy => !_isBusy;

    private int _changes;
    public bool CanSave => _changes > 0 && !_isBusy;
    public string SaveText => _changes > 0 ? $"Guardar ({_changes})" : "Guardar";

    public int UnlockedCount => _all.Count(i => i.OriginalAchieved);
    public int TotalCount => _all.Count;
    public string ProgressText => TotalCount == 0 ? "" : $"{UnlockedCount} de {TotalCount} logros";
    public string PercentText => TotalCount == 0 ? "" : $"{100.0 * UnlockedCount / TotalCount:0}%";

    private void UpdateChanges()
    {
        _changes = _all.Count(i => i.IsChanged);
        Raise(nameof(CanSave));
        Raise(nameof(SaveText));
    }

    private void ApplyFilter()
    {
        var f = _filter.Trim();
        Items.Clear();
        IEnumerable<AchievementItem> source = _sort switch
        {
            1 => _all.OrderByDescending(i => i.UnlockTime),
            2 => _all.OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase),
            3 => _all.OrderBy(i => i.OriginalAchieved),
            _ => _all,
        };
        foreach (var i in source)
        {
            if (_view == 1 && i.IsAchieved) continue;
            if (_view == 2 && !i.IsAchieved) continue;
            if (f.Length > 0
                && !i.Name.Contains(f, StringComparison.CurrentCultureIgnoreCase)
                && !i.Description.Contains(f, StringComparison.CurrentCultureIgnoreCase)) continue;
            Items.Add(i);
        }
        RaiseEmpty();
    }

    public async Task LoadAsync()
    {
        IsBusy = true;
        Status = "Cargando logros…";
        try
        {
            var list = await worker.GetAchievementsAsync();
            _all.Clear();
            foreach (var a in list)
            {
                var item = new AchievementItem(appId, a);
                item.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(AchievementItem.IsAchieved)) UpdateChanges();
                };
                _all.Add(item);
            }
            ApplyFilter();
            var locked = _all.Count(i => i.IsProtected);
            Status = locked > 0 ? $"{locked} logro(s) protegido(s): solo los concede el servidor del juego." : "";
        }
        catch (Exception e)
        {
            Status = e.Message;
        }
        finally
        {
            IsBusy = false;
            UpdateChanges();
            Raise(nameof(UnlockedCount));
            Raise(nameof(TotalCount));
            Raise(nameof(ProgressText));
            Raise(nameof(PercentText));
            Raise(nameof(LockedCount));
        }
    }

    // Las acciones masivas afectan a lo que se ve (respetan búsqueda y filtro).
    public void SetAll(bool achieved)
    {
        foreach (var item in Items.Where(i => i.CanEdit).ToList()) item.IsAchieved = achieved;
    }

    public void Invert()
    {
        foreach (var item in Items.Where(i => i.CanEdit).ToList()) item.IsAchieved = !item.IsAchieved;
    }

    public void Revert()
    {
        foreach (var item in _all) item.IsAchieved = item.OriginalAchieved;
    }

    public async Task SaveAsync()
    {
        var changes = _all.Where(i => i.IsChanged).ToList();
        if (changes.Count == 0) return;

        IsBusy = true;
        var errors = new List<string>();
        try
        {
            Status = $"Guardando {changes.Count} cambio(s)…";
            foreach (var item in changes)
            {
                try { await worker.SetAchievementAsync(item.Id, item.IsAchieved); }
                catch (Exception e) { errors.Add($"{item.Name}: {e.Message}"); }
            }
            await worker.StoreAsync();
        }
        catch (Exception e)
        {
            errors.Add(e.Message);
        }
        finally { IsBusy = false; }

        await LoadAsync();
        Status = errors.Count > 0
            ? $"{changes.Count - errors.Count} guardado(s), {errors.Count} con error: {errors[0]}"
            : $"Guardado: {changes.Count} cambio(s).";
    }
}
