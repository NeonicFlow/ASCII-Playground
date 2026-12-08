using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ASCIIStudio.Core.Models;

namespace ASCIIStudio.UI.Controls;

/// <summary>
/// High-performance cached ASCII viewer matching stock photo brightness and vibrant RGB colors without UI-thread freezes.
/// </summary>
public sealed class AsciiDocumentViewer : FrameworkElement
{
    private readonly Dictionary<uint, SolidColorBrush> _brushCache = new();
    private readonly Dictionary<uint, SolidColorBrush> _tintCache = new();
    private BitmapSource? _cachedBitmap;
    private double _charW = 6.6;
    private double _charH = 11.0;
    private int _renderWidth;
    private int _renderHeight;

    public static readonly DependencyProperty DocumentProperty =
        DependencyProperty.Register(nameof(Document), typeof(AsciiDocument), typeof(AsciiDocumentViewer),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender, OnVisualChanged));

    public static readonly DependencyProperty FontSizeProperty =
        DependencyProperty.Register(nameof(FontSize), typeof(double), typeof(AsciiDocumentViewer),
            new FrameworkPropertyMetadata(11.0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender, OnVisualChanged));

    public static readonly DependencyProperty FontFamilyProperty =
        DependencyProperty.Register(nameof(FontFamily), typeof(FontFamily), typeof(AsciiDocumentViewer),
            new FrameworkPropertyMetadata(new FontFamily("Consolas, Cascadia Mono"), FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender, OnVisualChanged));

    public static readonly DependencyProperty ForegroundProperty =
        DependencyProperty.Register(nameof(Foreground), typeof(Brush), typeof(AsciiDocumentViewer),
            new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender, OnVisualChanged));

    public AsciiDocument? Document
    {
        get => (AsciiDocument?)GetValue(DocumentProperty);
        set => SetValue(DocumentProperty, value);
    }

    public double FontSize
    {
        get => (double)GetValue(FontSizeProperty);
        set => SetValue(FontSizeProperty, value);
    }

    public FontFamily FontFamily
    {
        get => (FontFamily)GetValue(FontFamilyProperty);
        set => SetValue(FontFamilyProperty, value);
    }

    public Brush Foreground
    {
        get => (Brush)GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    private static void OnVisualChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AsciiDocumentViewer viewer)
            viewer.RebuildCache();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var doc = Document;
        if (doc == null)
            return new Size(0, 0);

        MeasureGlyphBox();
        return new Size(Math.Ceiling(doc.Width * _charW), Math.Ceiling(doc.Height * _charH));
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        if (_cachedBitmap != null)
            drawingContext.DrawImage(_cachedBitmap, new Rect(0, 0, _renderWidth, _renderHeight));
    }

    private void MeasureGlyphBox()
    {
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var typeface = new Typeface(FontFamily, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
        var ft = new FormattedText("M", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface, Math.Max(3.0, FontSize), Brushes.White, dpi);
        _charW = Math.Max(1.5, ft.WidthIncludingTrailingWhitespace);
        _charH = Math.Max(3.0, Math.Round(ft.Height * 0.90));
    }

    private void RebuildCache()
    {
        var doc = Document;
        if (doc == null)
        {
            _cachedBitmap = null;
            InvalidateMeasure();
            InvalidateVisual();
            return;
        }

        MeasureGlyphBox();
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var typeface = new Typeface(FontFamily, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
        double fontSize = Math.Max(3.0, FontSize);

        _renderWidth = Math.Clamp((int)Math.Ceiling(doc.Width * _charW) + 4, 1, 6144);
        _renderHeight = Math.Clamp((int)Math.Ceiling(doc.Height * _charH) + 4, 1, 6144);

        var visual = new DrawingVisual();
        TextOptions.SetTextRenderingMode(visual, TextRenderingMode.Grayscale);
        using (var dc = visual.RenderOpen())
        {
            if (!doc.IsColored)
            {
                Brush monoBrush = Foreground ?? Brushes.White;
                for (int y = 0; y < doc.Height; y++)
                {
                    var row = new char[doc.Width];
                    for (int x = 0; x < doc.Width; x++)
                    {
                        char ch = doc.Cells[y, x].Character;
                        row[x] = ch == '\0' ? ' ' : ch;
                    }

                    string line = new string(row);
                    if (string.IsNullOrWhiteSpace(line)) continue;

                    var ft = new FormattedText(line, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                        typeface, fontSize, monoBrush, dpi);
                    dc.DrawText(ft, new Point(0, y * _charH));
                }
            }
            else
            {
                if (doc.HasCellBackdrop)
                {
                    var backdropGroup = new DrawingGroup();
                    RenderOptions.SetEdgeMode(backdropGroup, EdgeMode.Aliased);
                    using (var bdc = backdropGroup.Open())
                    {
                        for (int y = 0; y < doc.Height; y++)
                        {
                            double y0 = Math.Round(y * _charH);
                            double y1 = Math.Round((y + 1) * _charH);
                            double h = Math.Max(1.0, y1 - y0);

                            int x = 0;
                            while (x < doc.Width)
                            {
                                uint qColor = QuantizeColor(doc.Cells[y, x].ForegroundArgb);
                                uint rawColor = doc.Cells[y, x].ForegroundArgb;
                                int startX = x;
                                while (x < doc.Width && QuantizeColor(doc.Cells[y, x].ForegroundArgb) == qColor)
                                    x++;

                                double x0 = Math.Round(startX * _charW);
                                double x1 = Math.Round(x * _charW);
                                bdc.DrawRectangle(GetTintBrush(rawColor, alpha: 42), null,
                                    new Rect(x0, y0, Math.Max(1.0, x1 - x0), h));
                            }
                        }
                    }
                    dc.DrawDrawing(backdropGroup);
                }

                for (int y = 0; y < doc.Height; y++)
                {
                    double py = Math.Round(y * _charH);
                    int x = 0;
                    while (x < doc.Width)
                    {
                        uint qColor = QuantizeColor(doc.Cells[y, x].ForegroundArgb);
                        uint rawColor = doc.Cells[y, x].ForegroundArgb;
                        int startX = x;
                        var chars = new List<char>(32);

                        while (x < doc.Width && QuantizeColor(doc.Cells[y, x].ForegroundArgb) == qColor)
                        {
                            char ch = doc.Cells[y, x].Character;
                            chars.Add(ch == '\0' ? ' ' : ch);
                            x++;
                        }

                        string span = new string(chars.ToArray());
                        if (string.IsNullOrWhiteSpace(span))
                            continue;

                        var brush = GetBrush(rawColor);
                        var ft = new FormattedText(span, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                            typeface, fontSize, brush, dpi);
                        dc.DrawText(ft, new Point(startX * _charW, py));
                    }
                }
            }
        }

        var rtb = new RenderTargetBitmap(_renderWidth, _renderHeight, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(visual);
        rtb.Freeze();
        _cachedBitmap = rtb;

        InvalidateMeasure();
        InvalidateVisual();
    }

    private static uint QuantizeColor(uint argb) => argb & 0xFFF8F8F8u;

    private SolidColorBrush GetBrush(uint argb)
    {
        if (_brushCache.TryGetValue(argb, out var brush))
            return brush;

        var c = Color.FromArgb(
            (byte)((argb >> 24) & 0xFF),
            (byte)((argb >> 16) & 0xFF),
            (byte)((argb >> 8) & 0xFF),
            (byte)(argb & 0xFF));
        brush = new SolidColorBrush(c);
        brush.Freeze();
        _brushCache[argb] = brush;
        return brush;
    }

    private SolidColorBrush GetTintBrush(uint argb, byte alpha)
    {
        if (_tintCache.TryGetValue(argb, out var brush))
            return brush;

        var c = Color.FromArgb(
            alpha,
            (byte)((argb >> 16) & 0xFF),
            (byte)((argb >> 8) & 0xFF),
            (byte)(argb & 0xFF));
        brush = new SolidColorBrush(c);
        brush.Freeze();
        _tintCache[argb] = brush;
        return brush;
    }
}
