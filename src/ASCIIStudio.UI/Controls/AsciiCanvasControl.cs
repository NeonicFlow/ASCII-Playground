using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using ASCIIStudio.Core.Editor;
using ASCIIStudio.UI.ViewModels;

namespace ASCIIStudio.UI.Controls;

/// <summary>
/// High-FPS multi-layer ASCII editor surface with cached base DrawingGroup, tiled grid, right-click erase, mirror X, and zoom.
/// </summary>
public sealed class AsciiCanvasControl : FrameworkElement
{
    private const double BaseCellW = 12.0;
    private const double BaseCellH = 20.0;

    private readonly Typeface _typeface = new(new FontFamily("Consolas, Cascadia Mono"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    private readonly Dictionary<uint, SolidColorBrush> _brushCache = new();
    private readonly Dictionary<(char, uint, int), FormattedText> _glyphCache = new();
    private DrawingGroup? _cachedBase;

    private bool _isDragging;
    private bool _isRightErasing;
    private (int x, int y) _dragStart;
    private (int x, int y) _hoverCell = (-1, -1);
    private (int x, int y) _lastStrokeCell = (-1, -1);
    private readonly List<(int x, int y)> _activeStrokePoints = [];
    private readonly HashSet<(int x, int y)> _activeStrokeSet = [];

    public static readonly DependencyProperty ViewModelProperty =
        DependencyProperty.Register(nameof(ViewModel), typeof(AsciiEditorViewModel), typeof(AsciiCanvasControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender, OnBaseInvalidated));

    public static readonly DependencyProperty RevisionProperty =
        DependencyProperty.Register(nameof(Revision), typeof(int), typeof(AsciiCanvasControl),
            new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender, OnBaseInvalidated));

    public static readonly DependencyProperty ShowGridProperty =
        DependencyProperty.Register(nameof(ShowGrid), typeof(bool), typeof(AsciiCanvasControl),
            new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender, OnBaseInvalidated));

    public static readonly DependencyProperty ZoomProperty =
        DependencyProperty.Register(nameof(Zoom), typeof(double), typeof(AsciiCanvasControl),
            new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender, OnBaseInvalidated));

    public static readonly DependencyProperty UnderlayOpacityProperty =
        DependencyProperty.Register(nameof(UnderlayOpacity), typeof(double), typeof(AsciiCanvasControl),
            new FrameworkPropertyMetadata(0.25, FrameworkPropertyMetadataOptions.AffectsRender, OnBaseInvalidated));

    public static readonly DependencyProperty UnderlayImageProperty =
        DependencyProperty.Register(nameof(UnderlayImage), typeof(ImageSource), typeof(AsciiCanvasControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnBaseInvalidated));

    public static readonly DependencyProperty CanvasBackgroundProperty =
        DependencyProperty.Register(nameof(CanvasBackground), typeof(Color), typeof(AsciiCanvasControl),
            new FrameworkPropertyMetadata(Colors.Black, FrameworkPropertyMetadataOptions.AffectsRender, OnBaseInvalidated));

    public AsciiEditorViewModel? ViewModel
    {
        get => (AsciiEditorViewModel?)GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }

    public int Revision
    {
        get => (int)GetValue(RevisionProperty);
        set => SetValue(RevisionProperty, value);
    }

    public bool ShowGrid
    {
        get => (bool)GetValue(ShowGridProperty);
        set => SetValue(ShowGridProperty, value);
    }

    public double Zoom
    {
        get => (double)GetValue(ZoomProperty);
        set => SetValue(ZoomProperty, value);
    }

    public double UnderlayOpacity
    {
        get => (double)GetValue(UnderlayOpacityProperty);
        set => SetValue(UnderlayOpacityProperty, value);
    }

    public ImageSource? UnderlayImage
    {
        get => (ImageSource?)GetValue(UnderlayImageProperty);
        set => SetValue(UnderlayImageProperty, value);
    }

    public Color CanvasBackground
    {
        get => (Color)GetValue(CanvasBackgroundProperty);
        set => SetValue(CanvasBackgroundProperty, value);
    }

    private double CellW => BaseCellW * Math.Clamp(Zoom, 0.3, 3.0);
    private double CellH => BaseCellH * Math.Clamp(Zoom, 0.3, 3.0);

    public AsciiCanvasControl()
    {
        Focusable = true;
        Cursor = Cursors.Cross;
        TextOptions.SetTextRenderingMode(this, TextRenderingMode.Grayscale);
    }

    private static void OnBaseInvalidated(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AsciiCanvasControl ctrl)
        {
            ctrl._cachedBase = null;
            ctrl.InvalidateMeasure();
            ctrl.InvalidateVisual();
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (ViewModel == null)
            return new Size(300, 200);

        return new Size(ViewModel.Canvas.Width * CellW, ViewModel.Canvas.Height * CellH);
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        base.OnMouseDown(e);
        if (ViewModel == null) return;

        var cell = HitTest(e.GetPosition(this));
        if (cell.x < 0) return;

        Focus();
        CaptureMouse();
        _dragStart = cell;
        _hoverCell = cell;
        _lastStrokeCell = cell;

        if (e.ChangedButton == MouseButton.Right)
        {
            _isDragging = true;
            _isRightErasing = true;
            _activeStrokePoints.Clear();
            _activeStrokeSet.Clear();
            AddStrokePointWithMirror(cell);
            InvalidateVisual();
            return;
        }

        if (e.ChangedButton != MouseButton.Left)
        {
            ReleaseMouseCapture();
            return;
        }

        _isRightErasing = false;

        switch (ViewModel.ActiveTool)
        {
            case EditorTool.Eyedropper:
                var (pickedChar, pickedColor) = ViewModel.Canvas.PickCell(cell.x, cell.y);
                if (pickedChar != ' ')
                {
                    ViewModel.SelectedGlyph = pickedChar;
                    ViewModel.SelectedColorHex = $"#{(pickedColor >> 16) & 0xFF:X2}{(pickedColor >> 8) & 0xFF:X2}{pickedColor & 0xFF:X2}";
                }
                ReleaseMouseCapture();
                return;

            case EditorTool.Fill:
                ViewModel.Canvas.FloodFill(cell.x, cell.y, ViewModel.SelectedGlyph, ViewModel.SelectedColorArgb);
                ViewModel.NotifyCanvasChanged();
                ReleaseMouseCapture();
                return;

            case EditorTool.Text:
                ViewModel.Canvas.StampText(cell.x, cell.y, ViewModel.StampText, ViewModel.SelectedColorArgb);
                ViewModel.NotifyCanvasChanged();
                ReleaseMouseCapture();
                return;

            case EditorTool.Brush:
            case EditorTool.Eraser:
                _isDragging = true;
                _activeStrokePoints.Clear();
                _activeStrokeSet.Clear();
                AddStrokePointWithMirror(cell);
                InvalidateVisual();
                return;

            case EditorTool.Line:
            case EditorTool.RectOutline:
            case EditorTool.RectFilled:
                _isDragging = true;
                InvalidateVisual();
                return;
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (ViewModel == null) return;

        var cell = HitTest(e.GetPosition(this));
        if (cell == _hoverCell) return;

        _hoverCell = cell;
        if (cell.x >= 0)
            ViewModel.CursorCoords = $"X:{cell.x} Y:{cell.y}";

        if (_isDragging && cell.x >= 0 && (_isRightErasing || ViewModel.ActiveTool is EditorTool.Brush or EditorTool.Eraser))
        {
            if (_lastStrokeCell != cell)
            {
                foreach (var pt in AsciiCanvas.GetBresenhamPoints(_lastStrokeCell.x, _lastStrokeCell.y, cell.x, cell.y))
                    AddStrokePointWithMirror(pt);
                _lastStrokeCell = cell;
            }
        }

        InvalidateVisual();
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        base.OnMouseUp(e);
        if (ViewModel == null || !_isDragging)
            return;

        if (e.ChangedButton != MouseButton.Left && e.ChangedButton != MouseButton.Right)
            return;

        var endCell = HitTest(e.GetPosition(this));
        if (endCell.x < 0) endCell = _hoverCell.x >= 0 ? _hoverCell : _dragStart;

        if (_isRightErasing || ViewModel.ActiveTool == EditorTool.Eraser)
        {
            ViewModel.Canvas.DrawStrokeBatch(_activeStrokePoints, '\0', ViewModel.SelectedColorArgb, isEraser: true);
        }
        else
        {
            switch (ViewModel.ActiveTool)
            {
                case EditorTool.Brush:
                    ViewModel.Canvas.DrawStrokeBatch(_activeStrokePoints, ViewModel.SelectedGlyph, ViewModel.SelectedColorArgb, isEraser: false);
                    break;

                case EditorTool.Line:
                    var linePts = AsciiCanvas.GetBresenhamPoints(_dragStart.x, _dragStart.y, endCell.x, endCell.y);
                    ViewModel.Canvas.DrawStrokeBatch(WithMirror(linePts), ViewModel.SelectedGlyph, ViewModel.SelectedColorArgb);
                    break;

                case EditorTool.RectOutline:
                    ViewModel.Canvas.DrawRectangle(_dragStart.x, _dragStart.y, endCell.x, endCell.y, ViewModel.SelectedGlyph, ViewModel.SelectedColorArgb, filled: false);
                    break;

                case EditorTool.RectFilled:
                    ViewModel.Canvas.DrawRectangle(_dragStart.x, _dragStart.y, endCell.x, endCell.y, ViewModel.SelectedGlyph, ViewModel.SelectedColorArgb, filled: true);
                    break;
            }
        }

        _isDragging = false;
        _isRightErasing = false;
        _activeStrokePoints.Clear();
        _activeStrokeSet.Clear();
        ReleaseMouseCapture();
        ViewModel.NotifyCanvasChanged();
        InvalidateVisual();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (!_isDragging && _hoverCell.x >= 0)
        {
            _hoverCell = (-1, -1);
            InvalidateVisual();
        }
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        if (ViewModel == null) return;

        var canvas = ViewModel.Canvas;
        EnsureBaseDrawing(canvas);
        if (_cachedBase != null)
            dc.DrawDrawing(_cachedBase);

        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        if (_isDragging)
        {
            var previewBrush = GetBrush(ViewModel.SelectedColorArgb);
            var bgBrush = GetBrush(0xFF000000u | ((uint)CanvasBackground.R << 16) | ((uint)CanvasBackground.G << 8) | CanvasBackground.B);
            bool isErase = _isRightErasing || ViewModel.ActiveTool == EditorTool.Eraser;
            char previewGlyph = isErase ? ' ' : ViewModel.SelectedGlyph;

            foreach (var (px, py) in GetPreviewPoints())
            {
                if (px < 0 || py < 0 || px >= canvas.Width || py >= canvas.Height) continue;
                if (isErase)
                    dc.DrawRectangle(bgBrush, null, new Rect(px * CellW + 0.5, py * CellH + 0.5, CellW - 1, CellH - 1));
                else
                    dc.DrawText(GetGlyphFormatted(previewGlyph, ViewModel.SelectedColorArgb, previewBrush, dpi),
                        new Point((px * CellW) + (1.5 * Zoom), (py * CellH) + (1.0 * Zoom)));
            }
        }

        if (_hoverCell.x >= 0 && _hoverCell.x < canvas.Width && _hoverCell.y >= 0 && _hoverCell.y < canvas.Height)
        {
            var accentBrush = TryFindResource("AccentBrush") as Brush ?? Brushes.White;
            dc.DrawRectangle(null, new Pen(accentBrush, 1.2),
                new Rect(_hoverCell.x * CellW, _hoverCell.y * CellH, CellW, CellH));
        }
    }

    private void EnsureBaseDrawing(AsciiCanvas canvas)
    {
        if (_cachedBase != null || ViewModel == null) return;

        var group = new DrawingGroup();
        using (var dc = group.Open())
        {
            double cw = CellW;
            double ch = CellH;
            double totalW = canvas.Width * cw;
            double totalH = canvas.Height * ch;

            var bgBrush = GetBrush(0xFF000000u | ((uint)CanvasBackground.R << 16) | ((uint)CanvasBackground.G << 8) | CanvasBackground.B);
            var borderBrush = TryFindResource("BorderBrush") as Brush ?? Brushes.Gray;

            dc.DrawRectangle(bgBrush, new Pen(borderBrush, 1), new Rect(0, 0, totalW, totalH));

            if (UnderlayImage != null && UnderlayOpacity > 0.01)
            {
                dc.PushOpacity(Math.Clamp(UnderlayOpacity, 0.0, 1.0));
                dc.DrawImage(UnderlayImage, new Rect(0, 0, totalW, totalH));
                dc.Pop();
            }

            if (ShowGrid)
            {
                var gridPen = new Pen(borderBrush, 0.45);
                gridPen.Freeze();
                var tileDrawing = new GeometryDrawing(null, gridPen,
                    Geometry.Parse($"M 0,{ch.ToString(CultureInfo.InvariantCulture)} L {cw.ToString(CultureInfo.InvariantCulture)},{ch.ToString(CultureInfo.InvariantCulture)} L {cw.ToString(CultureInfo.InvariantCulture)},0"));
                tileDrawing.Freeze();
                var gridBrush = new DrawingBrush(tileDrawing)
                {
                    TileMode = TileMode.Tile,
                    Viewport = new Rect(0, 0, cw, ch),
                    ViewportUnits = BrushMappingMode.Absolute,
                    Opacity = 0.45
                };
                gridBrush.Freeze();
                dc.DrawRectangle(gridBrush, null, new Rect(0, 0, totalW, totalH));
            }

            var doc = ViewModel.BuildFlattened();
            double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;

            for (int y = 0; y < doc.Height; y++)
            {
                for (int x = 0; x < doc.Width; x++)
                {
                    var cell = doc.Cells[y, x];
                    if (cell.Character == '\0' || cell.Character == ' ')
                        continue;

                    var ft = GetGlyphFormatted(cell.Character, cell.ForegroundArgb, GetBrush(cell.ForegroundArgb), dpi);
                    dc.DrawText(ft, new Point((x * cw) + (1.5 * Zoom), (y * ch) + (1.0 * Zoom)));
                }
            }
        }
        group.Freeze();
        _cachedBase = group;
    }

    private void AddStrokePointWithMirror((int x, int y) pt)
    {
        int size = Math.Clamp(ViewModel?.BrushSize ?? 1, 1, 10);
        int half = size / 2;

        for (int dy = 0; dy < size; dy++)
        {
            for (int dx = 0; dx < size; dx++)
            {
                var p = (pt.x + dx - half, pt.y + dy - half);
                AddPointAndMirrors(p);
            }
        }
    }

    private void AddPointAndMirrors((int x, int y) pt)
    {
        if (_activeStrokeSet.Add(pt))
            _activeStrokePoints.Add(pt);

        if (ViewModel == null) return;
        int mx = (ViewModel.Canvas.Width - 1) - pt.x;
        int my = (ViewModel.Canvas.Height - 1) - pt.y;

        if (ViewModel.MirrorX && _activeStrokeSet.Add((mx, pt.y)))
            _activeStrokePoints.Add((mx, pt.y));
        if (ViewModel.MirrorY && _activeStrokeSet.Add((pt.x, my)))
            _activeStrokePoints.Add((pt.x, my));
        if (ViewModel.MirrorX && ViewModel.MirrorY && _activeStrokeSet.Add((mx, my)))
            _activeStrokePoints.Add((mx, my));
    }

    private IEnumerable<(int x, int y)> WithMirror(IEnumerable<(int x, int y)> pts)
    {
        foreach (var pt in pts)
        {
            yield return pt;
            if (ViewModel == null) continue;
            int mx = (ViewModel.Canvas.Width - 1) - pt.x;
            int my = (ViewModel.Canvas.Height - 1) - pt.y;
            if (ViewModel.MirrorX) yield return (mx, pt.y);
            if (ViewModel.MirrorY) yield return (pt.x, my);
            if (ViewModel.MirrorX && ViewModel.MirrorY) yield return (mx, my);
        }
    }

    private IEnumerable<(int x, int y)> GetPreviewPoints()
    {
        if (ViewModel == null) return [];
        var end = _hoverCell.x >= 0 ? _hoverCell : _dragStart;

        if (_isRightErasing)
            return _activeStrokePoints;

        return ViewModel.ActiveTool switch
        {
            EditorTool.Brush or EditorTool.Eraser => _activeStrokePoints,
            EditorTool.Line => WithMirror(AsciiCanvas.GetBresenhamPoints(_dragStart.x, _dragStart.y, end.x, end.y)),
            EditorTool.RectOutline => EnumerateRect(_dragStart.x, _dragStart.y, end.x, end.y, filled: false),
            EditorTool.RectFilled => EnumerateRect(_dragStart.x, _dragStart.y, end.x, end.y, filled: true),
            _ => []
        };
    }

    private static IEnumerable<(int x, int y)> EnumerateRect(int x0, int y0, int x1, int y1, bool filled)
    {
        int minX = Math.Min(x0, x1), maxX = Math.Max(x0, x1);
        int minY = Math.Min(y0, y1), maxY = Math.Max(y0, y1);
        for (int y = minY; y <= maxY; y++)
            for (int x = minX; x <= maxX; x++)
                if (filled || x == minX || x == maxX || y == minY || y == maxY)
                    yield return (x, y);
    }

    private FormattedText GetGlyphFormatted(char ch, uint argb, Brush brush, double dpi)
    {
        int fontPx = Math.Max(4, (int)Math.Round(15.0 * Math.Clamp(Zoom, 0.3, 3.0)));
        if (_glyphCache.Count > 2048)
            _glyphCache.Clear();

        if (_glyphCache.TryGetValue((ch, argb, fontPx), out var cached))
            return cached;

        var ft = new FormattedText(ch.ToString(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            _typeface, fontPx, brush, dpi);
        _glyphCache[(ch, argb, fontPx)] = ft;
        return ft;
    }

    private (int x, int y) HitTest(Point pos)
    {
        if (ViewModel == null) return (-1, -1);
        int x = (int)Math.Floor(pos.X / CellW);
        int y = (int)Math.Floor(pos.Y / CellH);
        if (x < 0 || y < 0 || x >= ViewModel.Canvas.Width || y >= ViewModel.Canvas.Height)
            return (-1, -1);
        return (x, y);
    }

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
}
