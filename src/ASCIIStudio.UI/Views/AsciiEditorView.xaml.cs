using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ASCIIStudio.UI.ViewModels;

namespace ASCIIStudio.UI.Views;

public partial class AsciiEditorView : UserControl
{
    public AsciiEditorView() => InitializeComponent();

    private void OnSwatchRightClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is string hex && DataContext is AsciiEditorViewModel vm)
        {
            vm.RemoveColorFromPaletteCommand.Execute(hex);
            e.Handled = true;
        }
    }

    private void OnCanvasMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0)
            return;

        if (DataContext is AsciiEditorViewModel vm)
        {
            double step = e.Delta > 0 ? 0.12 : -0.12;
            vm.CanvasZoom = Math.Clamp(Math.Round(vm.CanvasZoom + step, 2), 0.3, 3.0);
            e.Handled = true;
        }
    }
}
