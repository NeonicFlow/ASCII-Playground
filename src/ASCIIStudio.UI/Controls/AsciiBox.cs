using System.Windows;
using System.Windows.Controls;

namespace ASCIIStudio.UI.Controls;

/// <summary>
/// Container decorated with authentic ASCII box-drawing borders (╔═╗║╚╝ or ┌─┐│└┘) and an inline title header.
/// </summary>
public sealed class AsciiBox : ContentControl
{
    public static readonly DependencyProperty TitleProperty =
        DependencyProperty.Register(nameof(Title), typeof(string), typeof(AsciiBox),
            new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty UseDoubleBorderProperty =
        DependencyProperty.Register(nameof(UseDoubleBorder), typeof(bool), typeof(AsciiBox),
            new PropertyMetadata(false));

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public bool UseDoubleBorder
    {
        get => (bool)GetValue(UseDoubleBorderProperty);
        set => SetValue(UseDoubleBorderProperty, value);
    }

    static AsciiBox()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(AsciiBox),
            new FrameworkPropertyMetadata(typeof(AsciiBox)));
    }
}
