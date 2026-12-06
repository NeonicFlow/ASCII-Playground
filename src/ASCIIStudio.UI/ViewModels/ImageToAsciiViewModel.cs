using System.IO;
using System.Windows.Media.Imaging;
using ASCIIStudio.Converters;
using ASCIIStudio.Core.Models;
using ASCIIStudio.UI.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ASCIIStudio.UI.ViewModels;

public sealed partial class ImageToAsciiViewModel : ObservableObject, IHotkeyHandler
{
    private readonly ImageToAsciiConverter _converter;
    private readonly IFileDialogService _fileDialogs;
    private readonly IAsciiDialogService _dialogs;
    private readonly ExportHelperService _exportHelper;
    private readonly IThemeManager _themeManager;

    private BitmapSource? _loadedBitmap;
    private CancellationTokenSource? _renderCts;
    private bool _syncingDetail;

    public LocalizationService Loc => LocalizationService.Instance;

    [ObservableProperty] private string _imagePath = string.Empty;
    [ObservableProperty] private int _pixelsPerChar = 10;
    [ObservableProperty] private int _widthChars = 100;
    [ObservableProperty] private string _selectedPreset = "Standard (10)";
    [ObservableProperty] private string _ramp = " .:-=+*#%@";
    [ObservableProperty] private bool _colored;
    [ObservableProperty] private double _gamma = 1.0;
    [ObservableProperty] private double _gammaDisplay = 1.0;
    [ObservableProperty] private double _brightness;
    [ObservableProperty] private double _contrast = 1.0;
    [ObservableProperty] private double _saturation = 1.0;
    [ObservableProperty] private AsciiColorFilter _colorFilter = AsciiColorFilter.Original;
    [ObservableProperty] private double _previewZoom = 1.0;
    [ObservableProperty] private AsciiDocument? _outputDocument;
    [ObservableProperty] private string _statsText = "0 x 0";

    public IEnumerable<string> PresetNames => ImageToAsciiConverter.RampPresets.Keys;
    public IEnumerable<AsciiColorFilter> ColorFilters => Enum.GetValues<AsciiColorFilter>();

    public ImageToAsciiViewModel(
        ImageToAsciiConverter converter,
        IFileDialogService fileDialogs,
        IAsciiDialogService dialogs,
        ExportHelperService exportHelper,
        IThemeManager themeManager)
    {
        _converter = converter;
        _fileDialogs = fileDialogs;
        _dialogs = dialogs;
        _exportHelper = exportHelper;
        _themeManager = themeManager;
        _imagePath = Loc["M1NoImage"];
    }

    partial void OnSelectedPresetChanged(string value)
    {
        if (ImageToAsciiConverter.RampPresets.TryGetValue(value, out string? preset))
            Ramp = preset;
    }

    partial void OnPixelsPerCharChanged(int value)
    {
        if (_syncingDetail) return;
        if (_loadedBitmap != null)
        {
            _syncingDetail = true;
            WidthChars = Math.Clamp((int)Math.Round((double)_loadedBitmap.PixelWidth / Math.Max(1, value)), 12, 640);
            _syncingDetail = false;
        }
        ScheduleRegenerate();
    }

    partial void OnWidthCharsChanged(int value)
    {
        if (!_syncingDetail && _loadedBitmap != null)
        {
            _syncingDetail = true;
            PixelsPerChar = Math.Clamp((int)Math.Round((double)_loadedBitmap.PixelWidth / Math.Max(1, value)), 2, 48);
            _syncingDetail = false;
        }
        ScheduleRegenerate();
    }

    partial void OnRampChanged(string value) => ScheduleRegenerate();
    partial void OnColoredChanged(bool value) => ScheduleRegenerate();
    partial void OnGammaChanged(double value) => ScheduleRegenerate();
    partial void OnBrightnessChanged(double value) => ScheduleRegenerate();
    partial void OnContrastChanged(double value) => ScheduleRegenerate();
    partial void OnSaturationChanged(double value) => ScheduleRegenerate();
    partial void OnColorFilterChanged(AsciiColorFilter value) => ScheduleRegenerate();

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

    public void LoadImageFromPath(string path)
    {
        try
        {
            _loadedBitmap = _converter.LoadBitmap(path);
            ImagePath = Path.GetFileName(path);
            PreviewZoom = 1.0;
            _syncingDetail = true;
            WidthChars = Math.Clamp((int)Math.Round((double)_loadedBitmap.PixelWidth / Math.Max(1, PixelsPerChar)), 12, 640);
            _syncingDetail = false;
            ScheduleRegenerate(immediate: true);
        }
        catch
        {
            // Silently reset on unsupported codec / corrupt stream instead of showing raw codec error
            ClearImage();
        }
    }

    [RelayCommand]
    private void OpenImage()
    {
        string? path = _fileDialogs.OpenFile(
            "Open Raster Image",
            "Images (*.png;*.jpg;*.jpeg;*.bmp;*.gif)|*.png;*.jpg;*.jpeg;*.bmp;*.gif|All files (*.*)|*.*");
        if (!string.IsNullOrEmpty(path))
            LoadImageFromPath(path);
    }

    [RelayCommand]
    private void ClearImage()
    {
        _renderCts?.Cancel();
        _loadedBitmap = null;
        OutputDocument = null;
        ImagePath = Loc["M1NoImage"];
        StatsText = "0 x 0";
        PreviewZoom = 1.0;
    }

    [RelayCommand]
    private void SetPixelBlockPreset(string pxText)
    {
        if (int.TryParse(pxText, out int px))
            PixelsPerChar = px;
    }

    [RelayCommand]
    private void ExportTxt() => _exportHelper.ExportSpecificFormat(OutputDocument, "ascii-image", ".txt");

    [RelayCommand]
    private void ExportHtml() => _exportHelper.ExportSpecificFormat(OutputDocument, "ascii-image", ".html");

    [RelayCommand]
    private void ExportPng() => _exportHelper.ExportSpecificFormat(OutputDocument, "ascii-image", ".png");

    [RelayCommand]
    private void CopyText() => _exportHelper.CopyToClipboard(OutputDocument?.ToPlainText());

    public void OnOpen() => OpenImage();
    public void OnSave() => _exportHelper.ExportDocument(OutputDocument, "ascii-image");
    public void OnCopy() => CopyText();

    private void ScheduleRegenerate(bool immediate = false)
    {
        var bmp = _loadedBitmap;
        if (bmp == null) return;

        _renderCts?.Cancel();
        _renderCts = new CancellationTokenSource();
        var token = _renderCts.Token;

        var opts = new ImageAsciiOptions(
            WidthChars: WidthChars,
            Ramp: Ramp,
            Colored: Colored,
            Gamma: Gamma,
            Brightness: Brightness,
            Contrast: Contrast,
            Saturation: Saturation,
            ColorFilter: ColorFilter,
            DefaultForegroundArgb: _themeManager.EffectiveTheme == AppTheme.Dark ? 0xFFFFFFFFu : 0xFF000000u);

        _ = Task.Run(async () =>
        {
            try
            {
                if (!immediate)
                    await Task.Delay(55, token).ConfigureAwait(false);
                if (token.IsCancellationRequested) return;

                var doc = _converter.Convert(bmp, opts);
                if (token.IsCancellationRequested) return;

                await System.Windows.Application.Current.Dispatcher.InvokeAsync(() =>
                {
                    if (token.IsCancellationRequested) return;
                    OutputDocument = doc;
                    StatsText = $"{bmp.PixelWidth}x{bmp.PixelHeight} px | 1 char={PixelsPerChar}px -> {doc.Width}x{doc.Height} | {PreviewZoom:P0}";
                });
            }
            catch (OperationCanceledException)
            {
            }
            catch
            {
                await System.Windows.Application.Current.Dispatcher.InvokeAsync(ClearImage);
            }
        }, token);
    }

    partial void OnPreviewZoomChanged(double value)
    {
        if (_loadedBitmap != null && OutputDocument != null)
            StatsText = $"{_loadedBitmap.PixelWidth}x{_loadedBitmap.PixelHeight} px | 1 char={PixelsPerChar}px -> {OutputDocument.Width}x{OutputDocument.Height} | {value:P0}";
    }
}
