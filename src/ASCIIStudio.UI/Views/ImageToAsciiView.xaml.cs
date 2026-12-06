using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ASCIIStudio.UI.ViewModels;

namespace ASCIIStudio.UI.Views;

public partial class ImageToAsciiView : UserControl
{
    public ImageToAsciiView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is INotifyPropertyChanged oldVm)
            oldVm.PropertyChanged -= OnVmPropertyChanged;
        if (e.NewValue is INotifyPropertyChanged newVm)
            newVm.PropertyChanged += OnVmPropertyChanged;
        UpdateViewboxSize();
    }

    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ImageToAsciiViewModel.PreviewZoom) or nameof(ImageToAsciiViewModel.OutputDocument))
            UpdateViewboxSize();
    }

    private void OnScrollerSizeChanged(object sender, SizeChangedEventArgs e) => UpdateViewboxSize();

    private void UpdateViewboxSize()
    {
        if (DataContext is not ImageToAsciiViewModel vm) return;
        double baseW = Math.Max(100, PreviewScroller.ViewportWidth > 20 ? PreviewScroller.ViewportWidth - 8 : PreviewScroller.ActualWidth - 16);
        double baseH = Math.Max(100, PreviewScroller.ViewportHeight > 20 ? PreviewScroller.ViewportHeight - 8 : PreviewScroller.ActualHeight - 16);
        double zoom = Math.Clamp(vm.PreviewZoom, 0.25, 4.0);
        PreviewViewbox.Width = baseW * zoom;
        PreviewViewbox.Height = baseH * zoom;
    }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop)
            ? DragDropEffects.Copy
            : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnFileDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
        {
            if (DataContext is ImageToAsciiViewModel vm)
                vm.LoadImageFromPath(files[0]);
        }
    }

    private void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0)
            return;

        if (DataContext is ImageToAsciiViewModel vm)
        {
            double factor = e.Delta > 0 ? 1.15 : 1.0 / 1.15;
            vm.PreviewZoom = Math.Clamp(Math.Round(vm.PreviewZoom * factor, 2), 0.25, 4.0);
            e.Handled = true;
        }
    }

    private void OnGammaCommit(object sender, RoutedEventArgs e)
    {
        if (DataContext is ImageToAsciiViewModel vm)
            vm.CommitGamma();
    }
}
