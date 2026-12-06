using Nectarinia.Core;
﻿using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia.Threading;

namespace Nectarinia;

public sealed class MainViewModel : ObservableObject
{
    public const int MaxIdle = 32; // Steam solo cuenta horas en 32 juegos a la vez.

    private readonly List<GameItem> _all = [];
    private readonly Dictionary<uint, WorkerProcess> _achievementWorkers = [];
    private readonly DispatcherTimer _timer;
    private readonly DispatcherTimer _statusTimer;
    private int _idleCount;

    public ObservableCollection<GameItem> Visible { get; } = [];

    // La cuadrícula se pinta como una lista virtual de filas: solo se crean las portadas visibles.
    public ObservableCollection<GameRow> Rows { get; } = [];

    private int _columns = 5;
    public int Columns
    {
        get => _columns;
        set
        {
            value = Math.Max(1, value);
            if (Set(ref _columns, value)) RebuildRows();
        }
    }

    private void RebuildRows()
    {
        Rows.Clear();
        for (var i = 0; i < Visible.Count; i += _columns)
            Rows.Add(new GameRow(Visible.Skip(i).Take(_columns).ToList(), _columns));
    }

    public MainViewModel()
    {
        // Sincroniza con los workers (pueden pararse solos si se cierra Steam) y refresca los contadores.
        _timer = new DispatcherTimer(TimeSpan.FromSeconds(30), DispatcherPriority.Background, (_, _) => SyncIdleState());
        _timer.Start();

        // Los mensajes de estado se ocultan solos para que la barra inferior no estorbe.
        _statusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(6) };
        _statusTimer.Tick += (_, _) =>
        {
            if (IsLoading) return;
            _statusTimer.Stop();
            Status = "";
        };
    }

    // --- Propiedades enlazadas -----------------------------------------------------------------

    private string _filter = "";
    public string Filter
    {
        get => _filter;
        set { if (Set(ref _filter, value)) ApplyFilter(); }
    }

    private bool _onlyIdling;
    public bool OnlyIdling
    {
        get => _onlyIdling;
        set
        {
            if (!Set(ref _onlyIdling, value)) return;
            Raise(nameof(ViewIndex));
            Raise(nameof(IsAllView));
            Raise(nameof(IsIdleView));
            Raise(nameof(ViewTitle));
            ApplyFilter();
        }
    }

    private string _status = "Cargando…";
    public string Status
    {
        get => _status;
        set
        {
            _statusTimer?.Stop();
            if (!Set(ref _status, value)) { if (value.Length > 0) _statusTimer?.Start(); return; }
            if (value.Length > 0) { _statusTimer?.Start(); ToastText = value; }
            Raise(nameof(HasStatus));
            Raise(nameof(ShowBar));
        }
    }

    public bool HasStatus => _status.Length > 0;

    // Último mensaje mostrado: se mantiene mientras el aviso se desvanece.
    private string _toastText = "";
    public string ToastText { get => _toastText; private set => Set(ref _toastText, value); }

    /// <summary>La barra inferior solo aparece si hay algo que hacer.</summary>
    public bool ShowBar => HasChecked || HasIdling;

    public int ViewIndex
    {
        get => _onlyIdling ? 1 : 0;
        set
        {
            OnlyIdling = value == 1;
            Raise(nameof(ViewIndex));
        }
    }

    // 0 = recientes y más jugados (por defecto), 1 = más jugados, 2 = jugados recientemente, 3 = nombre
    private int _sort;
    public int Sort
    {
        get => _sort;
        set { if (Set(ref _sort, value)) ApplyFilter(); }
    }

    private static readonly TimeSpan RecentWindow = TimeSpan.FromDays(14);

    private IEnumerable<GameItem> Ordered(IEnumerable<GameItem> games)
    {
        var byName = StringComparer.CurrentCultureIgnoreCase;
        switch (_sort)
        {
            case 1:
                return games.OrderByDescending(g => g.PlaytimeMinutes).ThenBy(g => g.Name, byName);
            case 2:
                return games.OrderByDescending(g => g.LastPlayed).ThenBy(g => g.Name, byName);
            case 3:
                return games.OrderBy(g => g.Name, byName);
            default:
                // Primero lo jugado en las últimas 2 semanas (lo más reciente arriba), luego el resto
                // por horas jugadas, y al final lo que nunca se ha jugado, por nombre.
                var recent = DateTimeOffset.UtcNow.Add(-RecentWindow).ToUnixTimeSeconds();
                return games
                    .OrderBy(g => g.LastPlayed >= recent ? 0 : g.PlaytimeMinutes > 0 ? 1 : 2)
                    .ThenByDescending(g => g.LastPlayed >= recent ? g.LastPlayed : g.PlaytimeMinutes)
                    .ThenBy(g => g.Name, byName);
        }
    }

    public bool IsAllView => !_onlyIdling;
    public bool IsIdleView => _onlyIdling;
    public string ViewTitle => _onlyIdling ? "En idle" : "Biblioteca";
    public string IdleNavText => _idleCount.ToString();

    public string GameCountText => _all.Count.ToString("N0");
    public string IdleCountText => $"{_idleCount}/{MaxIdle}";
    public string IdleTabText => _idleCount > 0 ? $"En idle · {_idleCount}" : "En idle";

    public string TotalIdleText
    {
        get
        {
            var total = TimeSpan.Zero;
            foreach (var g in _all)
                if (g.IdleSince is { } since) total += DateTime.Now - since;
            return total.TotalHours >= 1 ? $"{(int)total.TotalHours} h {total.Minutes:00} m" : $"{Math.Max(0, total.Minutes)} min";
        }
    }

    private void RaiseStats()
    {
        Raise(nameof(GameCountText));
        Raise(nameof(IdleCountText));
        Raise(nameof(IdleTabText));
        Raise(nameof(IdleNavText));
        Raise(nameof(TotalIdleText));
    }

    private int CheckedCount => _all.Count(g => g.IsChecked && !g.IsIdling);
    public string CheckedText => $"Farmear {CheckedCount} marcado(s)";
    public bool HasChecked => CheckedCount > 0;

    private void RaiseChecked()
    {
        Raise(nameof(CheckedText));
        Raise(nameof(HasChecked));
        Raise(nameof(ShowBar));
    }

    public bool HasIdling => _idleCount > 0;

    private bool _isLoading;
    public bool IsLoading
    {
        get => _isLoading;
        private set
        {
            if (!Set(ref _isLoading, value)) return;
            Raise(nameof(IsNotLoading));
            Raise(nameof(HasNoResults));
        }
    }
    public bool IsNotLoading => !_isLoading;

    public bool HasNoResults => !_isLoading && Visible.Count == 0;
    public string EmptyTitle => _all.Count == 0 ? "No hay juegos todavía"
        : _onlyIdling ? "Nada en idle" : "Sin resultados";
    public string EmptyHint => _all.Count == 0
        ? "Abre Steam, inicia sesión y pulsa Recargar (F5)."
        : _onlyIdling ? "Pulsa Farmear en un juego para empezar a sumar horas."
        : $"Ningún juego coincide con «{Filter.Trim()}».";

    // --- Biblioteca ----------------------------------------------------------------------------

    public async Task LoadAsync()
    {
        if (IsLoading) return;
        IsLoading = true;
        Status = "Conectando con Steam…";
        try
        {
            var games = await Task.Run(() => GameCatalog.LoadAsync(msg => Dispatcher.UIThread.Post(() => Status = msg)));
            var stats = await Task.Run(PlayStats.Load);
            var previous = _all.ToDictionary(g => g.AppId);
            _all.Clear();
            foreach (var g in games)
            {
                var item = previous.TryGetValue(g.AppId, out var old) ? old : Track(new GameItem(g.AppId, g.Name));
                item.Stats = stats.GetValueOrDefault(g.AppId);
                _all.Add(item);
            }
            SyncIdleState();
            ApplyFilter();
            Status = _idleCount > 0
                ? $"Listo. {_idleCount} juego(s) siguen en idle desde antes."
                : "Listo.";
        }
        catch (Exception e)
        {
            Status = "Error: " + e.Message;
        }
        finally { IsLoading = false; }
    }

    private GameItem Track(GameItem item)
    {
        item.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(GameItem.IsChecked)) RaiseChecked();
        };
        return item;
    }

    public async Task<bool> AddAppIdAsync(string text)
    {
        if (!uint.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var appId) || appId == 0)
        {
            Status = "Escribe un AppID numérico (aparece en la URL de la tienda de Steam).";
            return false;
        }
        if (_all.Any(g => g.AppId == appId))
        {
            OnlyIdling = false;
            Filter = appId.ToString(CultureInfo.InvariantCulture);
            Status = "Ese juego ya está en la lista.";
            return true;
        }
        try
        {
            Status = $"Comprobando AppID {appId}…";
            var found = await GameCatalog.QueryOwnedAsync([appId]);
            if (found.Count == 0)
            {
                Status = $"No posees el AppID {appId} (Steam no suma horas a juegos que no tienes).";
                return false;
            }
            GameCatalog.SaveExtraId(appId);
            _all.Add(Track(new GameItem(appId, found[0].Name)));
            _all.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
            OnlyIdling = false;
            Filter = appId.ToString(CultureInfo.InvariantCulture);
            ApplyFilter();
            RaiseStats();
            Status = $"Añadido: {found[0].Name}";
            return true;
        }
        catch (Exception e) { Status = "Error: " + e.Message; return false; }
    }

    private void ApplyFilter()
    {
        var f = _filter.Trim();
        var matches = _all.Where(g =>
            (!_onlyIdling || g.IsIdling) &&
            (f.Length == 0
             || g.Name.Contains(f, StringComparison.CurrentCultureIgnoreCase)
             || g.AppId.ToString(CultureInfo.InvariantCulture).StartsWith(f, StringComparison.Ordinal)));

        Visible.Clear();
        foreach (var g in Ordered(matches)) Visible.Add(g);
        RebuildRows();
        Raise(nameof(HasNoResults));
        Raise(nameof(EmptyTitle));
        Raise(nameof(EmptyHint));
        RaiseStats();
        RaiseChecked();
    }

    // --- Idle (workers independientes) ---------------------------------------------------------

    private void SyncIdleState()
    {
        var running = IdleService.GetRunning();
        var finished = new List<string>();
        foreach (var g in _all)
        {
            if (g.IsBusy) continue;
            if (running.TryGetValue(g.AppId, out var info))
            {
                g.IdleUntil = info.Until;
                if (g.IdleSince is null) g.IdleSince = info.Since;
                else g.RefreshStatus();
            }
            else
            {
                // El worker se paró solo al cumplirse el tiempo elegido.
                if (g.IdleUntil is { } until && DateTime.Now >= until.AddMinutes(-1)) finished.Add(g.Name);
                g.IdleSince = null;
                g.IdleUntil = null;
            }
        }
        UpdateIdleCount(running.Count);

        if (finished.Count > 0)
        {
            if (_onlyIdling) ApplyFilter();
            Status = finished.Count == 1
                ? $"{finished[0]} terminó su tiempo de idle."
                : $"{finished.Count} juegos terminaron su tiempo de idle.";
        }
    }

    private void UpdateIdleCount(int count)
    {
        _idleCount = count;
        RaiseStats();
        Raise(nameof(HasIdling));
        Raise(nameof(ShowBar));
        RaiseChecked();
    }

    public async Task ToggleIdleAsync(GameItem game)
    {
        if (game.IsBusy) return;
        if (game.IsIdling) await StopAsync([game]);
        else await StartAsync([game]);
    }

    public Task StartCheckedAsync(TimeSpan? limit = null)
    {
        var targets = _all.Where(g => g.IsChecked && !g.IsIdling && !g.IsBusy).ToList();
        if (targets.Count == 0)
        {
            Status = "Marca con la casilla los juegos que quieres farmear.";
            return Task.CompletedTask;
        }
        return StartAsync(targets, limit);
    }

    /// <summary>
    /// Farmea un juego durante un tiempo. Si ya está en idle, cambia cuándo se para
    /// (contando desde ahora); con null se le quita el límite.
    /// </summary>
    public async Task FarmForAsync(GameItem game, TimeSpan? limit)
    {
        if (game.IsBusy) return;
        if (!game.IsIdling)
        {
            await StartAsync([game], limit);
            return;
        }
        if (!await IdleService.SetLimitAsync(game.AppId, limit is { } l ? DateTime.UtcNow + l : null))
        {
            Status = $"{game.Name}: no se pudo cambiar el tiempo de idle.";
            return;
        }
        SyncIdleState();
        Status = limit is { } t
            ? $"{game.Name} se parará dentro de {Duration.Long(t)}."
            : $"{game.Name} seguirá en idle hasta que lo pares.";
    }

    private async Task StartAsync(List<GameItem> targets, TimeSpan? limit = null)
    {
        var free = MaxIdle - IdleService.GetRunning().Count;
        if (free <= 0)
        {
            Status = $"Ya hay {MaxIdle} juegos en idle (el máximo que cuenta Steam).";
            return;
        }
        if (targets.Count > free)
        {
            Status = $"Solo caben {free} más: se inician los primeros {free}.";
            targets = targets.Take(free).ToList();
        }

        // En paralelo, de 4 en 4: cada worker tarda ~0,5 s en conectar con Steam.
        var errors = new List<string>();
        using var gate = new SemaphoreSlim(4);
        foreach (var g in targets) g.IsBusy = true;
        await Task.WhenAll(targets.Select(async g =>
        {
            await gate.WaitAsync();
            try { await IdleService.StartAsync(g.AppId, limit); }
            catch (Exception e) { lock (errors) errors.Add($"{g.Name}: {e.Message}"); }
            finally { gate.Release(); }
        }));
        foreach (var g in targets)
        {
            g.IsBusy = false;
            g.IsChecked = false;
        }
        SyncIdleState();

        var ok = targets.Count - errors.Count;
        var who = ok == 1 ? targets[0].Name : $"{ok} juegos";
        Status = errors.Count > 0
            ? $"{ok} iniciado(s), {errors.Count} con error. {errors[0]}"
            : limit is { } l
                ? $"Farmeando {who} durante {Duration.Long(l)}. {(ok == 1 ? "Se parará solo" : "Se pararán solos")} aunque cierres la ventana."
                : $"Farmeando {who}. Puedes cerrar la ventana: el idle sigue en segundo plano.";
    }

    private async Task StopAsync(List<GameItem> targets)
    {
        foreach (var g in targets) g.IsBusy = true;
        await Task.WhenAll(targets.Select(g => IdleService.StopAsync(g.AppId)));
        foreach (var g in targets) g.IsBusy = false;
        SyncIdleState();
        if (_onlyIdling) ApplyFilter();
        Status = $"Idle detenido en {targets.Count} juego(s).";
    }

    public async Task StopAllAsync()
    {
        var running = IdleService.GetRunning().Keys.ToHashSet();
        if (running.Count == 0)
        {
            Status = "No hay ningún juego en idle.";
            return;
        }
        var items = _all.Where(g => running.Contains(g.AppId)).ToList();
        foreach (var g in items) g.IsBusy = true;
        await Task.WhenAll(running.Select(IdleService.StopAsync)); // incluye juegos que no estén en la lista
        foreach (var g in items) g.IsBusy = false;
        SyncIdleState();
        if (_onlyIdling) ApplyFilter();
        Status = $"Idle detenido en {running.Count} juego(s).";
    }

    // --- Ajustes -------------------------------------------------------------------------------

    public string Version => $"Nectarinia {UpdateService.Current}";

    // --- Actualizaciones -----------------------------------------------------------------------

    private UpdateService.Release? _update;
    public bool HasUpdate => _update is not null;
    public string UpdateText => _update is null ? "" : $"Versión {_update.Version} disponible";

    /// <summary>Al arrancar se comprueba en silencio; desde ajustes se avisa también si no hay nada nuevo.</summary>
    public async Task CheckForUpdatesAsync(bool manual)
    {
        if (manual) Status = "Buscando actualizaciones…";
        try
        {
            _update = await UpdateService.CheckAsync();
            Raise(nameof(HasUpdate));
            Raise(nameof(UpdateText));
            if (_update is not null) Status = $"Hay una versión nueva: {_update.Version}.";
            else if (manual) Status = $"Tienes la última versión ({UpdateService.Current}).";
        }
        catch (Exception e)
        {
            if (manual) Status = "No se pudo comprobar: " + e.Message;
        }
    }

    public void OpenUpdate() => UpdateService.OpenInBrowser(_update?.Url ?? UpdateService.ReleasesUrl);
    public void OpenRepository() => UpdateService.OpenInBrowser(UpdateService.RepoUrl);

    public void OpenDataFolder()
    {
        try
        {
            Directory.CreateDirectory(IdleNames.DataDir);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", $"\"{IdleNames.DataDir}\"") { UseShellExecute = true });
        }
        catch (Exception e) { Status = "No se pudo abrir la carpeta: " + e.Message; }
    }

    public async Task ClearImageCacheAsync()
    {
        var freed = await Task.Run(ImageLoader.ClearDiskCache);
        Status = freed > 0
            ? $"Caché de imágenes borrada ({freed / 1024.0 / 1024.0:0.#} MB). Se volverán a descargar al verlas."
            : "La caché de imágenes ya estaba vacía.";
    }

    // --- Logros (worker interactivo, vive mientras la ventana esté abierta) -------------------

    public async Task<WorkerProcess> OpenAchievementsAsync(uint appId)
    {
        if (_achievementWorkers.TryGetValue(appId, out var existing)) return existing;
        var worker = await WorkerProcess.StartAsync(appId);
        _achievementWorkers[appId] = worker;
        return worker;
    }

    public async Task CloseAchievementsAsync(uint appId)
    {
        if (_achievementWorkers.Remove(appId, out var worker)) await worker.DisposeAsync();
    }

    /// <summary>Al salir solo se cierran los workers de logros; los de idle siguen.</summary>
    public void Shutdown()
    {
        _timer.Stop();
        var workers = _achievementWorkers.Values.ToList();
        _achievementWorkers.Clear();
        foreach (var w in workers) w.BeginStop();
        var deadline = Environment.TickCount64 + 2000;
        foreach (var w in workers)
        {
            var left = (int)Math.Max(0, deadline - Environment.TickCount64);
            if (!w.WaitForExit(left)) w.Kill();
        }
    }
}

public sealed record GameRow(IReadOnlyList<GameItem> Items, int Columns);
