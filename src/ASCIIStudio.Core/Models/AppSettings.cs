namespace ASCIIStudio.Core.Models;

public enum AppTheme
{
    Auto = 0,
    Dark = 1,
    Light = 2
}

public enum AppLanguage
{
    Ru = 0,
    En = 1
}

public sealed class AppSettings
{
    public AppTheme Theme { get; set; } = AppTheme.Auto;
    public AppLanguage Language { get; set; } = AppLanguage.Ru;
    public string DefaultAsciiRamp { get; set; } = " .:-=+*#%@";
    public string LastActiveModule { get; set; } = "M1";
}
