using ASCIIStudio.Core.Models;
using ASCIIStudio.UI.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ASCIIStudio.UI.ViewModels;

public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly IThemeManager _themeManager;
    private readonly LocalizationService _loc;
    private readonly IAsciiDialogService _dialogs;
    private readonly Action<AppSettings> _onSettingsApplied;

    [ObservableProperty] private AppLanguage _selectedLanguage;
    [ObservableProperty] private AppTheme _selectedTheme;

    public IEnumerable<AppLanguage> Languages => Enum.GetValues<AppLanguage>();
    public IEnumerable<AppTheme> Themes => Enum.GetValues<AppTheme>();
    public LocalizationService Loc => _loc;

    public SettingsViewModel(
        IThemeManager themeManager,
        LocalizationService loc,
        IAsciiDialogService dialogs,
        AppSettings initial,
        Action<AppSettings> onSettingsApplied)
    {
        _themeManager = themeManager;
        _loc = loc;
        _dialogs = dialogs;
        _onSettingsApplied = onSettingsApplied;

        _selectedLanguage = initial.Language;
        _selectedTheme = initial.Theme;
    }

    partial void OnSelectedLanguageChanged(AppLanguage value) => PushUpdate();
    partial void OnSelectedThemeChanged(AppTheme value) => PushUpdate();

    public void SyncFromExternal(AppSettings settings)
    {
        SelectedLanguage = settings.Language;
        SelectedTheme = settings.Theme;
    }

    [RelayCommand]
    private void ResetDefaults()
    {
        var def = new AppSettings();
        SyncFromExternal(def);
        _dialogs.ShowInfo("ASCII Playground",
            _loc.CurrentLanguage == AppLanguage.Ru
                ? "Настройки сброшены на значения по умолчанию."
                : "Settings restored to defaults.");
    }

    private void PushUpdate()
    {
        var updated = new AppSettings
        {
            Language = SelectedLanguage,
            Theme = SelectedTheme
        };
        _themeManager.ApplyTheme(updated.Theme);
        _loc.SetLanguage(updated.Language);
        _onSettingsApplied(updated);
    }
}
