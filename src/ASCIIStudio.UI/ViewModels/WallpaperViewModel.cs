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

public sealed partial class WallpaperViewModel : ObservableObject, IHotkeyHandler
{
    private readonly WallpaperService _wallpaperService;
    private readonly IFileDialogService _fileDialogs;
    private readonly IAsciiDialogService _dialogs;

    private int _sourcePixelWidth;
    private int _sourcePixelHeight;
    private bool _syncingDetail;
    private CancellationTokenSource? _previewCts;

    public LocalizationService Loc => LocalizationService.Instance;

    [ObservableProperty] private string _mediaPath = string.Empty;
    [ObservableProperty] private string _selectedPreset = "Standard (10)";
    [ObservableProperty] private string _ramp = " .:-=+*#%@";
    [ObservableProperty] private int _pixelsPerChar = 8;
    [ObservableProperty] private int _detailWidthChars = 240;
    [ObservableProperty] private double _gamma = 1.0;
    [ObservableProperty] private double _gammaDisplay = 1.0;
    [ObservableProperty] private double _brightness;
    [ObservableProperty] private double _contrast = 1.0;
    [ObservableProperty] private double _saturation = 1.0;
    [ObservableProperty] private AsciiColorFilter _colorFilter = AsciiColorFilter.Original;
    [ObservableProperty] private bool _coloredImage = true;
    [ObservableProperty] private bool _stretchToFill = true;
    [ObservableProperty] private double _previewZoom = 1.0;
    [ObservableProperty] private AsciiDocument? _previewDocument;
    [ObservableProperty] private string _gridSummary = "Photo";
    [ObservableProperty] private string _placeholderText = string.Empty;

    public IEnumerable<string> PresetNames => ImageToAsciiConverter.RampPresets.Keys;
    public IEnumerable<AsciiColorFilter> ColorFilters => Enum.GetValues<AsciiColorFilter>();

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int nIndex);

    public WallpaperViewModel(
        WallpaperService wallpaperService,
        IFileDialogService fileDialogs,
        IAsciiDialogService dialogs)
    {
        _wallpaperService = wallpaperService;
        _fileDialogs = fileDialogs;
        _dialogs = dialogs;

        PreviewDocument = null;
        PlaceholderText = Loc["WallpaperEmptyHint"];
        var (scrW, scrH) = GetPhysicalScreenSize();
        GridSummary = $"{scrW}x{scrH} px";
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
            "Select Photo",
            "Images (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp|All files (*.*)|*.*");
        if (string.IsNullOrEmpty(path)) return;

        MediaPath = path;
        PreviewZoom = 1.0;
        ProbeSourceDimensions(path);
        OnPixelsPerCharChanged(PixelsPerChar);
    }

    [RelayCommand]
    private void ClearMedia()
    {
        _previewCts?.Cancel();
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
        if (string.IsNullOrWhiteSpace(MediaPath) || !File.Exists(MediaPath))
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
            _dialogs.ShowInfo("Wallpaper", "Please choose a Photo file first.");
            return;
        }

        try
        {
            string saved = _wallpaperService.ApplyWallpaper(BuildOptions());
            _dialogs.ShowInfo("Wallpaper Applied", saved);
        }
        catch
        {
            ClearMedia();
        }
    }

    public void OnOpen() => BrowseMedia();
    public void OnSave() => SavePngOnly();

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

                var doc = _wallpaperService.GeneratePhotoDocument(opts);
                string summary = $"{Path.GetFileName(filePath)} ({_sourcePixelWidth}x{_sourcePixelHeight}) | 1 char={PixelsPerChar}px -> {doc.Width}x{doc.Height}";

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
                await System.Windows.Application.Current.Dispatcher.InvokeAsync(ClearMedia);
            }
        }, token);
    }

    private void ProbeSourceDimensions(string path)
    {
        try
        {
            var decoder = BitmapDecoder.Create(new Uri(Path.GetFullPath(path)), BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
            if (decoder.Frames.Count > 0)
            {
                _sourcePixelWidth = decoder.Frames[0].PixelWidth;
                _sourcePixelHeight = decoder.Frames[0].PixelHeight;
                return;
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
            ForegroundColor: Color.FromRgb(0xFF, 0xFF, 0xFF),
            BackgroundColor: Color.FromRgb(0x00, 0x00, 0x00),
            ColoredImage: ColoredImage);
    }
}
