using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ASCIIStudio.Core.Models;

namespace ASCIIStudio.Converters;

public enum AsciiColorFilter
{
    Original = 0,
    Grayscale = 1,
    Sepia = 2,
    MatrixGreen = 3,
    CyberBlue = 4,
    Amber = 5,
    NeonPurple = 6
}

public sealed record ImageAsciiOptions(
    int WidthChars = 100,
    string Ramp = " .:-=+*#%@",
    bool Invert = false,
    bool Colored = false,
    double Gamma = 1.0,
    double Brightness = 0.0,
    double Contrast = 1.0,
    double Saturation = 1.0,
    AsciiColorFilter ColorFilter = AsciiColorFilter.Original,
    double CharAspectRatio = 0.5,
    int? FixedHeightChars = null,
    uint DefaultForegroundArgb = 0xFFFFFFFF);

/// <summary>
/// Converts raster images (PNG/JPG/BMP/GIF or BitmapSource) into ASCII or colored ASCII documents with rich color controls.
/// </summary>
public sealed class ImageToAsciiConverter
{
    public static readonly IReadOnlyDictionary<string, string> RampPresets =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Standard (10)"] = " .:-=+*#%@",
            ["Detailed (70)"] = " .'`^\",:;Il!i><~+_-?][}{1)(|\\/tfjrxnuvczXYUJCLQ0OZmwqpdbkhao*#MW&8%B@$",
            ["Blocks (5)"] = " ░▒▓█",
            ["Compact (5)"] = " .oO#@",
            ["Binary (2)"] = " █"
        };

    public BitmapSource LoadBitmap(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            throw new FileNotFoundException("Image file was not found.", filePath);

        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.UriSource = new Uri(Path.GetFullPath(filePath), UriKind.Absolute);
        bitmap.EndInit();
        bitmap.Freeze();
        return bitmap;
    }

    public AsciiDocument ConvertFromFile(string filePath, ImageAsciiOptions options)
    {
        var bitmap = LoadBitmap(filePath);
        return Convert(bitmap, options);
    }

    public AsciiDocument Convert(BitmapSource source, ImageAsciiOptions options)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(options);

        string ramp = string.IsNullOrEmpty(options.Ramp) ? " .:-=+*#%@" : options.Ramp;
        int outW = Math.Clamp(options.WidthChars, 8, 640);

        double aspect = (double)source.PixelHeight / Math.Max(1, source.PixelWidth);
        int outH = options.FixedHeightChars.HasValue
            ? Math.Clamp(options.FixedHeightChars.Value, 4, 360)
            : Math.Clamp((int)Math.Round(outW * aspect * Math.Clamp(options.CharAspectRatio, 0.25, 1.0)), 4, 360);

        var bgra = source.Format == PixelFormats.Bgra32
            ? source
            : new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);

        int srcW = bgra.PixelWidth;
        int srcH = bgra.PixelHeight;
        int stride = srcW * 4;
        byte[] pixels = new byte[srcH * stride];
        bgra.CopyPixels(new Int32Rect(0, 0, srcW, srcH), pixels, stride, 0);

        double gamma = Math.Clamp(options.Gamma, 0.2, 3.0);
        double brightness = Math.Clamp(options.Brightness, -0.5, 0.5);
        double contrast = Math.Clamp(options.Contrast, 0.4, 2.2);
        double saturation = Math.Clamp(options.Saturation, 0.0, 2.5);
        bool useColor = options.Colored || options.ColorFilter != AsciiColorFilter.Original;

        var doc = new AsciiDocument(outW, outH, useColor, options.DefaultForegroundArgb)
        {
            HasCellBackdrop = useColor
        };

        double cellW = (double)srcW / outW;
        double cellH = (double)srcH / outH;
        int maxRampIdx = ramp.Length - 1;

        for (int y = 0; y < outH; y++)
        {
            int sy0 = Math.Clamp((int)(y * cellH), 0, srcH - 1);
            int sy1 = Math.Clamp((int)((y + 1) * cellH), sy0 + 1, srcH);

            for (int x = 0; x < outW; x++)
            {
                int sx0 = Math.Clamp((int)(x * cellW), 0, srcW - 1);
                int sx1 = Math.Clamp((int)((x + 1) * cellW), sx0 + 1, srcW);

                long sumR = 0, sumG = 0, sumB = 0, count = 0;
                for (int py = sy0; py < sy1; py++)
                {
                    int rowOffset = py * stride;
                    for (int px = sx0; px < sx1; px++)
                    {
                        int idx = rowOffset + (px * 4);
                        byte b = pixels[idx];
                        byte g = pixels[idx + 1];
                        byte r = pixels[idx + 2];
                        byte a = pixels[idx + 3];

                        if (a < 255)
                        {
                            r = (byte)((r * a) / 255);
                            g = (byte)((g * a) / 255);
                            b = (byte)((b * a) / 255);
                        }

                        sumR += r;
                        sumG += g;
                        sumB += b;
                        count++;
                    }
                }

                double rf = (sumR / Math.Max(1.0, count)) / 255.0;
                double gf = (sumG / Math.Max(1.0, count)) / 255.0;
                double bf = (sumB / Math.Max(1.0, count)) / 255.0;

                // Brightness + Contrast + Gamma per channel
                rf = ApplyTone(rf, brightness, contrast, gamma);
                gf = ApplyTone(gf, brightness, contrast, gamma);
                bf = ApplyTone(bf, brightness, contrast, gamma);

                double lum = Math.Clamp((0.2126 * rf) + (0.7152 * gf) + (0.0722 * bf), 0.0, 1.0);

                // Saturation
                rf = Math.Clamp(lum + (rf - lum) * saturation, 0.0, 1.0);
                gf = Math.Clamp(lum + (gf - lum) * saturation, 0.0, 1.0);
                bf = Math.Clamp(lum + (bf - lum) * saturation, 0.0, 1.0);

                // Color Filter / Tint
                (rf, gf, bf) = ApplyFilter(rf, gf, bf, lum, options.ColorFilter);

                double glyphLum = options.Invert ? 1.0 - lum : lum;
                int rampIdx = Math.Clamp((int)Math.Round(glyphLum * maxRampIdx), 0, maxRampIdx);
                char glyph = ramp[rampIdx];

                uint fg = useColor
                    ? (0xFF000000u
                        | ((uint)Math.Clamp((int)Math.Round(rf * 255.0), 0, 255) << 16)
                        | ((uint)Math.Clamp((int)Math.Round(gf * 255.0), 0, 255) << 8)
                        | (uint)Math.Clamp((int)Math.Round(bf * 255.0), 0, 255))
                    : options.DefaultForegroundArgb;

                doc.Cells[y, x] = new AsciiCell(glyph, fg);
            }
        }

        return doc;
    }

    private static double ApplyTone(double c, double brightness, double contrast, double gamma)
    {
        double v = Math.Clamp(c + brightness, 0.0, 1.0);
        v = Math.Clamp(((v - 0.5) * contrast) + 0.5, 0.0, 1.0);
        return Math.Pow(v, 1.0 / gamma);
    }

    private static (double R, double G, double B) ApplyFilter(double r, double g, double b, double lum, AsciiColorFilter filter)
    {
        return filter switch
        {
            AsciiColorFilter.Grayscale => (lum, lum, lum),
            AsciiColorFilter.Sepia => (
                Math.Clamp(r * 0.393 + g * 0.769 + b * 0.189, 0.0, 1.0),
                Math.Clamp(r * 0.349 + g * 0.686 + b * 0.168, 0.0, 1.0),
                Math.Clamp(r * 0.272 + g * 0.534 + b * 0.131, 0.0, 1.0)),
            AsciiColorFilter.MatrixGreen => (lum * 0.18, Math.Min(1.0, lum * 1.15), lum * 0.25),
            AsciiColorFilter.CyberBlue => (lum * 0.22, Math.Min(1.0, lum * 0.85), Math.Min(1.0, lum * 1.25)),
            AsciiColorFilter.Amber => (Math.Min(1.0, lum * 1.2), lum * 0.72, lum * 0.12),
            AsciiColorFilter.NeonPurple => (Math.Min(1.0, lum * 1.05), lum * 0.35, Math.Min(1.0, lum * 1.25)),
            _ => (r, g, b)
        };
    }
}
