using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace FileNexus.App;

/// <summary>
/// Three softly moving triangles at the edge of a scroll viewer, shown while there is more to see in that direction.
/// Belongs into the template of the scroll viewer (style "HintScroll").
/// </summary>
public sealed class ScrollHint : FrameworkElement
{
    public static readonly DependencyProperty ForegroundProperty = DependencyProperty.Register(nameof(Foreground), typeof(Brush), typeof(ScrollHint),
        new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));
    private static readonly DependencyProperty PhaseProperty = DependencyProperty.Register("Phase", typeof(double), typeof(ScrollHint),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    private ScrollViewer? _viewer;

    public Brush Foreground { get => (Brush)GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }
    public bool Up { get; set; }

    public ScrollHint()
    {
        IsHitTestVisible = false;
        Visibility = Visibility.Hidden;
        Loaded += (_, _) =>
        {
            if (_viewer == null && TemplatedParent is ScrollViewer viewer) (_viewer = viewer).ScrollChanged += (_, _) => Sync();
            Sync();
        };
        // the animation costs nothing while the hint cannot be seen
        IsVisibleChanged += (_, _) => BeginAnimation(PhaseProperty, !IsVisible ? null : Motion());
    }

    private static DoubleAnimation Motion()
    {
        var motion = new DoubleAnimation(0, 2 * Math.PI, TimeSpan.FromSeconds(2.4)) { RepeatBehavior = RepeatBehavior.Forever };
        Timeline.SetDesiredFrameRate(motion, 30);
        return motion;
    }

    private void Sync()
    {
        if (_viewer == null) return;
        bool more = Up ? _viewer.VerticalOffset > 1 : _viewer.VerticalOffset < _viewer.ScrollableHeight - 1;
        Visibility = more ? Visibility.Visible : Visibility.Hidden;
    }

    protected override void OnRender(DrawingContext dc)
    {
        double wave = Math.Sin((double)GetValue(PhaseProperty)), fade = (wave + 1) / 2, w = ActualWidth, h = ActualHeight;
        var color = (Foreground as SolidColorBrush)?.Color ?? Colors.Gray;
        Color Alpha(double a) => Color.FromArgb((byte)a, color.R, color.G, color.B);
        var (first, last) = Up ? (Alpha(32 + fade * 24), Alpha(0)) : (Alpha(0), Alpha(32 + fade * 24));
        dc.DrawRectangle(new LinearGradientBrush(first, last, 90), null, new Rect(0, 0, w, h));

        const double tw = 9, th = 5, gap = 8;
        double x = (w - 3 * tw - 2 * gap) / 2, y = h / 2 + (Up ? -3 : 3) * wave, tip = Up ? -th / 2 : th / 2;
        foreach (var alpha in new[] { 90, 170, 255 })
        {
            var shape = new StreamGeometry();
            using (var g = shape.Open())
            {
                g.BeginFigure(new(x, y - tip), true, true);
                g.LineTo(new(x + tw, y - tip), false, false);
                g.LineTo(new(x + tw / 2, y + tip), false, false);
            }
            dc.DrawGeometry(new SolidColorBrush(Alpha(alpha * (0.35 + fade * 0.65))), null, shape);
            x += tw + gap;
        }
    }
}
