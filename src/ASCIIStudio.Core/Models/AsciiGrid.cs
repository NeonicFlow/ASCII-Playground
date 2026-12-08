using System.Text;

namespace ASCIIStudio.Core.Models;

/// <summary>
/// Represents a single character cell in an ASCII grid with optional 32-bit ARGB colors.
/// </summary>
public readonly record struct AsciiCell(
    char Character,
    uint ForegroundArgb = 0xFFD8DEE9,
    uint? BackgroundArgb = null)
{
    public static AsciiCell Empty(uint foregroundArgb = 0xFFD8DEE9) => new(' ', foregroundArgb, null);

    public byte Alpha => (byte)((ForegroundArgb >> 24) & 0xFF);
    public byte Red => (byte)((ForegroundArgb >> 16) & 0xFF);
    public byte Green => (byte)((ForegroundArgb >> 8) & 0xFF);
    public byte Blue => (byte)(ForegroundArgb & 0xFF);
}

/// <summary>
/// Represents a 2D ASCII document supporting both monochrome and per-cell colored output.
/// </summary>
public sealed class AsciiDocument
{
    public int Width { get; }
    public int Height { get; }
    public bool IsColored { get; set; }
    public bool HasCellBackdrop { get; set; }
    public AsciiCell[,] Cells { get; }

    public AsciiDocument(int width, int height, bool isColored = false, uint defaultForeground = 0xFFD8DEE9)
    {
        if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
        if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height));

        Width = width;
        Height = height;
        IsColored = isColored;
        Cells = new AsciiCell[height, width];

        var empty = AsciiCell.Empty(defaultForeground);
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                Cells[y, x] = empty;
    }

    public string ToPlainText()
    {
        var sb = new StringBuilder(Height * (Width + 2));
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                char ch = Cells[y, x].Character;
                sb.Append(ch == '\0' ? ' ' : ch);
            }

            if (y < Height - 1)
                sb.AppendLine();
        }
        return sb.ToString();
    }

    public static AsciiDocument FromPlainText(string text, uint foregroundArgb = 0xFFD8DEE9)
    {
        var normalized = (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
        var lines = normalized.Split('\n');
        int height = Math.Max(1, lines.Length);
        int width = Math.Max(1, lines.Max(l => l.Length));

        var doc = new AsciiDocument(width, height, isColored: false, defaultForeground: foregroundArgb);
        for (int y = 0; y < lines.Length; y++)
        {
            var line = lines[y];
            for (int x = 0; x < line.Length; x++)
            {
                doc.Cells[y, x] = new AsciiCell(line[x], foregroundArgb);
            }
        }
        return doc;
    }
}
