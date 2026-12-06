using System.Text;
using QRCoder;

namespace ASCIIStudio.Converters;

public enum QrRenderMode
{
    HalfBlocks = 0, // Packs 2 vertical modules per row using █ ▀ ▄ and space
    FullBlocks = 1  // Uses ██ for dark module and two spaces for light module
}

public enum QrBorderStyle
{
    DoubleBox = 0,
    SingleBox = 1,
    None = 2
}

public enum QrEccLevel
{
    L = 0,
    M = 1,
    Q = 2,
    H = 3
}

public sealed record QrAsciiOptions(
    QrRenderMode RenderMode = QrRenderMode.HalfBlocks,
    QrEccLevel EccLevel = QrEccLevel.M,
    QrBorderStyle BorderStyle = QrBorderStyle.DoubleBox,
    int QuietZone = 2,
    int Scale = 1,
    bool Invert = false);

/// <summary>
/// Generates terminal-ready ASCII/Unicode QR codes using QRCoder.
/// </summary>
public sealed class QrAsciiGenerator
{
    public string Generate(string payload, QrAsciiOptions? options = null)
    {
        if (string.IsNullOrWhiteSpace(payload))
            return string.Empty;

        options ??= new QrAsciiOptions();
        var ecc = options.EccLevel switch
        {
            QrEccLevel.L => QRCodeGenerator.ECCLevel.L,
            QrEccLevel.Q => QRCodeGenerator.ECCLevel.Q,
            QrEccLevel.H => QRCodeGenerator.ECCLevel.H,
            _ => QRCodeGenerator.ECCLevel.M
        };

        using var generator = new QRCodeGenerator();
        using QRCodeData data = generator.CreateQrCode(payload, ecc);

        int rawCount = data.ModuleMatrix.Count;
        int quiet = Math.Clamp(options.QuietZone, 0, 6);
        int scale = Math.Clamp(options.Scale, 1, 3);
        int gridSize = (rawCount + (quiet * 2)) * scale;

        bool[,] modules = new bool[gridSize, gridSize];
        for (int y = 0; y < rawCount; y++)
        {
            var row = data.ModuleMatrix[y];
            for (int x = 0; x < rawCount; x++)
            {
                bool dark = row[x];
                if (!dark) continue;

                for (int sy = 0; sy < scale; sy++)
                {
                    for (int sx = 0; sx < scale; sx++)
                    {
                        int gy = ((y + quiet) * scale) + sy;
                        int gx = ((x + quiet) * scale) + sx;
                        modules[gy, gx] = true;
                    }
                }
            }
        }

        if (options.Invert)
        {
            for (int y = 0; y < gridSize; y++)
                for (int x = 0; x < gridSize; x++)
                    modules[y, x] = !modules[y, x];
        }

        var lines = options.RenderMode == QrRenderMode.HalfBlocks
            ? RenderHalfBlockLines(modules, gridSize)
            : RenderFullBlockLines(modules, gridSize);

        return WrapBorder(lines, options.BorderStyle);
    }

    private static List<string> RenderHalfBlockLines(bool[,] modules, int size)
    {
        var lines = new List<string>((size + 1) / 2);
        for (int y = 0; y < size; y += 2)
        {
            var sb = new StringBuilder(size);
            for (int x = 0; x < size; x++)
            {
                bool top = modules[y, x];
                bool bottom = (y + 1 < size) && modules[y + 1, x];

                sb.Append((top, bottom) switch
                {
                    (true, true) => '█',
                    (true, false) => '▀',
                    (false, true) => '▄',
                    _ => ' '
                });
            }
            lines.Add(sb.ToString());
        }
        return lines;
    }

    private static List<string> RenderFullBlockLines(bool[,] modules, int size)
    {
        var lines = new List<string>(size);
        for (int y = 0; y < size; y++)
        {
            var sb = new StringBuilder(size * 2);
            for (int x = 0; x < size; x++)
            {
                sb.Append(modules[y, x] ? "██" : "  ");
            }
            lines.Add(sb.ToString());
        }
        return lines;
    }

    private static string WrapBorder(List<string> lines, QrBorderStyle border)
    {
        if (lines.Count == 0 || border == QrBorderStyle.None)
            return string.Join(Environment.NewLine, lines);

        int innerWidth = lines[0].Length;
        (char tl, char tr, char bl, char br, char h, char v) = border == QrBorderStyle.DoubleBox
            ? ('╔', '╗', '╚', '╝', '═', '║')
            : ('┌', '┐', '└', '┘', '─', '│');

        var sb = new StringBuilder();
        sb.Append(tl).Append(new string(h, innerWidth)).Append(tr).AppendLine();
        foreach (var line in lines)
            sb.Append(v).Append(line).Append(v).AppendLine();
        sb.Append(bl).Append(new string(h, innerWidth)).Append(br);
        return sb.ToString();
    }
}
