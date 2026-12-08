using System.IO;
using System.Windows;
using System.Windows.Media;
using ASCIIStudio.Converters;
using ASCIIStudio.Core.Models;
using ASCIIStudio.Core.Services;

namespace ASCIIStudio.UI.Services;

/// <summary>
/// Centralizes saving AsciiDocuments to .txt, .ansi, .html, and .png with ASCII error handling.
/// </summary>
public sealed class ExportHelperService
{
    private readonly AsciiExporter _exporter;
    private readonly AsciiPngRenderer _pngRenderer;
    private readonly IFileDialogService _fileDialogs;
    private readonly IAsciiDialogService _dialogs;
    private readonly IThemeManager _themeManager;

    public ExportHelperService(
        AsciiExporter exporter,
        AsciiPngRenderer pngRenderer,
        IFileDialogService fileDialogs,
        IAsciiDialogService dialogs,
        IThemeManager themeManager)
    {
        _exporter = exporter;
        _pngRenderer = pngRenderer;
        _fileDialogs = fileDialogs;
        _dialogs = dialogs;
        _themeManager = themeManager;
    }

    public void ExportDocument(AsciiDocument? doc, string defaultBaseName, Color? overrideBackground = null)
    {
        if (doc == null)
        {
            _dialogs.ShowInfo("Export", "Nothing to export yet.");
            return;
        }

        string? path = _fileDialogs.SaveFile(
            "Export ASCII Output",
            "Plain Text (*.txt)|*.txt|HTML Document (*.html)|*.html|PNG Image (*.png)|*.png",
            $"{defaultBaseName}.txt");

        if (string.IsNullOrEmpty(path))
            return;

        ExportToPath(doc, path, overrideBackground);
    }

    public void ExportSpecificFormat(AsciiDocument? doc, string defaultBaseName, string extension, Color? overrideBackground = null)
    {
        if (doc == null)
        {
            _dialogs.ShowInfo("Export", "Nothing to export yet.");
            return;
        }

        string filter = extension.ToLowerInvariant() switch
        {
            ".html" => "HTML Document (*.html)|*.html",
            ".png" => "PNG Image (*.png)|*.png",
            _ => "Plain Text (*.txt)|*.txt"
        };

        string? path = _fileDialogs.SaveFile($"Export {extension.ToUpperInvariant()}", filter, $"{defaultBaseName}{extension}");
        if (!string.IsNullOrEmpty(path))
            ExportToPath(doc, path, overrideBackground);
    }

    public void ExportPlainText(string text, string defaultBaseName)
    {
        if (string.IsNullOrEmpty(text))
        {
            _dialogs.ShowInfo("Export", "Nothing to export yet.");
            return;
        }

        string? path = _fileDialogs.SaveFile("Save Text", "Plain Text (*.txt)|*.txt", $"{defaultBaseName}.txt");
        if (string.IsNullOrEmpty(path))
            return;

        try
        {
            File.WriteAllText(path, text);
            _dialogs.ShowInfo("Export Complete", $"Saved to:\n{path}");
        }
        catch (Exception ex)
        {
            _dialogs.ShowError("Export Failed", ex.Message);
        }
    }

    public void CopyToClipboard(string? text)
    {
        if (string.IsNullOrEmpty(text)) return;
        try
        {
            Clipboard.SetText(text);
        }
        catch (Exception ex)
        {
            _dialogs.ShowError("Clipboard Error", ex.Message);
        }
    }

    private void ExportToPath(AsciiDocument doc, string path, Color? overrideBackground = null)
    {
        try
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            bool isDark = _themeManager.EffectiveTheme == AppTheme.Dark;
            Color pngBg = overrideBackground ?? (isDark ? Color.FromRgb(0x00, 0x00, 0x00) : Color.FromRgb(0xFF, 0xFF, 0xFF));
            string bgHex = $"#{pngBg.R:X2}{pngBg.G:X2}{pngBg.B:X2}";
            string fgHex = isDark ? "#FFFFFF" : "#000000";

            switch (ext)
            {
                case ".ansi":
                    File.WriteAllText(path, _exporter.ToAnsi(doc));
                    break;
                case ".html":
                    File.WriteAllText(path, _exporter.ToHtml(doc, bgHex, fgHex));
                    break;
                case ".png":
                    _pngRenderer.SaveToPng(doc, path, pngBg);
                    break;
                default:
                    File.WriteAllText(path, _exporter.ToTxt(doc));
                    break;
            }

            _dialogs.ShowInfo("Export Complete", $"Saved to:\n{path}");
        }
        catch (Exception ex)
        {
            _dialogs.ShowError("Export Failed", ex.Message);
        }
    }
}
