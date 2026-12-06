using System.Windows;
using System.Windows.Input;
using ASCIIStudio.UI.Services;

namespace ASCIIStudio.UI.Views;

public partial class AsciiDialogWindow : Window
{
    public AsciiDialogWindow(string title, string message, AsciiDialogKind kind)
    {
        InitializeComponent();

        string badge = kind switch
        {
            AsciiDialogKind.Error => "[!] ERROR",
            AsciiDialogKind.Warning => "[?] WARN",
            AsciiDialogKind.Confirm => "[?] CONFIRM",
            _ => "[i] INFO"
        };

        FrameBox.Title = $"{badge}: {title}";
        MessageText.Text = message;

        if (kind == AsciiDialogKind.Confirm)
            CancelButton.Visibility = Visibility.Visible;

        MouseLeftButtonDown += (_, e) =>
        {
            if (e.ButtonState == MouseButtonState.Pressed)
                DragMove();
        };
    }

    private void OnOkClick(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
