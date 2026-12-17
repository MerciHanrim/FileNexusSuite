using System.Windows;
using System.Windows.Controls;

namespace FileNexus.App;

/// <summary>
/// Makes the content of a scroll viewer exactly as high as the visible area, and scroll only below a minimum height.
/// Without it a long list inside would grow to its full length and lose its own scrolling.
/// </summary>
public static class Fill
{
    public static readonly DependencyProperty MinHeightProperty = DependencyProperty.RegisterAttached("MinHeight", typeof(double), typeof(Fill), new PropertyMetadata(0.0, Changed));
    public static double GetMinHeight(DependencyObject o) => (double)o.GetValue(MinHeightProperty);
    public static void SetMinHeight(DependencyObject o, double value) => o.SetValue(MinHeightProperty, value);

    private static void Changed(DependencyObject o, DependencyPropertyChangedEventArgs e)
    {
        var viewer = (ScrollViewer)o;
        viewer.SizeChanged += (_, _) =>
        {
            if (viewer.Content is FrameworkElement content) content.Height = Math.Max(viewer.ActualHeight, GetMinHeight(viewer));
        };
    }
}
