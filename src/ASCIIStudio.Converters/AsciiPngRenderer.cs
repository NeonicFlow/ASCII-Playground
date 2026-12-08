using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ASCIIStudio.Core.Models;

namespace ASCIIStudio.Converters;

/// <summary>
/// Renders an AsciiDocument into a crisp PNG image without color shifts, cell overlaps, or edge clipping.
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
        bool isArtGrid = document.IsColored && !document.HasCellBackdrop;
        var typeface = new Typeface(
            new FontFamily(isArtGrid ? "Consolas, Cascadia Mono" : fontFamilyName),
            FontStyles.Normal,
            isArtGrid ? FontWeights.Normal : FontWeights.Bold,
            FontStretches.Normal);

        var sample = new FormattedText(
            "M",
            CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            typeface,
            fontSize,
            Brushes.White,
            1.0);

        double charW;
        double charH;
        double naturalW;
        double naturalH;

        if (isArtGrid)
        {
            // Match editor grid cell proportions with extra room so wide Unicode symbols never clip or collide
            charW = Math.Max(sample.WidthIncludingTrailingWhitespace, fontSize * 0.78);
            charH = Math.Max(sample.Height, fontSize * 1.35);
            naturalW = (document.Width * charW) + Math.Max(12.0, charW);
            naturalH = (document.Height * charH) + 8.0;
        }
        else
        {
            var fullRowSample = new FormattedText(
                new string('W', Math.Max(1, document.Width)),
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                typeface,
                fontSize,
                Brushes.White,
                1.0);

            charW = Math.Max(1.0, fullRowSample.WidthIncludingTrailingWhitespace / Math.Max(1, document.Width));
            charH = Math.Max(1.0, Math.Round(sample.Height * 0.90));
            naturalW = Math.Max(fullRowSample.WidthIncludingTrailingWhitespace + 8.0, (document.Width * charW) + 8.0);
            naturalH = (document.Height * charH) + 6.0;
        }

        int padding = exactPixelWidth.HasValue ? 0 : 20;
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

            if (!document.IsColored)
            {
                RenderMonochromeDocument(dc, document, typeface, fontSize, charH, offsetX, offsetY, brushCache);
            }
            else if (isArtGrid)
            {
                RenderArtPerCell(dc, document, typeface, fontSize, charW, charH, offsetX, offsetY, brushCache);
            }
            else
            {
                RenderColoredImageDocument(dc, document, typeface, fontSize, charW, charH, offsetX, offsetY, brushCache);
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

    private static void RenderMonochromeDocument(
        DrawingContext dc,
        AsciiDocument document,
        Typeface typeface,
        double fontSize,
        double charH,
        double offsetX,
        double offsetY,
        Dictionary<uint, SolidColorBrush> brushCache)
    {
        uint fg = document.Cells[0, 0].ForegroundArgb;
        var brush = GetBrush(brushCache, fg);

        for (int y = 0; y < document.Height; y++)
        {
            var rowChars = new char[document.Width];
            bool hasVisible = false;
            for (int x = 0; x < document.Width; x++)
            {
                char ch = document.Cells[y, x].Character;
                if (ch != '\0' && ch != ' ')
                    hasVisible = true;
                rowChars[x] = ch == '\0' ? ' ' : ch;
            }

            if (!hasVisible)
                continue;

            var ft = new FormattedText(
                new string(rowChars),
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                typeface,
                fontSize,
                brush,
                1.0);
            dc.DrawText(ft, new Point(offsetX, offsetY + (y * charH)));
        }
    }

    private static void RenderArtPerCell(
        DrawingContext dc,
        AsciiDocument document,
        Typeface typeface,
        double fontSize,
        double charW,
        double charH,
        double offsetX,
        double offsetY,
        Dictionary<uint, SolidColorBrush> brushCache)
    {
        var glyphCache = new Dictionary<(char, uint), FormattedText>();

        for (int y = 0; y < document.Height; y++)
        {
            double py = offsetY + (y * charH);
            for (int x = 0; x < document.Width; x++)
            {
                var cell = document.Cells[y, x];
                if (cell.Character == '\0' || cell.Character == ' ')
                    continue;

                if (!glyphCache.TryGetValue((cell.Character, cell.ForegroundArgb), out var ft))
                {
                    var brush = GetBrush(brushCache, cell.ForegroundArgb);
                    ft = new FormattedText(
                        cell.Character.ToString(),
                        CultureInfo.InvariantCulture,
                        FlowDirection.LeftToRight,
                        typeface,
                        fontSize,
                        brush,
                        1.0);
                    glyphCache[(cell.Character, cell.ForegroundArgb)] = ft;
                }

                dc.DrawText(ft, new Point(offsetX + (x * charW), py));
            }
        }
    }

    private static void RenderColoredImageDocument(
        DrawingContext dc,
        AsciiDocument document,
        Typeface typeface,
        double fontSize,
        double charW,
        double charH,
        double offsetX,
        double offsetY,
        Dictionary<uint, SolidColorBrush> brushCache)
    {
        if (document.HasCellBackdrop)
        {
            // Render backdrop in a separate aliased DrawingGroup with snapped integer bounds to eliminate row seams and moire
            var tintCache = new Dictionary<uint, SolidColorBrush>();
            var backdropGroup = new DrawingGroup();
            RenderOptions.SetEdgeMode(backdropGroup, EdgeMode.Aliased);

            using (var bdc = backdropGroup.Open())
            {
                for (int y = 0; y < document.Height; y++)
                {
                    double y0 = Math.Round(offsetY + (y * charH));
                    double y1 = Math.Round(offsetY + ((y + 1) * charH));
                    double h = Math.Max(1.0, y1 - y0);

                    int x = 0;
                    while (x < document.Width)
                    {
                        int startX = x;
                        uint fg = document.Cells[y, x].ForegroundArgb;
                        while (x < document.Width && document.Cells[y, x].ForegroundArgb == fg)
                            x++;

                        double x0 = Math.Round(offsetX + (startX * charW));
                        double x1 = Math.Round(offsetX + (x * charW));
                        double w = Math.Max(1.0, x1 - x0);

                        var cellBg = GetTintBrush(tintCache, fg, alpha: 42);
                        bdc.DrawRectangle(cellBg, null, new Rect(x0, y0, w, h));
                    }
                }
            }

            dc.DrawDrawing(backdropGroup);
        }

        for (int y = 0; y < document.Height; y++)
        {
            double py = Math.Round(offsetY + (y * charH));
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

                if (!hasVisible)
                    continue;

                var brush = GetBrush(brushCache, fg);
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

    private static SolidColorBrush GetBrush(Dictionary<uint, SolidColorBrush> cache, uint argb)
    {
        if (cache.TryGetValue(argb, out var brush))
            return brush;

        var color = Color.FromArgb(
            (byte)((argb >> 24) & 0xFF),
            (byte)((argb >> 16) & 0xFF),
            (byte)((argb >> 8) & 0xFF),
            (byte)(argb & 0xFF));
        brush = new SolidColorBrush(color);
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
