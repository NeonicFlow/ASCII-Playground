using System.Windows;
using ASCIIStudio.UI.Views;

namespace ASCIIStudio.UI.Services;

public enum AsciiDialogKind
{
    Info = 0,
    Warning = 1,
    Error = 2,
    Confirm = 3
}

public interface IAsciiDialogService
{
    void ShowInfo(string title, string message);
    void ShowError(string title, string message);
    bool Confirm(string title, string message);
}

/// <summary>
/// Shows pure-ASCII framed modal dialogs instead of standard Windows MessageBoxes.
/// </summary>
public sealed class AsciiDialogService : IAsciiDialogService
{
    public void ShowInfo(string title, string message) =>
        Show(title, message, AsciiDialogKind.Info);

    public void ShowError(string title, string message) =>
        Show(title, message, AsciiDialogKind.Error);

    public bool Confirm(string title, string message) =>
        Show(title, message, AsciiDialogKind.Confirm);

    private static bool Show(string title, string message, AsciiDialogKind kind)
    {
        var dialog = new AsciiDialogWindow(title, message, kind);
        var owner = Application.Current?.MainWindow;
        if (owner != null && owner.IsVisible)
            dialog.Owner = owner;

        return dialog.ShowDialog() == true;
    }
}
