using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ASCIIStudio.Core.Models;

namespace ASCIIStudio.Converters;

/// <summary>
/// Renders an AsciiDocument into a crisp, high-contrast PNG image using WPF RenderTargetBitmap without edge clipping.
/// </summary>
public sealed class AsciiPngRenderer
{
    public void SaveToPng(
        AsciiDocument document,
        string outputPath,
        Color backgroundColor,
        double fontSize = 14.0,
        string fontFamilyName = "Consolas",
        int? exactPixelWidth = null,
        int? exactPixelHeight = null,
        bool stretchToFill = false)
    {
        ArgumentNullException.ThrowIfNull(document);

        var bitmap = RenderToBitmap(
            document,
            backgroundColor,
            fontSize,
            fontFamilyName,
            exactPixelWidth,
            exactPixelHeight,
            stretchToFill);

        string? dir = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));

        using var fs = new FileStream(outputPath, FileMode.Create, FileAccess.Write, FileShare.None);
        encoder.Save(fs);
    }

    public RenderTargetBitmap RenderToBitmap(
        AsciiDocument document,
        Color backgroundColor,
        double fontSize = 14.0,
        string fontFamilyName = "Consolas",
        int? exactPixelWidth = null,
        int? exactPixelHeight = null,
        bool stretchToFill = false)
    {
        var typeface = new Typeface(
            new FontFamily(fontFamilyName),
            FontStyles.Normal,
            FontWeights.Bold,
            FontStretches.Normal);

        var sample = new FormattedText(
            "M",
            CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            typeface,
            fontSize,
            Brushes.White,
            1.0);

        // Measure a full-width row to include cumulative kerning and right-side glyph overhangs
        var fullRowSample = new FormattedText(
            new string('W', Math.Max(1, document.Width)),
            CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            typeface,
            fontSize,
            Brushes.White,
            1.0);

        double charW = Math.Max(1.0, fullRowSample.WidthIncludingTrailingWhitespace / Math.Max(1, document.Width));
        double charH = Math.Max(1.0, sample.Height * 0.90);

        double naturalW = Math.Max(fullRowSample.WidthIncludingTrailingWhitespace + 8.0, (document.Width * charW) + 8.0);
        double naturalH = (document.Height * charH) + 6.0;

        int padding = exactPixelWidth.HasValue ? 0 : 16;
        int imgW = exactPixelWidth ?? Math.Max(1, (int)Math.Ceiling(naturalW + (padding * 2)));
        int imgH = exactPixelHeight ?? Math.Max(1, (int)Math.Ceiling(naturalH + (padding * 2)));

        var visual = new DrawingVisual();
        TextOptions.SetTextRenderingMode(visual, TextRenderingMode.Grayscale);

        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(new SolidColorBrush(backgroundColor), null, new Rect(0, 0, imgW, imgH));

            double offsetX = padding;
            double offsetY = padding;

            if (exactPixelWidth.HasValue && exactPixelHeight.HasValue && naturalW > 0 && naturalH > 0)
            {
                const double safeMargin = 6.0;
                double availW = Math.Max(1.0, imgW - (safeMargin * 2));
                double availH = Math.Max(1.0, imgH - (safeMargin * 2));

                double scaleX = stretchToFill ? availW / naturalW : Math.Min(availW / naturalW, availH / naturalH);
                double scaleY = stretchToFill ? availH / naturalH : scaleX;

                double centeredX = (imgW - (naturalW * scaleX)) / 2.0;
                double centeredY = (imgH - (naturalH * scaleY)) / 2.0;
                dc.PushTransform(new TranslateTransform(centeredX, centeredY));
                dc.PushTransform(new ScaleTransform(scaleX, scaleY));
                offsetX = 4.0;
                offsetY = 3.0;
            }

            var brushCache = new Dictionary<uint, SolidColorBrush>();
            var tintCache = new Dictionary<uint, SolidColorBrush>();

            for (int y = 0; y < document.Height; y++)
            {
                double py = offsetY + (y * charH);
                if (!document.IsColored)
                {
                    var rowChars = new char[document.Width];
                    uint fg = document.Cells[y, 0].ForegroundArgb;
                    for (int x = 0; x < document.Width; x++)
                    {
                        char ch = document.Cells[y, x].Character;
                        rowChars[x] = ch == '\0' ? ' ' : ch;
                    }

                    var brush = GetBrush(brushCache, fg, liftBrightness: false);
                    var ft = new FormattedText(
                        new string(rowChars),
                        CultureInfo.InvariantCulture,
                        FlowDirection.LeftToRight,
                        typeface,
                        fontSize,
                        brush,
                        1.0);
                    dc.DrawText(ft, new Point(offsetX, py));
                }
                else
                {
                    int x = 0;
                    while (x < document.Width)
                    {
                        int startX = x;
                        uint fg = document.Cells[y, x].ForegroundArgb;
                        while (x < document.Width && document.Cells[y, x].ForegroundArgb == fg)
                            x++;

                        int len = x - startX;
                        var span = new char[len];
                        bool hasVisible = false;
                        for (int k = 0; k < len; k++)
                        {
                            char ch = document.Cells[y, startX + k].Character;
                            if (ch != '\0' && ch != ' ')
                                hasVisible = true;
                            span[k] = ch == '\0' ? ' ' : ch;
                        }

                        var cellBg = GetTintBrush(tintCache, fg, alpha: 48);
                        dc.DrawRectangle(cellBg, null, new Rect(offsetX + (startX * charW), py, len * charW + 0.5, charH + 0.5));

                        if (!hasVisible)
                            continue;

                        var brush = GetBrush(brushCache, fg, liftBrightness: true);
                        var ft = new FormattedText(
                            new string(span),
                            CultureInfo.InvariantCulture,
                            FlowDirection.LeftToRight,
                            typeface,
                            fontSize,
                            brush,
                            1.0);
                        dc.DrawText(ft, new Point(offsetX + (startX * charW), py));
                    }
                }
            }

            if (exactPixelWidth.HasValue && exactPixelHeight.HasValue)
            {
                dc.Pop();
                dc.Pop();
            }
        }

        var rtb = new RenderTargetBitmap(imgW, imgH, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(visual);
        rtb.Freeze();
        return rtb;
    }

    private static SolidColorBrush GetBrush(Dictionary<uint, SolidColorBrush> cache, uint argb, bool liftBrightness)
    {
        if (cache.TryGetValue(argb, out var brush))
            return brush;

        byte a = (byte)((argb >> 24) & 0xFF);
        byte r = (byte)((argb >> 16) & 0xFF);
        byte g = (byte)((argb >> 8) & 0xFF);
        byte b = (byte)(argb & 0xFF);

        if (liftBrightness)
        {
            r = (byte)Math.Min(255, (int)Math.Round(r * 1.18 + 12));
            g = (byte)Math.Min(255, (int)Math.Round(g * 1.18 + 12));
            b = (byte)Math.Min(255, (int)Math.Round(b * 1.18 + 12));
        }

        brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        cache[argb] = brush;
        return brush;
    }

    private static SolidColorBrush GetTintBrush(Dictionary<uint, SolidColorBrush> cache, uint argb, byte alpha)
    {
        if (cache.TryGetValue(argb, out var brush))
            return brush;

        var color = Color.FromArgb(
            alpha,
            (byte)((argb >> 16) & 0xFF),
            (byte)((argb >> 8) & 0xFF),
            (byte)(argb & 0xFF));
        brush = new SolidColorBrush(color);
        brush.Freeze();
        cache[argb] = brush;
        return brush;
    }
}
