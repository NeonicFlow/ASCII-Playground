using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ASCIIStudio.UI.ViewModels;

namespace ASCIIStudio.UI.Views;

public partial class WallpaperView : UserControl
{
    public WallpaperView()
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
        UpdateViewbox();
    }

    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(WallpaperViewModel.PreviewZoom)
            or nameof(WallpaperViewModel.PreviewDocument)
            or nameof(WallpaperViewModel.StretchToFill))
        {
            UpdateViewbox();
        }
    }

    private void OnScrollerSizeChanged(object sender, SizeChangedEventArgs e) => UpdateViewbox();

    private void UpdateViewbox()
    {
        if (DataContext is not WallpaperViewModel vm) return;
        PreviewViewbox.Stretch = vm.StretchToFill ? Stretch.Fill : Stretch.Uniform;

        double baseW = Math.Max(100, PreviewScroller.ViewportWidth > 20 ? PreviewScroller.ViewportWidth - 8 : PreviewScroller.ActualWidth - 16);
        double baseH = Math.Max(100, PreviewScroller.ViewportHeight > 20 ? PreviewScroller.ViewportHeight - 8 : PreviewScroller.ActualHeight - 16);
        double zoom = Math.Clamp(vm.PreviewZoom, 0.25, 4.0);
        PreviewViewbox.Width = baseW * zoom;
        PreviewViewbox.Height = baseH * zoom;
    }

    private void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0)
            return;

        if (DataContext is WallpaperViewModel vm)
        {
            double factor = e.Delta > 0 ? 1.15 : 1.0 / 1.15;
            vm.PreviewZoom = Math.Clamp(Math.Round(vm.PreviewZoom * factor, 2), 0.25, 4.0);
            e.Handled = true;
        }
    }

    private void OnGammaCommit(object sender, RoutedEventArgs e)
    {
        if (DataContext is WallpaperViewModel vm)
            vm.CommitGamma();
    }
}
