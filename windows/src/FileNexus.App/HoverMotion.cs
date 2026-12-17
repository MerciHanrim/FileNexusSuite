using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace FileNexus.App;

/// <summary>Moves the icon of a button while the mouse is over it: "bounce" hops, "spin" turns.</summary>
public static class HoverMotion
{
    public static readonly DependencyProperty KindProperty = DependencyProperty.RegisterAttached("Kind", typeof(string), typeof(HoverMotion), new PropertyMetadata(null, Changed));
    public static string? GetKind(DependencyObject o) => (string?)o.GetValue(KindProperty);
    public static void SetKind(DependencyObject o, string? value) => o.SetValue(KindProperty, value);

    private static void Changed(DependencyObject o, DependencyPropertyChangedEventArgs e)
    {
        var button = (Button)o;
        button.MouseEnter += (_, _) => Start(button);
        button.MouseLeave += (_, _) => Stop(button);
    }

    private static void Start(Button button)
    {
        if (button.Template.FindName("Glyph", button) is not UIElement icon) return;
        if (GetKind(button) == "spin")
        {
            if (icon.RenderTransform is not RotateTransform turn || turn.IsFrozen) icon.RenderTransform = turn = new RotateTransform();
            icon.RenderTransformOrigin = new(0.5, 0.5);
            turn.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(turn.Angle, turn.Angle + 360, TimeSpan.FromSeconds(4.3)) { RepeatBehavior = RepeatBehavior.Forever });
        }
        else
        {
            if (icon.RenderTransform is not TranslateTransform move || move.IsFrozen) icon.RenderTransform = move = new TranslateTransform();
            move.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, -4, TimeSpan.FromSeconds(0.39))
                { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseOut } });
        }
    }

    /// <summary>Glides back to the resting position instead of jumping there.</summary>
    private static void Stop(Button button)
    {
        if (button.Template.FindName("Glyph", button) is not UIElement icon) return;
        if (icon.RenderTransform is RotateTransform { IsFrozen: false } turn)
        {
            double from = turn.Angle % 360;
            turn.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(from, from < 180 ? 0 : 360, TimeSpan.FromSeconds(0.6)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        }
        else if (icon.RenderTransform is TranslateTransform { IsFrozen: false } move)
            move.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(move.Y, 0, TimeSpan.FromSeconds(0.25)) { EasingFunction = new SineEase { EasingMode = EasingMode.EaseIn } });
    }
}
