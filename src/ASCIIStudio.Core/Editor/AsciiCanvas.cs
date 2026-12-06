using ASCIIStudio.Core.Models;

namespace ASCIIStudio.Core.Editor;

public enum EditorTool
{
    Brush = 0,
    Eraser = 1,
    Fill = 2,
    Line = 3,
    RectOutline = 4,
    RectFilled = 5,
    Eyedropper = 6,
    Text = 7
}

public sealed class AsciiLayer
{
    public Guid Id { get; } = Guid.NewGuid();
    public string Name { get; set; }
    public bool IsVisible { get; set; } = true;
    public char[,] Characters { get; }
    public uint[,] ForegroundColors { get; }

    public int Width { get; }
    public int Height { get; }

    public AsciiLayer(string name, int width, int height, uint defaultColor = 0xFFD8DEE9)
    {
        Name = name;
        Width = width;
        Height = height;
        Characters = new char[height, width];
        ForegroundColors = new uint[height, width];

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                Characters[y, x] = '\0'; // transparent empty cell on layer
                ForegroundColors[y, x] = defaultColor;
            }
        }
    }
}

public readonly record struct CellChange(
    int X,
    int Y,
    char OldChar,
    uint OldColor,
    char NewChar,
    uint NewColor);

internal sealed class LayerEditCommand
{
    public AsciiLayer Layer { get; }
    public IReadOnlyList<CellChange> Changes { get; }

    public LayerEditCommand(AsciiLayer layer, IReadOnlyList<CellChange> changes)
    {
        Layer = layer;
        Changes = changes;
    }

    public void Execute()
    {
        foreach (var c in Changes)
        {
            Layer.Characters[c.Y, c.X] = c.NewChar;
            Layer.ForegroundColors[c.Y, c.X] = c.NewColor;
        }
    }

    public void Undo()
    {
        for (int i = Changes.Count - 1; i >= 0; i--)
        {
            var c = Changes[i];
            Layer.Characters[c.Y, c.X] = c.OldChar;
            Layer.ForegroundColors[c.Y, c.X] = c.OldColor;
        }
    }
}

/// <summary>
/// Multi-layer ASCII canvas supporting drawing tools, Bresenham lines, flood fill, and 200-step Undo/Redo.
/// </summary>
public sealed class AsciiCanvas
{
    public const int MaxHistorySteps = 200;

    private readonly List<AsciiLayer> _layers = [];
    private readonly List<LayerEditCommand> _undoStack = [];
    private readonly Stack<LayerEditCommand> _redoStack = new();

    public int Width { get; private set; }
    public int Height { get; private set; }
    public int ActiveLayerIndex { get; set; }
    public IReadOnlyList<AsciiLayer> Layers => _layers;

    public bool CanUndo => _undoStack.Count > 0;
    public bool CanRedo => _redoStack.Count > 0;
    public int UndoCount => _undoStack.Count;
    public int RedoCount => _redoStack.Count;

    public AsciiCanvas(int width = 64, int height = 32)
    {
        Width = Math.Max(4, width);
        Height = Math.Max(4, height);
        _layers.Add(new AsciiLayer("Layer 1", Width, Height));
        ActiveLayerIndex = 0;
    }

    public AsciiLayer ActiveLayer => _layers[Math.Clamp(ActiveLayerIndex, 0, _layers.Count - 1)];

    public void Resize(int newWidth, int newHeight)
    {
        newWidth = Math.Clamp(newWidth, 4, 240);
        newHeight = Math.Clamp(newHeight, 4, 120);

        for (int i = 0; i < _layers.Count; i++)
        {
            var old = _layers[i];
            var resized = new AsciiLayer(old.Name, newWidth, newHeight)
            {
                IsVisible = old.IsVisible
            };
            int copyW = Math.Min(old.Width, newWidth);
            int copyH = Math.Min(old.Height, newHeight);
            for (int y = 0; y < copyH; y++)
            {
                for (int x = 0; x < copyW; x++)
                {
                    resized.Characters[y, x] = old.Characters[y, x];
                    resized.ForegroundColors[y, x] = old.ForegroundColors[y, x];
                }
            }
            _layers[i] = resized;
        }

        Width = newWidth;
        Height = newHeight;
        _undoStack.Clear();
        _redoStack.Clear();
    }

    public AsciiLayer AddLayer(string? name = null)
    {
        var layer = new AsciiLayer(name ?? $"Layer {_layers.Count + 1}", Width, Height);
        _layers.Add(layer);
        ActiveLayerIndex = _layers.Count - 1;
        return layer;
    }

    public bool RemoveActiveLayer()
    {
        if (_layers.Count <= 1)
            return false;

        _layers.RemoveAt(ActiveLayerIndex);
        ActiveLayerIndex = Math.Clamp(ActiveLayerIndex, 0, _layers.Count - 1);
        _undoStack.Clear();
        _redoStack.Clear();
        return true;
    }

    public bool MoveActiveLayer(int delta)
    {
        int target = ActiveLayerIndex + delta;
        if (target < 0 || target >= _layers.Count || target == ActiveLayerIndex)
            return false;

        (_layers[ActiveLayerIndex], _layers[target]) = (_layers[target], _layers[ActiveLayerIndex]);
        ActiveLayerIndex = target;
        return true;
    }

    public char PickCharacter(int x, int y) => PickCell(x, y).Character;

    public (char Character, uint Color) PickCell(int x, int y)
    {
        if (!InBounds(x, y)) return (' ', 0xFFFFFFFF);
        for (int i = _layers.Count - 1; i >= 0; i--)
        {
            if (!_layers[i].IsVisible) continue;
            char ch = _layers[i].Characters[y, x];
            if (ch != '\0')
                return (ch, _layers[i].ForegroundColors[y, x]);
        }
        return (' ', 0xFFFFFFFF);
    }

    public void DrawPoint(int x, int y, char glyph, uint color, bool isEraser = false)
    {
        if (!InBounds(x, y)) return;
        char targetChar = isEraser ? '\0' : glyph;
        CommitPoints([(x, y)], targetChar, color);
    }

    public void DrawLine(int x0, int y0, int x1, int y1, char glyph, uint color)
    {
        var pts = GetBresenhamPoints(x0, y0, x1, y1);
        CommitPoints(pts, glyph, color);
    }

    public void DrawRectangle(int x0, int y0, int x1, int y1, char glyph, uint color, bool filled)
    {
        int minX = Math.Clamp(Math.Min(x0, x1), 0, Width - 1);
        int maxX = Math.Clamp(Math.Max(x0, x1), 0, Width - 1);
        int minY = Math.Clamp(Math.Min(y0, y1), 0, Height - 1);
        int maxY = Math.Clamp(Math.Max(y0, y1), 0, Height - 1);

        var pts = new List<(int x, int y)>();
        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                if (filled || x == minX || x == maxX || y == minY || y == maxY)
                    pts.Add((x, y));
            }
        }
        CommitPoints(pts, glyph, color);
    }

    public void FloodFill(int startX, int startY, char replacementGlyph, uint color)
    {
        if (!InBounds(startX, startY)) return;

        var layer = ActiveLayer;
        static char Norm(char c) => (c == '\0' || c == ' ') ? '\0' : c;

        char targetLayerChar = Norm(layer.Characters[startY, startX]);
        uint targetLayerColor = layer.ForegroundColors[startY, startX];
        char newChar = Norm(replacementGlyph);

        char startComposite = Norm(PickCharacter(startX, startY));
        bool matchComposite = targetLayerChar == '\0';

        if (!matchComposite && targetLayerChar == newChar && targetLayerColor == color)
            return;
        if (matchComposite && startComposite == '\0' && newChar == '\0')
            return;

        var pts = new List<(int x, int y)>();
        var visited = new bool[Height, Width];
        var queue = new Queue<(int x, int y)>();
        queue.Enqueue((startX, startY));
        visited[startY, startX] = true;

        while (queue.Count > 0)
        {
            var (x, y) = queue.Dequeue();
            pts.Add((x, y));

            TryEnqueue(x + 1, y);
            TryEnqueue(x - 1, y);
            TryEnqueue(x, y + 1);
            TryEnqueue(x, y - 1);
        }

        CommitPoints(pts, newChar, color);

        void TryEnqueue(int nx, int ny)
        {
            if (!InBounds(nx, ny) || visited[ny, nx]) return;

            if (matchComposite)
            {
                if (Norm(layer.Characters[ny, nx]) != '\0' || Norm(PickCharacter(nx, ny)) != startComposite)
                    return;
            }
            else
            {
                if (Norm(layer.Characters[ny, nx]) != targetLayerChar)
                    return;
                if (targetLayerChar != '\0' && layer.ForegroundColors[ny, nx] != targetLayerColor)
                    return;
            }

            visited[ny, nx] = true;
            queue.Enqueue((nx, ny));
        }
    }

    public void DrawStrokeBatch(IEnumerable<(int x, int y)> points, char glyph, uint color, bool isEraser = false)
    {
        char targetChar = isEraser ? '\0' : glyph;
        CommitPoints(points, targetChar, color);
    }

    public void ClearActiveLayer()
    {
        var pts = new List<(int x, int y)>(Width * Height);
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
                pts.Add((x, y));

        CommitPoints(pts, '\0', 0xFFD8DEE9);
    }

    public void StampText(int startX, int startY, string text, uint color)
    {
        if (string.IsNullOrEmpty(text)) return;

        var layer = ActiveLayer;
        var changes = new List<CellChange>();
        int x = startX;
        int y = startY;

        foreach (char raw in text)
        {
            if (raw == '\r') continue;
            if (raw == '\n')
            {
                x = startX;
                y++;
                continue;
            }

            if (InBounds(x, y))
            {
                char newChar = raw == ' ' ? '\0' : raw;
                char oldChar = layer.Characters[y, x];
                uint oldColor = layer.ForegroundColors[y, x];
                if (oldChar != newChar || oldColor != color)
                    changes.Add(new CellChange(x, y, oldChar, oldColor, newChar, color));
            }
            x++;
        }

        CommitChanges(changes);
    }

    public void FlipActiveLayer(bool horizontal)
    {
        var layer = ActiveLayer;
        var changes = new List<CellChange>(Width * Height);

        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                int sx = horizontal ? (Width - 1 - x) : x;
                int sy = horizontal ? y : (Height - 1 - y);
                char srcChar = layer.Characters[sy, sx];
                uint srcColor = layer.ForegroundColors[sy, sx];

                if (layer.Characters[y, x] != srcChar || layer.ForegroundColors[y, x] != srcColor)
                    changes.Add(new CellChange(x, y, layer.Characters[y, x], layer.ForegroundColors[y, x], srcChar, srcColor));
            }
        }

        CommitChanges(changes);
    }

    public void ShiftActiveLayer(int dx, int dy)
    {
        var layer = ActiveLayer;
        var changes = new List<CellChange>(Width * Height);

        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                int sx = x - dx;
                int sy = y - dy;
                char srcChar = InBounds(sx, sy) ? layer.Characters[sy, sx] : '\0';
                uint srcColor = InBounds(sx, sy) ? layer.ForegroundColors[sy, sx] : layer.ForegroundColors[y, x];

                if (layer.Characters[y, x] != srcChar || layer.ForegroundColors[y, x] != srcColor)
                    changes.Add(new CellChange(x, y, layer.Characters[y, x], layer.ForegroundColors[y, x], srcChar, srcColor));
            }
        }

        CommitChanges(changes);
    }

    public AsciiLayer DuplicateActiveLayer()
    {
        var src = ActiveLayer;
        var copy = new AsciiLayer($"{src.Name} Copy", Width, Height)
        {
            IsVisible = src.IsVisible
        };

        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                copy.Characters[y, x] = src.Characters[y, x];
                copy.ForegroundColors[y, x] = src.ForegroundColors[y, x];
            }
        }

        _layers.Insert(ActiveLayerIndex + 1, copy);
        ActiveLayerIndex++;
        return copy;
    }

    public bool MergeActiveLayerDown()
    {
        if (ActiveLayerIndex <= 0 || ActiveLayerIndex >= _layers.Count)
            return false;

        var upper = _layers[ActiveLayerIndex];
        var lower = _layers[ActiveLayerIndex - 1];

        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                char ch = upper.Characters[y, x];
                if (ch != '\0')
                {
                    lower.Characters[y, x] = ch;
                    lower.ForegroundColors[y, x] = upper.ForegroundColors[y, x];
                }
            }
        }

        _layers.RemoveAt(ActiveLayerIndex);
        ActiveLayerIndex--;
        _undoStack.Clear();
        _redoStack.Clear();
        return true;
    }

    private void CommitChanges(List<CellChange> changes)
    {
        if (changes.Count == 0) return;
        var cmd = new LayerEditCommand(ActiveLayer, changes);
        cmd.Execute();
        PushUndo(cmd);
        _redoStack.Clear();
    }

    public bool Undo()
    {
        if (_undoStack.Count == 0)
            return false;

        var cmd = _undoStack[^1];
        _undoStack.RemoveAt(_undoStack.Count - 1);
        cmd.Undo();
        _redoStack.Push(cmd);
        return true;
    }

    public bool Redo()
    {
        if (_redoStack.Count == 0)
            return false;

        var cmd = _redoStack.Pop();
        cmd.Execute();
        PushUndo(cmd);
        return true;
    }

    public AsciiDocument Flatten(uint defaultForeground = 0xFFD8DEE9, bool preserveColor = true)
    {
        var doc = new AsciiDocument(Width, Height, isColored: preserveColor, defaultForeground: defaultForeground);
        foreach (var layer in _layers)
        {
            if (!layer.IsVisible)
                continue;

            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    char ch = layer.Characters[y, x];
                    if (ch != '\0')
                        doc.Cells[y, x] = new AsciiCell(ch, layer.ForegroundColors[y, x]);
                }
            }
        }
        return doc;
    }

    public void LoadFromText(string text, uint defaultColor = 0xFFD8DEE9)
    {
        var normalized = (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
        var lines = normalized.Split('\n');
        var pts = new List<CellChange>();
        var layer = ActiveLayer;

        for (int y = 0; y < Height; y++)
        {
            string line = y < lines.Length ? lines[y] : string.Empty;
            for (int x = 0; x < Width; x++)
            {
                char newChar = x < line.Length && line[x] != ' ' ? line[x] : '\0';
                char oldChar = layer.Characters[y, x];
                uint oldColor = layer.ForegroundColors[y, x];
                if (oldChar != newChar || oldColor != defaultColor)
                    pts.Add(new CellChange(x, y, oldChar, oldColor, newChar, defaultColor));
            }
        }

        if (pts.Count == 0) return;
        var cmd = new LayerEditCommand(layer, pts);
        cmd.Execute();
        PushUndo(cmd);
        _redoStack.Clear();
    }

    public static List<(int x, int y)> GetBresenhamPoints(int x0, int y0, int x1, int y1)
    {
        var points = new List<(int x, int y)>();
        int dx = Math.Abs(x1 - x0);
        int dy = -Math.Abs(y1 - y0);
        int sx = x0 < x1 ? 1 : -1;
        int sy = y0 < y1 ? 1 : -1;
        int err = dx + dy;

        while (true)
        {
            points.Add((x0, y0));
            if (x0 == x1 && y0 == y1) break;
            int e2 = 2 * err;
            if (e2 >= dy)
            {
                err += dy;
                x0 += sx;
            }
            if (e2 <= dx)
            {
                err += dx;
                y0 += sy;
            }
        }
        return points;
    }

    private void CommitPoints(IEnumerable<(int x, int y)> points, char newChar, uint newColor)
    {
        var layer = ActiveLayer;
        var changes = new List<CellChange>();
        var seen = new HashSet<(int x, int y)>();

        foreach (var (x, y) in points)
        {
            if (!InBounds(x, y) || !seen.Add((x, y)))
                continue;

            char oldChar = layer.Characters[y, x];
            uint oldColor = layer.ForegroundColors[y, x];
            if (oldChar == newChar && oldColor == newColor)
                continue;

            changes.Add(new CellChange(x, y, oldChar, oldColor, newChar, newColor));
        }

        if (changes.Count == 0)
            return;

        var cmd = new LayerEditCommand(layer, changes);
        cmd.Execute();
        PushUndo(cmd);
        _redoStack.Clear();
    }

    private void PushUndo(LayerEditCommand cmd)
    {
        if (_undoStack.Count >= MaxHistorySteps)
            _undoStack.RemoveAt(0);
        _undoStack.Add(cmd);
    }

    private bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;
}
