using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace ASCIIStudio.UI.Controls;

/// <summary>
/// Enables smooth middle-mouse-button drag panning inside any ScrollViewer.
/// </summary>
public static class ScrollPanBehavior
{
    public static readonly DependencyProperty EnableMiddlePanProperty =
        DependencyProperty.RegisterAttached(
            "EnableMiddlePan",
            typeof(bool),
            typeof(ScrollPanBehavior),
            new PropertyMetadata(false, OnEnableMiddlePanChanged));

    private static readonly DependencyProperty PanStateProperty =
        DependencyProperty.RegisterAttached("PanState", typeof(PanState), typeof(ScrollPanBehavior));

    public static bool GetEnableMiddlePan(DependencyObject obj) => (bool)obj.GetValue(EnableMiddlePanProperty);
    public static void SetEnableMiddlePan(DependencyObject obj, bool value) => obj.SetValue(EnableMiddlePanProperty, value);

    private sealed class PanState
    {
        public bool IsPanning;
        public Point LastPoint;
        public Cursor? PreviousCursor;
    }

    private static void OnEnableMiddlePanChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not ScrollViewer sv) return;

        if ((bool)e.NewValue)
        {
            sv.SetValue(PanStateProperty, new PanState());
            sv.PreviewMouseDown += OnPreviewMouseDown;
            sv.PreviewMouseMove += OnPreviewMouseMove;
            sv.PreviewMouseUp += OnPreviewMouseUp;
            sv.LostMouseCapture += OnLostMouseCapture;
        }
        else
        {
            sv.PreviewMouseDown -= OnPreviewMouseDown;
            sv.PreviewMouseMove -= OnPreviewMouseMove;
            sv.PreviewMouseUp -= OnPreviewMouseUp;
            sv.LostMouseCapture -= OnLostMouseCapture;
            sv.ClearValue(PanStateProperty);
        }
    }

    private static void OnPreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Middle || sender is not ScrollViewer sv) return;
        var state = (PanState?)sv.GetValue(PanStateProperty);
        if (state == null) return;

        state.IsPanning = true;
        state.LastPoint = e.GetPosition(sv);
        state.PreviousCursor = sv.Cursor;
        sv.Cursor = Cursors.SizeAll;
        sv.CaptureMouse();
        e.Handled = true;
    }

    private static void OnPreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (sender is not ScrollViewer sv) return;
        var state = (PanState?)sv.GetValue(PanStateProperty);
        if (state == null || !state.IsPanning) return;

        Point current = e.GetPosition(sv);
        double dx = current.X - state.LastPoint.X;
        double dy = current.Y - state.LastPoint.Y;
        state.LastPoint = current;

        sv.ScrollToHorizontalOffset(sv.HorizontalOffset - dx);
        sv.ScrollToVerticalOffset(sv.VerticalOffset - dy);
    }

    private static void OnPreviewMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Middle || sender is not ScrollViewer sv) return;
        EndPan(sv);
        e.Handled = true;
    }

    private static void OnLostMouseCapture(object sender, MouseEventArgs e)
    {
        if (sender is ScrollViewer sv)
            EndPan(sv);
    }

    private static void EndPan(ScrollViewer sv)
    {
        var state = (PanState?)sv.GetValue(PanStateProperty);
        if (state == null || !state.IsPanning) return;

        state.IsPanning = false;
        sv.Cursor = state.PreviousCursor;
        if (sv.IsMouseCaptured)
            sv.ReleaseMouseCapture();
    }
}
