using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace FileNexus.App;

/// <summary>
/// Border with a soft shadow below it, in the color of its line. The shadow is painted here
/// because a shadow effect would turn the whole content into a picture and blur its text.
/// </summary>
public sealed class Card : Border
{
    private const int Layers = 6;
    private const double Step = 2, Down = 3, Strength = 0.25;

    protected override void OnRender(DrawingContext dc)
    {
        if (BorderBrush is SolidColorBrush { Color: var c })
            for (int i = Layers; i > 0; i--)
            {
                // the layers add up to a curve that fades out quickly
                double grow = i * Step, alpha = Strength * (2 * (Layers - i) + 1) / (Layers * Layers);
                var brush = new SolidColorBrush(Color.FromArgb((byte)Math.Round(alpha * 255), c.R, c.G, c.B));
                brush.Freeze();
                var area = new Rect(-grow, Down - grow, ActualWidth + 2 * grow, ActualHeight + 2 * grow);
                dc.DrawRoundedRectangle(brush, null, area, CornerRadius.TopLeft + grow, CornerRadius.TopLeft + grow);
            }
        base.OnRender(dc);
    }
}
