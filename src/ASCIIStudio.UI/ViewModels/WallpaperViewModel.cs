using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ASCIIStudio.Converters;
using ASCIIStudio.Core.Models;
using ASCIIStudio.UI.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ASCIIStudio.UI.ViewModels;

public sealed partial class WallpaperViewModel : ObservableObject, IHotkeyHandler, IDisposable
{
    private readonly WallpaperService _wallpaperService;
    private readonly AnimatedWallpaperService _animatedService;
    private readonly IFileDialogService _fileDialogs;
    private readonly IAsciiDialogService _dialogs;

    private int _sourcePixelWidth;
    private int _sourcePixelHeight;
    private bool _syncingDetail;
    private CancellationTokenSource? _previewCts;

    public LocalizationService Loc => LocalizationService.Instance;

    [ObservableProperty] private WallpaperSourceType _sourceType = WallpaperSourceType.Photo;
    [ObservableProperty] private string _mediaPath = string.Empty;
    [ObservableProperty] private string _selectedPreset = "Standard (10)";
    [ObservableProperty] private string _ramp = " .:-=+*#%@";
    [ObservableProperty] private int _pixelsPerChar = 8;
    [ObservableProperty] private int _detailWidthChars = 240;
    [ObservableProperty] private int _liveFps = 30;
    [ObservableProperty] private double _gamma = 1.0;
    [ObservableProperty] private double _gammaDisplay = 1.0;
    [ObservableProperty] private double _brightness;
    [ObservableProperty] private double _contrast = 1.0;
    [ObservableProperty] private double _saturation = 1.0;
    [ObservableProperty] private AsciiColorFilter _colorFilter = AsciiColorFilter.Original;
    [ObservableProperty] private bool _coloredImage = true;
    [ObservableProperty] private bool _stretchToFill = true;
    [ObservableProperty] private bool _enableVideoAudio;
    [ObservableProperty] private double _previewZoom = 1.0;
    [ObservableProperty] private bool _isLiveRunning;
    [ObservableProperty] private AsciiDocument? _previewDocument;
    [ObservableProperty] private string _gridSummary = "Photo / GIF / Video";
    [ObservableProperty] private string _placeholderText = string.Empty;

    public IEnumerable<WallpaperSourceType> SourceTypes => Enum.GetValues<WallpaperSourceType>();
    public IEnumerable<string> PresetNames => ImageToAsciiConverter.RampPresets.Keys;
    public IEnumerable<AsciiColorFilter> ColorFilters => Enum.GetValues<AsciiColorFilter>();

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int nIndex);

    public WallpaperViewModel(
        WallpaperService wallpaperService,
        AnimatedWallpaperService animatedService,
        IFileDialogService fileDialogs,
        IAsciiDialogService dialogs)
    {
        _wallpaperService = wallpaperService;
        _animatedService = animatedService;
        _fileDialogs = fileDialogs;
        _dialogs = dialogs;

        _animatedService.StateChanged += running => IsLiveRunning = running;
        _animatedService.MediaFailedReset += () => System.Windows.Application.Current?.Dispatcher.InvokeAsync(ClearMedia);
        PreviewDocument = null;
        PlaceholderText = Loc["WallpaperEmptyHint"];
    }

    partial void OnSelectedPresetChanged(string value)
    {
        if (ImageToAsciiConverter.RampPresets.TryGetValue(value, out string? preset))
            Ramp = preset;
    }

    partial void OnPixelsPerCharChanged(int value)
    {
        if (_syncingDetail) return;
        _syncingDetail = true;
        int refW = _sourcePixelWidth > 0 ? _sourcePixelWidth : GetPhysicalScreenSize().Width;
        DetailWidthChars = Math.Clamp((int)Math.Round((double)refW / Math.Max(1, value)), 20, 640);
        _syncingDetail = false;
        SchedulePreview();
    }

    partial void OnSourceTypeChanged(WallpaperSourceType value) => SchedulePreview();

    partial void OnDetailWidthCharsChanged(int value)
    {
        if (!_syncingDetail)
        {
            _syncingDetail = true;
            int refW = _sourcePixelWidth > 0 ? _sourcePixelWidth : GetPhysicalScreenSize().Width;
            PixelsPerChar = Math.Clamp((int)Math.Round((double)refW / Math.Max(1, value)), 2, 48);
            _syncingDetail = false;
        }
        SchedulePreview();
    }

    partial void OnRampChanged(string value) => SchedulePreview();
    partial void OnGammaChanged(double value) => SchedulePreview();
    partial void OnBrightnessChanged(double value) => SchedulePreview();
    partial void OnContrastChanged(double value) => SchedulePreview();
    partial void OnSaturationChanged(double value) => SchedulePreview();
    partial void OnColorFilterChanged(AsciiColorFilter value) => SchedulePreview();
    partial void OnColoredImageChanged(bool value) => SchedulePreview();

    public void CommitGamma()
    {
        double target = Math.Round(GammaDisplay, 2);
        if (Math.Abs(Gamma - target) > 0.001)
            Gamma = target;
    }

    [RelayCommand]
    private void ResetTone()
    {
        GammaDisplay = 1.0;
        Gamma = 1.0;
        Brightness = 0.0;
        Contrast = 1.0;
        Saturation = 1.0;
        ColorFilter = AsciiColorFilter.Original;
    }

    [RelayCommand]
    private void SetPixelBlockPreset(string pxText)
    {
        if (int.TryParse(pxText, out int px))
            PixelsPerChar = px;
    }

    [RelayCommand]
    private void BrowseMedia()
    {
        string? path = _fileDialogs.OpenFile(
            "Select Photo, GIF or Video",
            "Media (*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.mp4;*.wmv;*.avi;*.mov;*.mkv)|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.mp4;*.wmv;*.avi;*.mov;*.mkv|Images (*.png;*.jpg;*.bmp)|*.png;*.jpg;*.bmp|Animated GIF (*.gif)|*.gif|Video (*.mp4;*.wmv;*.avi;*.mov;*.mkv)|*.mp4;*.wmv;*.avi;*.mov;*.mkv");
        if (string.IsNullOrEmpty(path)) return;

        MediaPath = path;
        PreviewZoom = 1.0;
        string ext = Path.GetExtension(path).ToLowerInvariant();
        SourceType = ext switch
        {
            ".gif" => WallpaperSourceType.AnimatedGif,
            ".mp4" or ".wmv" or ".avi" or ".mov" or ".mkv" or ".webm" => WallpaperSourceType.Video,
            _ => WallpaperSourceType.Photo
        };

        ProbeSourceDimensions(path, SourceType);
        OnPixelsPerCharChanged(PixelsPerChar);
    }

    [RelayCommand]
    private void ClearMedia()
    {
        _previewCts?.Cancel();
        _animatedService.Stop();
        MediaPath = string.Empty;
        _sourcePixelWidth = 0;
        _sourcePixelHeight = 0;
        PreviewZoom = 1.0;
        PreviewDocument = null;
        PlaceholderText = Loc["WallpaperEmptyHint"];
        var (scrW, scrH) = GetPhysicalScreenSize();
        GridSummary = $"{scrW}x{scrH} px";
    }

    [RelayCommand]
    private void SavePngOnly()
    {
        if (SourceType != WallpaperSourceType.Photo || string.IsNullOrWhiteSpace(MediaPath))
        {
            _dialogs.ShowInfo("Wallpaper", "Select a Photo first.");
            return;
        }

        string? path = _fileDialogs.SaveFile("Save Wallpaper PNG", "PNG Image (*.png)|*.png", "ascii-wallpaper.png");
        if (string.IsNullOrEmpty(path)) return;

        try
        {
            _wallpaperService.RenderAndSavePng(BuildOptions(), path);
            _dialogs.ShowInfo("Wallpaper Saved", path);
        }
        catch
        {
            ClearMedia();
        }
    }

    [RelayCommand]
    private void ApplyToDesktop()
    {
        if (string.IsNullOrWhiteSpace(MediaPath) || !File.Exists(MediaPath))
        {
            _dialogs.ShowInfo("Wallpaper", "Please choose a Photo, GIF or Video file first.");
            return;
        }

        try
        {
            var opts = BuildOptions();
            if (opts.SourceType == WallpaperSourceType.AnimatedGif)
            {
                _animatedService.StartGifWallpaper(MediaPath, opts, LiveFps);
                return;
            }

            if (opts.SourceType == WallpaperSourceType.Video)
            {
                _animatedService.StartVideoWallpaper(MediaPath, opts, LiveFps);
                return;
            }

            _animatedService.Stop();
            string saved = _wallpaperService.ApplyWallpaper(opts);
            _dialogs.ShowInfo("Wallpaper Applied", saved);
        }
        catch
        {
            ClearMedia();
        }
    }

    [RelayCommand]
    private void StopLiveWallpaper() => _animatedService.Stop();

    public void OnOpen() => BrowseMedia();
    public void OnSave() => SavePngOnly();
    public void Dispose() => _animatedService.Dispose();

    private void SchedulePreview()
    {
        var (scrW, scrH) = GetPhysicalScreenSize();
        if (string.IsNullOrWhiteSpace(MediaPath) || !File.Exists(MediaPath))
        {
            PreviewDocument = null;
            PlaceholderText = Loc["WallpaperEmptyHint"];
            GridSummary = $"{scrW}x{scrH} px | 1 char = {PixelsPerChar} px -> {DetailWidthChars} cols";
            return;
        }

        // For Video files, display normal unstretched text instead of stretched Viewbox text
        if (SourceType == WallpaperSourceType.Video)
        {
            _previewCts?.Cancel();
            PreviewDocument = null;
            PlaceholderText = $"{Path.GetFileName(MediaPath)} — {Loc["SetWallpaper"]}";
            GridSummary = $"{Path.GetFileName(MediaPath)} | {DetailWidthChars} cols @ {LiveFps} FPS";
            return;
        }

        _previewCts?.Cancel();
        _previewCts = new CancellationTokenSource();
        var token = _previewCts.Token;
        var opts = BuildOptions();
        string filePath = MediaPath;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(55, token).ConfigureAwait(false);
                if (token.IsCancellationRequested) return;

                AsciiDocument doc;
                string summary;

                if (opts.SourceType == WallpaperSourceType.AnimatedGif)
                {
                    doc = _animatedService.LoadFirstFramePreview(
                        filePath,
                        new ImageAsciiOptions(
                            WidthChars: Math.Clamp(opts.DetailWidthChars, 20, 320),
                            Ramp: opts.Ramp,
                            Colored: opts.ColoredImage,
                            Gamma: opts.Gamma,
                            Brightness: opts.Brightness,
                            Contrast: opts.Contrast,
                            Saturation: opts.Saturation,
                            ColorFilter: opts.ColorFilter,
                            DefaultForegroundArgb: 0xFFFFFFFFu));
                    summary = $"{Path.GetFileName(filePath)} | 1 char={PixelsPerChar}px -> {doc.Width}x{doc.Height} @ {LiveFps} FPS";
                }
                else
                {
                    doc = _wallpaperService.GeneratePhotoDocument(opts);
                    summary = $"{Path.GetFileName(filePath)} ({_sourcePixelWidth}x{_sourcePixelHeight}) | 1 char={PixelsPerChar}px -> {doc.Width}x{doc.Height}";
                }

                if (token.IsCancellationRequested) return;
                await System.Windows.Application.Current.Dispatcher.InvokeAsync(() =>
                {
                    if (token.IsCancellationRequested) return;
                    PreviewDocument = doc;
                    GridSummary = summary;
                });
            }
            catch (OperationCanceledException)
            {
            }
            catch
            {
                // Silently reset on unsupported codec or bad stream
                await System.Windows.Application.Current.Dispatcher.InvokeAsync(ClearMedia);
            }
        }, token);
    }

    private void ProbeSourceDimensions(string path, WallpaperSourceType type)
    {
        try
        {
            if (type == WallpaperSourceType.Photo || type == WallpaperSourceType.AnimatedGif)
            {
                var decoder = BitmapDecoder.Create(new Uri(Path.GetFullPath(path)), BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
                if (decoder.Frames.Count > 0)
                {
                    _sourcePixelWidth = decoder.Frames[0].PixelWidth;
                    _sourcePixelHeight = decoder.Frames[0].PixelHeight;
                    return;
                }
            }
        }
        catch
        {
        }
        var (w, h) = GetPhysicalScreenSize();
        _sourcePixelWidth = w;
        _sourcePixelHeight = h;
    }

    private static (int Width, int Height) GetPhysicalScreenSize()
    {
        int w = Math.Max(800, GetSystemMetrics(0));
        int h = Math.Max(600, GetSystemMetrics(1));
        return (w, h);
    }

    private WallpaperOptions BuildOptions()
    {
        var (w, h) = GetPhysicalScreenSize();
        return new WallpaperOptions(
            PixelWidth: w,
            PixelHeight: h,
            SourceType: SourceType,
            Ramp: Ramp,
            MediaPath: MediaPath,
            DetailWidthChars: DetailWidthChars,
            FontSize: 12.0,
            Gamma: Gamma,
            Brightness: Brightness,
            Contrast: Contrast,
            Saturation: Saturation,
            ColorFilter: ColorFilter,
            StretchToFill: StretchToFill,
            EnableVideoAudio: EnableVideoAudio,
            ForegroundColor: Color.FromRgb(0xFF, 0xFF, 0xFF),
            BackgroundColor: Color.FromRgb(0x00, 0x00, 0x00),
            ColoredImage: ColoredImage);
    }
}
