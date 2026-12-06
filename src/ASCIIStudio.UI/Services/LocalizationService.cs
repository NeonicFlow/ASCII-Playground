using System.ComponentModel;
using System.Windows.Media;
using ASCIIStudio.Core.Models;

namespace ASCIIStudio.UI.Services;

/// <summary>
/// Live RU/EN localization service supporting dynamic XAML binding via indexer [key].
/// </summary>
public sealed class LocalizationService : INotifyPropertyChanged
{
    public static LocalizationService Instance { get; } = new();

    public event PropertyChangedEventHandler? PropertyChanged;

    public AppLanguage CurrentLanguage { get; private set; } = AppLanguage.Ru;

    private static readonly Dictionary<string, (string Ru, string En)> Strings = new()
    {
        ["AppTitle"] = ("ASCII PLAYGROUND", "ASCII PLAYGROUND"),
        ["ThemeAuto"] = ("ТЕМА: АВТО", "THEME: AUTO"),
        ["ThemeDark"] = ("ТЕМА: ТЁМНАЯ", "THEME: DARK"),
        ["ThemeLight"] = ("ТЕМА: СВЕТЛАЯ", "THEME: LIGHT"),
        ["LangBtnRu"] = ("RU", "RU"),
        ["LangBtnEn"] = ("EN", "EN"),

        // Top Navigation
        ["NavM1"] = ("Картинка -> ASCII", "Image -> ASCII"),
        ["NavM2"] = ("Обои ПК", "Wallpaper"),
        ["NavM3"] = ("ASCII-редактор", "ASCII Editor"),
        ["NavM4"] = ("QR-код", "QR Code"),
        ["NavM5"] = ("Настройки", "Settings"),
        ["NavM6"] = ("О программе", "About"),

        // M1
        ["M1Title"] = ("КАРТИНКА -> ASCII", "IMAGE -> ASCII"),
        ["M1DropHint"] = ("Перетащите фото или выберите файл:", "Drop image or browse file:"),
        ["M1NoImage"] = ("Файл не выбран", "No image loaded"),
        ["OpenImage"] = ("Открыть фото", "Open Photo"),
        ["ClearImage"] = ("Убрать фото", "Clear"),
        ["DetailLabel"] = ("ШИРИНА (символов):", "WIDTH (chars):"),
        ["PixelsPerChar"] = ("ПИКСЕЛЕЙ НА 1 СИМВОЛ:", "PIXELS PER 1 CHAR:"),
        ["RampPreset"] = ("НАБОР СИМВОЛОВ:", "RAMP PRESET:"),
        ["CustomRamp"] = ("СВОЙ НАБОР:", "CUSTOM RAMP:"),
        ["Gamma"] = ("ГАММА (при отпускании):", "GAMMA (on release):"),
        ["BrightnessLabel"] = ("ЯРКОСТЬ:", "BRIGHTNESS:"),
        ["ContrastLabel"] = ("КОНТРАСТ:", "CONTRAST:"),
        ["SaturationLabel"] = ("НАСЫЩЕННОСТЬ:", "SATURATION:"),
        ["ColorFilterLabel"] = ("ЦВЕТОВОЙ ФИЛЬТР:", "COLOR FILTER:"),
        ["ResetTone"] = ("Сбросить цвет/тон", "Reset Color"),
        ["ColoredAscii"] = ("Цветной ASCII (RGB)", "Colored ASCII (RGB)"),
        ["ExportHeader"] = ("ЭКСПОРТ:", "EXPORT:"),
        ["CopyPlain"] = ("Копировать текст (Ctrl+C)", "Copy Text (Ctrl+C)"),

        // M2 Wallpaper
        ["M2Title"] = ("ОБОИ РАБОЧЕГО СТОЛА", "DESKTOP WALLPAPER"),
        ["SourceType"] = ("ИСТОЧНИК:", "SOURCE:"),
        ["BrowseMedia"] = ("Выбрать файл", "Browse Media"),
        ["ClearMedia"] = ("Убрать", "Clear"),
        ["WallpaperEmptyHint"] = ("Выберите Фото, GIF или Видео для превью", "Select Photo, GIF or Video to preview"),
        ["StretchToFill"] = ("Растянуть на весь экран (без полос)", "Stretch to fill screen (no bars)"),
        ["EnableVideoAudio"] = ("Звук с видео", "Play video audio"),
        ["SavePngOnly"] = ("Сохранить PNG", "Save PNG"),
        ["SetWallpaper"] = ("УСТАНОВИТЬ ОБОИ", "SET WALLPAPER"),
        ["StopLiveWallpaper"] = ("ОСТАНОВИТЬ ЖИВЫЕ", "STOP LIVE"),
        ["MediaFps"] = ("FPS (Видео/GIF):", "FPS (Video/GIF):"),

        // M3 Editor
        ["DrawingTools"] = ("ИНСТРУМЕНТЫ:", "TOOLS:"),
        ["ActiveGlyph"] = ("СИМВОЛ:", "GLYPH:"),
        ["GlyphColor"] = ("ЦВЕТ И RGB-НАСТРОЙКА:", "COLOR & RGB PICKER:"),
        ["ShowGrid"] = ("Сетка ячеек", "Cell Grid"),
        ["MirrorX"] = ("Зеркало X (↔)", "Mirror X (↔)"),
        ["MirrorY"] = ("Зеркало Y (↕)", "Mirror Y (↕)"),
        ["ZoomLabel"] = ("Зум:", "Zoom:"),
        ["LayersExport"] = ("СЛОИ, ДЕЙСТВИЯ И ЭКСПОРТ", "LAYERS, ACTIONS & EXPORT"),
        ["Layers"] = ("СЛОИ:", "LAYERS:"),
        ["CanvasSize"] = ("ХОЛСТ (Ш x В):", "CANVAS (W x H):"),
        ["TraceUnderlay"] = ("ПОДЛОЖКА:", "UNDERLAY:"),
        ["Opacity"] = ("ПРОЗР.:", "OPACITY:"),
        ["ImportTxt"] = ("Импорт .TXT", "Import .TXT"),
        ["AddSwatch"] = ("+ В палитру", "+ Add"),
        ["RemoveSwatch"] = ("- Удалить", "- Remove"),
        ["ResetPalette"] = ("Сброс палитры", "Reset"),
        ["ToolBrush"] = ("Кисть", "Brush"),
        ["ToolEraser"] = ("Ластик", "Eraser"),
        ["ToolFill"] = ("Заливка", "Fill"),
        ["ToolLine"] = ("Линия", "Line"),
        ["ToolRectOut"] = ("Рамка □", "Rect □"),
        ["ToolRectFill"] = ("Заливка ■", "Rect ■"),
        ["ToolPicker"] = ("Пипетка", "Picker"),
        ["ToolText"] = ("Текст", "Text"),
        ["BrushSizeLabel"] = ("РАЗМЕР КИСТИ/ЛАСТИКА:", "BRUSH/ERASER SIZE:"),
        ["MoreSymbols"] = ("Доп. символы", "More Symbols"),
        ["TextStampLabel"] = ("ТЕКСТ ДЛЯ ШТАМПА:", "TEXT STAMP:"),
        ["TransformLabel"] = ("ТРАНСФОРМАЦИЯ СЛОЯ:", "LAYER TRANSFORM:"),

        // M4 QR
        ["QrPayload"] = ("ТЕКСТ ИЛИ URL:", "TEXT OR URL:"),
        ["QrMode"] = ("РЕЖИМ БЛОКОВ:", "BLOCK MODE:"),
        ["QrEcc"] = ("КОРРЕКЦИЯ ОШИБОК:", "ERROR CORRECTION:"),
        ["QuietZone"] = ("ОТСТУП:", "QUIET ZONE:"),
        ["Scale"] = ("МАСШТАБ:", "SCALE:"),
        ["QrInvert"] = ("Инвертировать QR", "Invert QR"),
        ["QrOutput"] = ("ГОТОВЫЙ QR-КОД", "QR OUTPUT"),
        ["ExportTxt"] = ("Экспорт .TXT", "Export .TXT"),

        // M5 Settings
        ["LangLabel"] = ("ЯЗЫК ИНТЕРФЕЙСА:", "INTERFACE LANGUAGE:"),
        ["ThemeLabel"] = ("ТЕМА (AUTO / ТЁМНАЯ / СВЕТЛАЯ):", "THEME (AUTO / DARK / LIGHT):"),
        ["ResetDefaults"] = ("Сбросить настройки по умолчанию", "Reset to Defaults"),

        // M6 About
        ["AuthorLabel"] = ("Автор:", "Author:"),
        ["WebsiteLabel"] = ("Сайт:", "Website:"),
        ["AboutIntro"] = ("ASCII Playground — студия для создания и редактирования ASCII-графики в строгом чёрно-белом интерфейсе.", "ASCII Playground — an ASCII graphics studio built with a clean monochrome terminal interface."),
        ["AboutSectionsHeader"] = ("ЧТО УМЕЕТ КАЖДЫЙ РАЗДЕЛ:", "WHAT EACH SECTION DOES:"),
        ["AboutSec1"] = ("• Картинка -> ASCII — преобразует фото (PNG/JPG/BMP/GIF) в ASCII с настройкой пикселей на символ, яркости, контраста, насыщенности, цветовых фильтров, зумом колёсиком и экспортом в TXT/HTML/PNG.", "• Image -> ASCII — converts photos into ASCII with pixels-per-char detail, brightness/contrast/saturation/color filters, mouse-wheel zoom, and TXT/HTML/PNG export."),
        ["AboutSec2"] = ("• Обои ПК — превращает фото в обои рабочего стола (с растягиванием без полос) и воспроизводит GIF или видео (до 60 FPS) в ASCII позади иконок.", "• Wallpaper — turns photos into full-screen desktop wallpapers and plays live ASCII GIFs or videos (up to 60 FPS) behind desktop icons."),
        ["AboutSec3"] = ("• ASCII-редактор — многослойное рисование кистью (1x1–3x3), текстом, линиями, фигурами, заливкой, зеркалами, сдвигом/отражением слоёв и RGB-палитрой.", "• ASCII Editor — multi-layer drawing with brush sizes (1x1–3x3), text stamp, lines, shapes, flood fill, mirrors, layer shift/flip, and RGB palette."),
        ["AboutSec4"] = ("• QR-код — генерирует компактные или блочные ASCII QR-коды для текста и ссылок.", "• QR Code — generates terminal-ready ASCII QR codes for text and URLs."),
        ["AboutSec5"] = ("• Настройки — переключение языка (RU/EN) и темы оформления (Авто от Windows, Тёмная, Светлая).", "• Settings — switch interface language (RU/EN) and theme (Auto from Windows, Dark, Light).")
    };

    public string this[string key]
    {
        get
        {
            if (Strings.TryGetValue(key, out var pair))
                return CurrentLanguage == AppLanguage.Ru ? pair.Ru : pair.En;
            return key;
        }
    }

    public void SetLanguage(AppLanguage language)
    {
        if (CurrentLanguage == language) return;
        CurrentLanguage = language;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CurrentLanguage)));
    }
}
