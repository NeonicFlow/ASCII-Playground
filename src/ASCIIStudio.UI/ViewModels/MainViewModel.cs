using ASCIIStudio.Core.Models;
using ASCIIStudio.Core.Services;
using ASCIIStudio.UI.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ASCIIStudio.UI.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    private readonly ISettingsService _settingsService;
    private readonly IThemeManager _themeManager;
    private readonly LocalizationService _loc;
    private readonly AppSettings _settings;

    public LocalizationService Loc => _loc;

    public ImageToAsciiViewModel M1Image { get; }
    public WallpaperViewModel M2Wallpaper { get; }
    public AsciiEditorViewModel M3Editor { get; }
    public QrAsciiViewModel M4QrCode { get; }
    public SettingsViewModel M5Settings { get; }
    public AboutViewModel M6About { get; }

    [ObservableProperty] private string _activeModuleKey = "M1";
    [ObservableProperty] private object _currentViewModel;
    [ObservableProperty] private string _themeButtonLabel = string.Empty;
    [ObservableProperty] private string _langButtonLabel = string.Empty;
    [ObservableProperty] private string _statusBarText = "ASCII PLAYGROUND";

    public MainViewModel(
        ISettingsService settingsService,
        IThemeManager themeManager,
        LocalizationService loc,
        IAsciiDialogService dialogs,
        ImageToAsciiViewModel m1,
        WallpaperViewModel m2,
        AsciiEditorViewModel m3,
        QrAsciiViewModel m4,
        AboutViewModel m6)
    {
        _settingsService = settingsService;
        _themeManager = themeManager;
        _loc = loc;

        M1Image = m1;
        M2Wallpaper = m2;
        M3Editor = m3;
        M4QrCode = m4;
        M6About = m6;

        _settings = _settingsService.Load();
        _themeManager.ApplyTheme(_settings.Theme);
        _loc.SetLanguage(_settings.Language);

        M5Settings = new SettingsViewModel(themeManager, loc, dialogs, _settings, ApplySettingsFromView);

        UpdateHeaderLabels();
        _currentViewModel = m1;
        Navigate(_settings.LastActiveModule);
    }

    [RelayCommand]
    private void Navigate(string moduleKey)
    {
        ActiveModuleKey = moduleKey;
        CurrentViewModel = moduleKey switch
        {
            "M1" => M1Image,
            "M2" => M2Wallpaper,
            "M3" => M3Editor,
            "M4" => M4QrCode,
            "M5" => M5Settings,
            "M6" => M6About,
            _ => M1Image
        };

        StatusBarText = $"[{moduleKey}] // ASCII PLAYGROUND";
        _settings.LastActiveModule = moduleKey;
        SaveSettingsSafe();
    }

    [RelayCommand]
    private void ToggleTheme()
    {
        var next = _themeManager.CycleTheme();
        _settings.Theme = next;
        M5Settings.SyncFromExternal(_settings);
        UpdateHeaderLabels();
        SaveSettingsSafe();
    }

    [RelayCommand]
    private void ToggleLanguage()
    {
        var next = _loc.CurrentLanguage == AppLanguage.Ru ? AppLanguage.En : AppLanguage.Ru;
        _loc.SetLanguage(next);
        _settings.Language = next;
        M5Settings.SyncFromExternal(_settings);
        UpdateHeaderLabels();
        SaveSettingsSafe();
    }

    public IHotkeyHandler? ActiveHotkeyHandler => CurrentViewModel as IHotkeyHandler;

    private void ApplySettingsFromView(AppSettings updated)
    {
        _settings.Language = updated.Language;
        _settings.Theme = updated.Theme;

        UpdateHeaderLabels();
        SaveSettingsSafe();
    }

    private void UpdateHeaderLabels()
    {
        ThemeButtonLabel = _themeManager.SelectedMode switch
        {
            AppTheme.Auto => _loc["ThemeAuto"],
            AppTheme.Light => _loc["ThemeLight"],
            _ => _loc["ThemeDark"]
        };
        LangButtonLabel = _loc.CurrentLanguage == AppLanguage.Ru
            ? _loc["LangBtnRu"]
            : _loc["LangBtnEn"];
    }

    private void SaveSettingsSafe()
    {
        try
        {
            _settingsService.Save(_settings);
        }
        catch
        {
        }
    }
}
