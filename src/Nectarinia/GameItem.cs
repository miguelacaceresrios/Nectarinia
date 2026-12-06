using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace Nectarinia;

public sealed class GameItem(uint appId, string name) : ObservableObject
{
    public uint AppId { get; } = appId;
    public string Name { get; } = name;
    public string AppIdText => $"AppID {AppId}";

    // --- Estadísticas de Steam (horas jugadas y última partida) --------------------------------
    private PlayStat _stats;
    public PlayStat Stats
    {
        get => _stats;
        set { if (Set(ref _stats, value)) Raise(nameof(PlaytimeText)); }
    }
    public int PlaytimeMinutes => _stats.Minutes;
    public long LastPlayed => _stats.LastPlayed;

    public string PlaytimeText => _stats.Minutes switch
    {
        0 => "Sin jugar",
        < 60 => $"{_stats.Minutes} min jugados",
        < 600 => $"{_stats.Minutes / 60.0:0.#} h jugadas",
        _ => $"{_stats.Minutes / 60:N0} h jugadas",
    };

    private bool _isChecked;
    public bool IsChecked { get => _isChecked; set => Set(ref _isChecked, value); }

    // --- Miniatura (se pide solo cuando la fila se hace visible) -------------------------------
    private Bitmap? _thumbnail;
    private bool _thumbnailRequested;
    public Bitmap? Thumbnail
    {
        get
        {
            if (!_thumbnailRequested)
            {
                _thumbnailRequested = true;
                _ = LoadThumbnailAsync();
            }
            return _thumbnail;
        }
    }

    // Portada vertical; si el juego no tiene, se usa la cabecera apaisada.
    private async Task LoadThumbnailAsync()
    {
        var cover = await ImageLoader.GetCoverAsync(AppId);
        if (cover is not null)
        {
            Dispatcher.UIThread.Post(() =>
            {
                _thumbnail = cover;
                HasCover = true;
                Raise(nameof(Thumbnail));
                Raise(nameof(HasCover));
                Raise(nameof(HasNoCover));
            });
            return;
        }
        var bmp = await ImageLoader.GetGameHeaderAsync(AppId);
        if (bmp is null) return;
        Dispatcher.UIThread.Post(() =>
        {
            _thumbnail = bmp;
            Raise(nameof(Thumbnail));
        });
    }

    public bool HasCover { get; private set; }
    public bool HasNoCover => !HasCover;

    // --- Estado de idle ------------------------------------------------------------------------
    private DateTime? _idleSince;
    public DateTime? IdleSince
    {
        get => _idleSince;
        set
        {
            if (!Set(ref _idleSince, value)) return;
            Raise(nameof(IsIdling));
            Raise(nameof(IdleButtonText));
            RefreshStatus();
        }
    }

    public bool IsIdling => _idleSince is not null;
    public string IdleButtonText => IsIdling ? "Parar" : "Farmear";

    // Hora a la que el idle se para solo (null = sin límite).
    private DateTime? _idleUntil;
    public DateTime? IdleUntil
    {
        get => _idleUntil;
        set
        {
            if (!Set(ref _idleUntil, value)) return;
            Raise(nameof(HasIdleLimit));
            Raise(nameof(HasNoIdleLimit));
            RefreshStatus();
        }
    }
    public bool HasIdleLimit => _idleUntil is not null;
    public bool HasNoIdleLimit => _idleUntil is null;

    private bool _isBusy;
    public bool IsBusy
    {
        get => _isBusy;
        set
        {
            if (!Set(ref _isBusy, value)) return;
            Raise(nameof(IsNotBusy));
            RefreshStatus();
        }
    }
    public bool IsNotBusy => !_isBusy;

    private string _statusText = "";
    public string StatusText
    {
        get => _statusText;
        private set { if (Set(ref _statusText, value)) Raise(nameof(HasStatus)); }
    }
    public bool HasStatus => _statusText.Length > 0;

    public void RefreshStatus()
    {
        if (_isBusy) { StatusText = IsIdling ? "Deteniendo…" : "Conectando…"; return; }
        if (_idleSince is not { } since) { StatusText = ""; return; }
        if (_idleUntil is { } until)
        {
            var left = until - DateTime.Now;
            StatusText = left > TimeSpan.Zero ? "Quedan " + Duration.Short(left, roundUp: true) : "Terminando…";
            return;
        }
        StatusText = "Farmeando · " + Duration.Short(DateTime.Now - since);
    }
}
