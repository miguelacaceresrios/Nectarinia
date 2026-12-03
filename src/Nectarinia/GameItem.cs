using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace Nectarinia;

public sealed class GameItem(uint appId, string name) : ObservableObject
{
    public uint AppId { get; } = appId;
    public string Name { get; } = name;
    public string AppIdText => $"AppID {AppId}";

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

    private async Task LoadThumbnailAsync()
    {
        var bmp = await ImageLoader.GetGameHeaderAsync(AppId);
        if (bmp is null) return;
        Dispatcher.UIThread.Post(() =>
        {
            _thumbnail = bmp;
            Raise(nameof(Thumbnail));
        });
    }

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
        var t = DateTime.Now - since;
        StatusText = "Farmeando · " + (t.TotalHours >= 1 ? $"{(int)t.TotalHours} h {t.Minutes:00} min" : $"{Math.Max(0, t.Minutes)} min");
    }
}
