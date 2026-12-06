using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using ASCIIStudio.Core.Models;
using Microsoft.Win32;

namespace ASCIIStudio.Converters;

public enum WallpaperSourceType
{
    Photo = 0,
    AnimatedGif = 1,
    Video = 2
}

public sealed record WallpaperOptions(
    int PixelWidth = 1920,
    int PixelHeight = 1080,
    WallpaperSourceType SourceType = WallpaperSourceType.Photo,
    string Ramp = " .:-=+*#%@",
    string? MediaPath = null,
    int DetailWidthChars = 180,
    double FontSize = 14.0,
    double Gamma = 1.0,
    double Brightness = 0.0,
    double Contrast = 1.0,
    double Saturation = 1.0,
    AsciiColorFilter ColorFilter = AsciiColorFilter.Original,
    bool StretchToFill = true,
    bool EnableVideoAudio = false,
    Color ForegroundColor = default,
    Color BackgroundColor = default,
    bool ColoredImage = true);

/// <summary>
/// Generates high-resolution ASCII wallpaper PNGs from photos and applies them to Windows via SystemParametersInfo.
/// </summary>
public sealed class WallpaperService
{
    private const uint SPI_SETDESKWALLPAPER = 0x0014;
    private const uint SPIF_UPDATEINIFILE = 0x01;
    private const uint SPIF_SENDCHANGE = 0x02;

    private readonly ImageToAsciiConverter _imageConverter;
    private readonly AsciiPngRenderer _pngRenderer;

    public WallpaperService(
        ImageToAsciiConverter imageConverter,
        AsciiPngRenderer pngRenderer)
    {
        _imageConverter = imageConverter;
        _pngRenderer = pngRenderer;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SystemParametersInfo(uint uiAction, uint uiParam, string pvParam, uint fWinIni);

    public (int Columns, int Rows) CalculateGridSize(int pixelWidth, int pixelHeight, double fontSize, string fontFamilyName = "Consolas")
    {
        var typeface = new Typeface(new FontFamily(fontFamilyName), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
        var sample = new FormattedText("M", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface, fontSize, Brushes.White, 1.0);
        double charW = Math.Max(4.0, sample.WidthIncludingTrailingWhitespace);
        double charH = Math.Max(6.0, sample.Height * 0.90);

        int cols = Math.Max(20, (int)Math.Floor(pixelWidth / charW));
        int rows = Math.Max(10, (int)Math.Floor(pixelHeight / charH));
        return (cols, rows);
    }

    public AsciiDocument GeneratePhotoDocument(WallpaperOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.MediaPath) || !File.Exists(options.MediaPath))
            throw new FileNotFoundException("Please select a photo file first.", options.MediaPath);

        var fg = options.ForegroundColor.A == 0 ? Color.FromRgb(0xFF, 0xFF, 0xFF) : options.ForegroundColor;
        uint fgArgb = ((uint)fg.A << 24) | ((uint)fg.R << 16) | ((uint)fg.G << 8) | fg.B;

        int widthChars = Math.Clamp(options.DetailWidthChars, 20, 640);
        return _imageConverter.ConvertFromFile(
            options.MediaPath,
            new ImageAsciiOptions(
                WidthChars: widthChars,
                Ramp: options.Ramp,
                Colored: options.ColoredImage,
                Gamma: options.Gamma,
                Brightness: options.Brightness,
                Contrast: options.Contrast,
                Saturation: options.Saturation,
                ColorFilter: options.ColorFilter,
                DefaultForegroundArgb: fgArgb));
    }

    public string RenderAndSavePng(WallpaperOptions options, string? outputPath = null)
    {
        var doc = GeneratePhotoDocument(options);
        Color bg = options.BackgroundColor.A == 0 ? Color.FromRgb(0x00, 0x00, 0x00) : options.BackgroundColor;

        string targetPath = outputPath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "ASCIIPlayground",
            "wallpaper.png");

        _pngRenderer.SaveToPng(
            doc,
            targetPath,
            bg,
            options.FontSize,
            "Consolas",
            options.PixelWidth,
            options.PixelHeight,
            options.StretchToFill);

        return targetPath;
    }

    public string ApplyWallpaper(WallpaperOptions options)
    {
        string pngPath = RenderAndSavePng(options);

        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop", writable: true);
            key?.SetValue("WallpaperStyle", options.StretchToFill ? "2" : "6");
            key?.SetValue("TileWallpaper", "0");
        }
        catch
        {
        }

        if (!SystemParametersInfo(SPI_SETDESKWALLPAPER, 0, pngPath, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE))
        {
            int err = Marshal.GetLastWin32Error();
            throw new IOException($"Windows refused to update the desktop wallpaper (Win32 error {err}).");
        }
        return pngPath;
    }
}
