using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ASCIIStudio.Converters;
using ASCIIStudio.Core.Editor;
using ASCIIStudio.Core.Models;
using ASCIIStudio.UI.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ASCIIStudio.UI.ViewModels;

public sealed partial class LayerItemViewModel : ObservableObject
{
    public AsciiLayer Model { get; }

    [ObservableProperty] private string _name;
    [ObservableProperty] private bool _isVisible;
    [ObservableProperty] private bool _isActive;

    private readonly Action _onVisibilityChanged;

    public LayerItemViewModel(AsciiLayer model, bool isActive, Action onVisibilityChanged)
    {
        Model = model;
        _name = model.Name;
        _isVisible = model.IsVisible;
        _isActive = isActive;
        _onVisibilityChanged = onVisibilityChanged;
    }

    partial void OnIsVisibleChanged(bool value)
    {
        Model.IsVisible = value;
        _onVisibilityChanged();
    }

    partial void OnNameChanged(string value) => Model.Name = value;
}

public sealed partial class AsciiEditorViewModel : ObservableObject, IHotkeyHandler
{
    private readonly ImageToAsciiConverter _imageConverter;
    private readonly IFileDialogService _fileDialogs;
    private readonly IAsciiDialogService _dialogs;
    private readonly ExportHelperService _exportHelper;
    private readonly IThemeManager _themeManager;
    private bool _syncingColor;

    public LocalizationService Loc => LocalizationService.Instance;

    public AsciiCanvas Canvas { get; }

    [ObservableProperty] private EditorTool _activeTool = EditorTool.Brush;
    [ObservableProperty] private char _selectedGlyph = '#';
    [ObservableProperty] private string _stampText = "ASCII";
    [ObservableProperty] private int _brushSize = 1;
    [ObservableProperty] private string _selectedColorHex = "#FFFFFF";
    [ObservableProperty] private byte _colorR = 255;
    [ObservableProperty] private byte _colorG = 255;
    [ObservableProperty] private byte _colorB = 255;
    [ObservableProperty] private bool _showGrid = true;
    [ObservableProperty] private bool _mirrorX;
    [ObservableProperty] private bool _mirrorY;
    [ObservableProperty] private double _canvasZoom = 1.0;
    [ObservableProperty] private int _canvasWidth = 64;
    [ObservableProperty] private int _canvasHeight = 32;
    [ObservableProperty] private string _canvasBackgroundHex = "#000000";
    [ObservableProperty] private Color _canvasBackgroundColor = Colors.Black;
    [ObservableProperty] private BitmapSource? _underlayImage;
    [ObservableProperty] private double _underlayOpacity = 0.25;
    [ObservableProperty] private string _cursorCoords = "X:0 Y:0";
    [ObservableProperty] private string _historyText = "Undo: 0 | Redo: 0";
    [ObservableProperty] private LayerItemViewModel? _selectedLayer;
    [ObservableProperty] private int _revision;

    public ObservableCollection<LayerItemViewModel> Layers { get; } = [];

    public IReadOnlyList<string> DensityPalette { get; } = ["@", "#", "%", "*", "+", "=", "-", ":", ".", "␣"];
    public IReadOnlyList<string> BoxDoublePalette { get; } = ["╔", "╗", "╚", "╝", "═", "║", "╠", "╣", "╦", "╩", "╬"];
    public IReadOnlyList<string> BoxSinglePalette { get; } = ["┌", "┐", "└", "┘", "─", "│", "├", "┤", "┬", "┴", "┼"];
    public IReadOnlyList<string> BlockPalette { get; } = ["░", "▒", "▓", "█", "▀", "▄", "■", "□"];
    public IReadOnlyList<string> ArrowPalette { get; } = ["←", "↑", "→", "↓", "↔", "↕", "◄", "►", "▲", "▼"];
    public IReadOnlyList<string> ExtraSymbolsPalette { get; } =
    [
        "★", "☆", "✦", "✧", "♦", "♠", "♣", "♥", "●", "○", "◎", "◇", "◆", "△", "▲", "▽", "▼",
        "±", "×", "÷", "≈", "≠", "≤", "≥", "∞", "√", "∑", "∏", "π",
        "$", "€", "₽", "£", "¥", "₿", "§", "№", "©", "®", "™", "°", "•", "…",
        "♪", "♫", "☼", "⚡", "⚠", "⌘", "╱", "╲", "╳", "~", "^", "&", "!", "?"
    ];

    private static readonly string[] DefaultColorSwatches =
    [
        "#FFFFFF", "#D4D4D4", "#9E9E9E", "#5A5A5A", "#262626", "#000000",
        "#FF3B30", "#FF9500", "#FFCC00", "#34C759", "#00C7BE", "#007AFF",
        "#5856D6", "#AF52DE", "#FF2D55", "#A2845E", "#70D7FF", "#FFB3BA"
    ];

    public ObservableCollection<string> ColorSwatches { get; } = new(DefaultColorSwatches);

    public AsciiEditorViewModel(
        ImageToAsciiConverter imageConverter,
        IFileDialogService fileDialogs,
        IAsciiDialogService dialogs,
        ExportHelperService exportHelper,
        IThemeManager themeManager)
    {
        _imageConverter = imageConverter;
        _fileDialogs = fileDialogs;
        _dialogs = dialogs;
        _exportHelper = exportHelper;
        _themeManager = themeManager;

        Canvas = new AsciiCanvas(CanvasWidth, CanvasHeight);
        SyncLayers();
        UpdateHistoryStatus();
    }

    public uint SelectedColorArgb => 0xFF000000u | ((uint)ColorR << 16) | ((uint)ColorG << 8) | ColorB;

    partial void OnColorRChanged(byte value) => SyncHexFromRgb();
    partial void OnColorGChanged(byte value) => SyncHexFromRgb();
    partial void OnColorBChanged(byte value) => SyncHexFromRgb();

    partial void OnSelectedColorHexChanged(string value)
    {
        if (_syncingColor) return;
        try
        {
            var c = (Color)ColorConverter.ConvertFromString(value);
            _syncingColor = true;
            ColorR = c.R;
            ColorG = c.G;
            ColorB = c.B;
        }
        catch
        {
        }
        finally
        {
            _syncingColor = false;
        }
    }

    partial void OnCanvasBackgroundHexChanged(string value)
    {
        try
        {
            var c = (Color)ColorConverter.ConvertFromString(value);
            CanvasBackgroundColor = Color.FromRgb(c.R, c.G, c.B);
            NotifyCanvasChanged();
        }
        catch
        {
        }
    }

    partial void OnSelectedLayerChanged(LayerItemViewModel? value)
    {
        if (value == null) return;
        int idx = Layers.IndexOf(value);
        if (idx >= 0)
        {
            Canvas.ActiveLayerIndex = idx;
            foreach (var item in Layers)
                item.IsActive = item == value;
        }
    }

    [RelayCommand]
    private void SelectTool(EditorTool tool) => ActiveTool = tool;

    [RelayCommand]
    private void PickGlyph(string glyph)
    {
        if (!string.IsNullOrEmpty(glyph))
            SelectedGlyph = glyph == "␣" ? ' ' : glyph[0];
    }

    [RelayCommand]
    private void PickColor(string hex)
    {
        if (!string.IsNullOrWhiteSpace(hex))
            SelectedColorHex = hex;
    }

    [RelayCommand]
    private void AddCurrentColorToPalette()
    {
        string normalized = SelectedColorHex.ToUpperInvariant();
        if (!ColorSwatches.Contains(normalized))
            ColorSwatches.Add(normalized);
    }

    [RelayCommand]
    private void RemoveColorFromPalette(string? hex)
    {
        string target = (string.IsNullOrWhiteSpace(hex) ? SelectedColorHex : hex).ToUpperInvariant();
        for (int i = ColorSwatches.Count - 1; i >= 0; i--)
        {
            if (string.Equals(ColorSwatches[i], target, StringComparison.OrdinalIgnoreCase))
                ColorSwatches.RemoveAt(i);
        }
    }

    [RelayCommand]
    private void ResetPalette()
    {
        ColorSwatches.Clear();
        foreach (string c in DefaultColorSwatches)
            ColorSwatches.Add(c);
    }

    [RelayCommand]
    private void AddLayer()
    {
        Canvas.AddLayer();
        SyncLayers();
        NotifyCanvasChanged();
    }

    [RelayCommand]
    private void DuplicateLayer()
    {
        Canvas.DuplicateActiveLayer();
        SyncLayers();
        NotifyCanvasChanged();
    }

    [RelayCommand]
    private void MergeLayerDown()
    {
        if (Canvas.MergeActiveLayerDown())
        {
            SyncLayers();
            NotifyCanvasChanged();
        }
    }

    [RelayCommand]
    private void RemoveLayer()
    {
        if (!Canvas.RemoveActiveLayer())
        {
            _dialogs.ShowInfo("Layers", "At least one layer must remain.");
            return;
        }
        SyncLayers();
        NotifyCanvasChanged();
    }

    [RelayCommand]
    private void MoveLayerUp()
    {
        if (Canvas.MoveActiveLayer(1))
        {
            SyncLayers();
            NotifyCanvasChanged();
        }
    }

    [RelayCommand]
    private void MoveLayerDown()
    {
        if (Canvas.MoveActiveLayer(-1))
        {
            SyncLayers();
            NotifyCanvasChanged();
        }
    }

    [RelayCommand]
    private void FlipHorizontal()
    {
        Canvas.FlipActiveLayer(horizontal: true);
        NotifyCanvasChanged();
    }

    [RelayCommand]
    private void FlipVertical()
    {
        Canvas.FlipActiveLayer(horizontal: false);
        NotifyCanvasChanged();
    }

    [RelayCommand]
    private void ShiftLayer(string dir)
    {
        var (dx, dy) = dir switch
        {
            "L" => (-1, 0),
            "R" => (1, 0),
            "U" => (0, -1),
            "D" => (0, 1),
            _ => (0, 0)
        };
        Canvas.ShiftActiveLayer(dx, dy);
        NotifyCanvasChanged();
    }

    [RelayCommand]
    private void ResizeCanvas()
    {
        Canvas.Resize(CanvasWidth, CanvasHeight);
        CanvasWidth = Canvas.Width;
        CanvasHeight = Canvas.Height;
        SyncLayers();
        NotifyCanvasChanged();
    }

    [RelayCommand]
    private void ClearLayer()
    {
        Canvas.ClearActiveLayer();
        NotifyCanvasChanged();
    }

    [RelayCommand]
    private void LoadUnderlay()
    {
        string? path = _fileDialogs.OpenFile(
            "Load Trace Underlay Image",
            "Images (*.png;*.jpg;*.jpeg;*.bmp;*.gif)|*.png;*.jpg;*.jpeg;*.bmp;*.gif");
        if (string.IsNullOrEmpty(path)) return;

        try
        {
            UnderlayImage = _imageConverter.LoadBitmap(path);
        }
        catch (Exception ex)
        {
            _dialogs.ShowError("Underlay Load Error", ex.Message);
        }
    }

    [RelayCommand]
    private void ClearUnderlay() => UnderlayImage = null;

    [RelayCommand]
    private void ImportTextFile()
    {
        string? path = _fileDialogs.OpenFile("Open ASCII Text", "Text Files (*.txt)|*.txt|All files (*.*)|*.*");
        if (string.IsNullOrEmpty(path)) return;

        try
        {
            string text = File.ReadAllText(path);
            Canvas.LoadFromText(text, SelectedColorArgb);
            NotifyCanvasChanged();
        }
        catch (Exception ex)
        {
            _dialogs.ShowError("Import Error", ex.Message);
        }
    }

    [RelayCommand]
    private void Undo()
    {
        if (Canvas.Undo())
            NotifyCanvasChanged();
    }

    [RelayCommand]
    private void Redo()
    {
        if (Canvas.Redo())
            NotifyCanvasChanged();
    }

    [RelayCommand]
    private void CopyArt() => _exportHelper.CopyToClipboard(BuildFlattened().ToPlainText());

    [RelayCommand]
    private void SetBackgroundFromSelected() => CanvasBackgroundHex = SelectedColorHex;

    [RelayCommand]
    private void SetBackgroundHex(string hex)
    {
        if (!string.IsNullOrWhiteSpace(hex))
            CanvasBackgroundHex = hex;
    }

    [RelayCommand]
    private void ExportTxt() => _exportHelper.ExportSpecificFormat(BuildFlattened(), "ascii-art", ".txt");

    [RelayCommand]
    private void ExportHtml() => _exportHelper.ExportSpecificFormat(BuildFlattened(), "ascii-art", ".html", CanvasBackgroundColor);

    [RelayCommand]
    private void ExportPng() => _exportHelper.ExportSpecificFormat(BuildFlattened(), "ascii-art", ".png", CanvasBackgroundColor);

    public void OnUndo() => Undo();
    public void OnRedo() => Redo();
    public void OnOpen() => ImportTextFile();
    public void OnSave() => _exportHelper.ExportDocument(BuildFlattened(), "ascii-art", CanvasBackgroundColor);
    public void OnCopy() => CopyArt();

    public void OnPaste()
    {
        try
        {
            if (!Clipboard.ContainsText()) return;
            Canvas.LoadFromText(Clipboard.GetText(), SelectedColorArgb);
            NotifyCanvasChanged();
        }
        catch (Exception ex)
        {
            _dialogs.ShowError("Paste Error", ex.Message);
        }
    }

    public AsciiDocument BuildFlattened()
    {
        uint defaultFg = _themeManager.EffectiveTheme == AppTheme.Dark ? 0xFFFFFFFFu : 0xFF000000u;
        return Canvas.Flatten(defaultFg, preserveColor: true);
    }

    public void NotifyCanvasChanged()
    {
        Revision++;
        UpdateHistoryStatus();
    }

    private void SyncHexFromRgb()
    {
        if (_syncingColor) return;
        _syncingColor = true;
        SelectedColorHex = $"#{ColorR:X2}{ColorG:X2}{ColorB:X2}";
        _syncingColor = false;
    }

    private void UpdateHistoryStatus()
    {
        HistoryText = $"Undo: {Canvas.UndoCount}/{AsciiCanvas.MaxHistorySteps} | Redo: {Canvas.RedoCount}";
    }

    private void SyncLayers()
    {
        Layers.Clear();
        for (int i = 0; i < Canvas.Layers.Count; i++)
        {
            var layer = Canvas.Layers[i];
            Layers.Add(new LayerItemViewModel(layer, i == Canvas.ActiveLayerIndex, NotifyCanvasChanged));
        }

        if (Canvas.ActiveLayerIndex >= 0 && Canvas.ActiveLayerIndex < Layers.Count)
            SelectedLayer = Layers[Canvas.ActiveLayerIndex];
    }
}
