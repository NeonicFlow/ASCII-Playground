using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ASCIIStudio.UI.ViewModels;

namespace ASCIIStudio.UI;

public partial class MainWindow : Window
{
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        PreviewKeyDown += OnWindowPreviewKeyDown;
    }

    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (DataContext is not MainViewModel vm) return;
        if ((Keyboard.Modifiers & ModifierKeys.Control) == 0) return;

        // Allow native text selection copy/paste/undo inside TextBox inputs
        bool insideTextBox = Keyboard.FocusedElement is TextBox;
        var handler = vm.ActiveHotkeyHandler;
        if (handler == null) return;

        switch (e.Key)
        {
            case Key.Z when !insideTextBox:
                handler.OnUndo();
                e.Handled = true;
                break;
            case Key.Y when !insideTextBox:
                handler.OnRedo();
                e.Handled = true;
                break;
            case Key.S:
                handler.OnSave();
                e.Handled = true;
                break;
            case Key.O:
                handler.OnOpen();
                e.Handled = true;
                break;
            case Key.C when !insideTextBox:
                handler.OnCopy();
                e.Handled = true;
                break;
            case Key.V when !insideTextBox:
                handler.OnPaste();
                e.Handled = true;
                break;
        }
    }

    private void OnMinimizeClick(object sender, RoutedEventArgs e) =>
        WindowState = WindowState.Minimized;

    private void OnMaximizeClick(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void OnCloseClick(object sender, RoutedEventArgs e) =>
        Close();
}
