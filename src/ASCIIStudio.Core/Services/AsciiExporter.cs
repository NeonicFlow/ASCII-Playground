using System.Net;
using System.Text;
using ASCIIStudio.Core.Models;

namespace ASCIIStudio.Core.Services;

/// <summary>
/// Exports ASCII documents into plain text (.txt), 24-bit ANSI (.ansi), and HTML (.html).
/// </summary>
public sealed class AsciiExporter
{
    public string ToTxt(AsciiDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return document.ToPlainText();
    }

    public string ToAnsi(AsciiDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        if (!document.IsColored)
            return document.ToPlainText();

        var sb = new StringBuilder(document.Height * document.Width * 12);
        for (int y = 0; y < document.Height; y++)
        {
            uint? lastColor = null;
            for (int x = 0; x < document.Width; x++)
            {
                var cell = document.Cells[y, x];
                char ch = cell.Character == '\0' ? ' ' : cell.Character;
                uint color = cell.ForegroundArgb & 0x00FFFFFF;

                if (lastColor != color)
                {
                    sb.Append($"\x1b[38;2;{cell.Red};{cell.Green};{cell.Blue}m");
                    lastColor = color;
                }

                sb.Append(ch);
            }

            sb.Append("\x1b[0m");
            if (y < document.Height - 1)
                sb.AppendLine();
        }

        return sb.ToString();
    }

    public string ToHtml(AsciiDocument document, string backgroundHex = "#0D1117", string defaultForegroundHex = "#D8DEE9")
    {
        ArgumentNullException.ThrowIfNull(document);

        var sb = new StringBuilder(document.Height * document.Width * 16);
        sb.AppendLine("<!DOCTYPE html>");
        sb.AppendLine("<html lang=\"en\">");
        sb.AppendLine("<head>");
        sb.AppendLine("  <meta charset=\"utf-8\" />");
        sb.AppendLine("  <title>ASCII Playground Export</title>");
        sb.AppendLine("  <style>");
        sb.AppendLine($"    body {{ background: {backgroundHex}; color: {defaultForegroundHex}; margin: 16px; }}");
        sb.AppendLine("    pre { font-family: 'Consolas', 'Cascadia Mono', monospace; font-size: 12px; line-height: 1.05; letter-spacing: 0px; }");
        sb.AppendLine("  </style>");
        sb.AppendLine("</head>");
        sb.AppendLine("<body>");
        sb.Append("<pre>");

        for (int y = 0; y < document.Height; y++)
        {
            if (!document.IsColored)
            {
                var row = new char[document.Width];
                for (int x = 0; x < document.Width; x++)
                {
                    char ch = document.Cells[y, x].Character;
                    row[x] = ch == '\0' ? ' ' : ch;
                }
                sb.Append(WebUtility.HtmlEncode(new string(row)));
            }
            else
            {
                int x = 0;
                while (x < document.Width)
                {
                    var first = document.Cells[y, x];
                    uint rgb = first.ForegroundArgb & 0x00FFFFFF;
                    var run = new StringBuilder();

                    while (x < document.Width && (document.Cells[y, x].ForegroundArgb & 0x00FFFFFF) == rgb)
                    {
                        char ch = document.Cells[y, x].Character;
                        run.Append(ch == '\0' ? ' ' : ch);
                        x++;
                    }

                    string hex = $"#{first.Red:X2}{first.Green:X2}{first.Blue:X2}";
                    sb.Append($"<span style=\"color:{hex}\">{WebUtility.HtmlEncode(run.ToString())}</span>");
                }
            }

            if (y < document.Height - 1)
                sb.Append('\n');
        }

        sb.AppendLine("</pre>");
        sb.AppendLine("</body>");
        sb.AppendLine("</html>");
        return sb.ToString();
    }
}
