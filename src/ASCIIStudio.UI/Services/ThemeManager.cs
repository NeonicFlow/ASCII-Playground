using System.Windows;
using ASCIIStudio.Core.Models;
using Microsoft.Win32;

namespace ASCIIStudio.UI.Services;

public interface IThemeManager
{
    AppTheme SelectedMode { get; }
    AppTheme EffectiveTheme { get; }
    void ApplyTheme(AppTheme theme);
    AppTheme CycleTheme();
}

/// <summary>
/// Swaps DarkTheme.xaml / LightTheme.xaml dynamically and supports Auto Windows system theme tracking.
/// </summary>
public sealed class ThemeManager : IThemeManager, IDisposable
{
    private const string DarkUri = "Themes/DarkTheme.xaml";
    private const string LightUri = "Themes/LightTheme.xaml";

    public AppTheme SelectedMode { get; private set; } = AppTheme.Auto;
    public AppTheme EffectiveTheme { get; private set; } = AppTheme.Dark;

    public ThemeManager()
    {
        SystemEvents.UserPreferenceChanged += OnSystemPreferenceChanged;
    }

    public void ApplyTheme(AppTheme theme)
    {
        SelectedMode = theme;
        EffectiveTheme = theme == AppTheme.Auto ? DetectWindowsTheme() : theme;
        ApplyEffectiveDictionary(EffectiveTheme);
    }

    public AppTheme CycleTheme()
    {
        var next = SelectedMode switch
        {
            AppTheme.Auto => AppTheme.Dark,
            AppTheme.Dark => AppTheme.Light,
            _ => AppTheme.Auto
        };
        ApplyTheme(next);
        return next;
    }

    public static AppTheme DetectWindowsTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            object? val = key?.GetValue("AppsUseLightTheme");
            if (val is int i)
                return i == 0 ? AppTheme.Dark : AppTheme.Light;
        }
        catch
        {
        }
        return AppTheme.Dark;
    }

    private void OnSystemPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (SelectedMode != AppTheme.Auto || e.Category != UserPreferenceCategory.General)
            return;

        Application.Current?.Dispatcher.InvokeAsync(() =>
        {
            EffectiveTheme = DetectWindowsTheme();
            ApplyEffectiveDictionary(EffectiveTheme);
        });
    }

    private static void ApplyEffectiveDictionary(AppTheme effective)
    {
        var app = Application.Current;
        if (app == null) return;

        string targetUri = effective == AppTheme.Light ? LightUri : DarkUri;
        var merged = app.Resources.MergedDictionaries;

        for (int i = merged.Count - 1; i >= 0; i--)
        {
            string? src = merged[i].Source?.OriginalString;
            if (src != null && (src.EndsWith("DarkTheme.xaml", StringComparison.OrdinalIgnoreCase)
                             || src.EndsWith("LightTheme.xaml", StringComparison.OrdinalIgnoreCase)))
            {
                merged.RemoveAt(i);
            }
        }

        merged.Insert(0, new ResourceDictionary
        {
            Source = new Uri(targetUri, UriKind.Relative)
        });
    }

    public void Dispose()
    {
        SystemEvents.UserPreferenceChanged -= OnSystemPreferenceChanged;
    }
}
