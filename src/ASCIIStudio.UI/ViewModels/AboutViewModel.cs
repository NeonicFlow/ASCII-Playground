using System.Diagnostics;
using ASCIIStudio.UI.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ASCIIStudio.UI.ViewModels;

public sealed partial class AboutViewModel : ObservableObject
{
    public LocalizationService Loc => LocalizationService.Instance;

    public string AsciiBanner =>
"""
    ___   _____ ______________   ____  __    _____  ____________  ____  __  ___   ______
   /   | / ___// ____/  _/  _/  / __ \/ /   /   \ \/ / ____/ __ \/ __ \/ / / / | / / __ \
  / /| | \__ \/ /    / / / /   / /_/ / /   / /| |\  / / __/ /_/ / / / / / / /  |/ / / / /
 / ___ |___/ / /____/ /_/ /   / ____/ /___/ ___ |/ / /_/ / _, _/ /_/ / /_/ / /|  / /_/ /
/_/  |_/____/\____/___/___/  /_/   /_____/_/  |_/_/\____/_/ |_|\____/\____/_/ |_/\____/
""";

    public string Version => "ASCII Playground v1.0.0";
    public string Author => "neonicflow";
    public string Website => "neonicflow.ru";
    public string BoostyLabel => "boosty.to/neonicflow";

    [RelayCommand]
    private void OpenWebsite() => OpenUrl("https://neonicflow.ru");

    [RelayCommand]
    private void OpenBoosty() => OpenUrl("https://boosty.to/neonicflow");

    private static void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch
        {
        }
    }
}
