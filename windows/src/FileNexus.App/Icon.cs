using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace FileNexus.App;

/// <summary>The v1.x vector icons on a 24×24 grid. The Kind property can also be attached to a button.</summary>
public sealed class Icon : FrameworkElement
{
    public static readonly DependencyProperty KindProperty = DependencyProperty.RegisterAttached(
        "Kind", typeof(string), typeof(Icon), new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));
    public static string GetKind(DependencyObject o) => (string)o.GetValue(KindProperty);
    public static void SetKind(DependencyObject o, string value) => o.SetValue(KindProperty, value);
    public string Kind { get => GetKind(this); set => SetKind(this, value); }

    public static readonly DependencyProperty ForegroundProperty = TextElement.ForegroundProperty.AddOwner(
        typeof(Icon), new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsRender));
    public Brush Foreground { get => (Brush)GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }

    private sealed record Shape(string? Fill, string? Line = null)
    {
        public readonly Geometry? FillPath = Parse(Fill), LinePath = Parse(Line);
        private static Geometry? Parse(string? d)
        {
            if (d == null) return null;
            var g = Geometry.Parse("F1 " + d);
            g.Freeze();
            return g;
        }
    }

    private static string Circle(double x, double y, double r) =>
        FormattableString.Invariant($"M{x - r},{y}A{r},{r} 0 1 0 {x + r},{y}A{r},{r} 0 1 0 {x - r},{y}Z");

    private static readonly Dictionary<string, Shape> Shapes = new()
    {
        ["document"] = new("M6 2h9l5 5v15H6V2zm8 0v5h5"),
        ["folder_open"] = new("M3 6h7l2 2h9v12H3V6z"),
        ["folder"] = new("M10 4l2 2h8a1 1 0 0 1 1 1v12a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1V5a1 1 0 0 1 1-1h6z"),
        ["refresh"] = new("M12 4V1L8 5l4 4V6c3.3 0 6 2.7 6 6 0 1.1-.3 2.1-.8 3l1.5 1.5C19.5 15 20 13.6 20 12c0-4.4-3.6-8-8-8zm-6.7.7L3.8 6.2C2.5 7.9 2 9.4 2 12c0 4.4 3.6 8 8 8v3l4-4-4-4v3c-3.3 0-6-2.7-6-6 0-1.1.3-2.1.8-3l-1.5-1.3z"),
        ["magnifier"] = new("M10 2a8 8 0 0 1 6.3 12.9l5.4 5.4-1.4 1.4-5.4-5.4A8 8 0 1 1 10 2zm0 2a6 6 0 1 0 0 12 6 6 0 0 0 0-12z"),
        ["save"] = new("M17 3H5a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h14V7l-2-4zM12 19a2 2 0 1 1 0-4 2 2 0 0 1 0 4zm1-10H7V5h6v4z"),
        ["trash"] = new("M3 6h18v2H3V6zm2 3h14l-1.5 12h-11L5 9zm5 2v8h2v-8h-2zm4 0v8h2v-8h-2z"),
        ["arrow_up"] = new("M12 4l-8 8h5v8h6v-8h5l-8-8z"),
        ["arrow_down"] = new("M12 20l8-8h-5V4h-6v8H4l8 8z"),
        ["broom"] = new("M2 20h20v2H2v-2zm10-18l6 6-8 8-6-6 8-8z"),
        ["document_line"] = new(null, "M6 2h9l5 5v15H6zM14 2v5h5"),
        ["folder_open_line"] = new(null, "M3 6h7l2 2h9v12H3z"),
        ["tag_line"] = new(Circle(15, 9, 1.5), "M3 12l9-9h9v9l-9 9z"),
        ["folder_line"] = new(null, "M3 6h7l2 2h9v10H3z"),
        ["wrench_line"] = new(null, "M14 2a6 6 0 0 0-6 6c0 1 .2 2 .6 2.9L2 18l4 4 6.1-6.6c.9.4 1.9.6 2.9.6a6 6 0 0 0 0-12z"),
        ["broom_line"] = new(null, "M19 5L5 19M5 19h6m-6 0v-6"),
        ["question_line"] = new(Circle(12, 18.5, 0.8), "M12 14a4 4 0 1 0-4-4"),
        ["gear_line"] = new(null, Circle(12, 12, 3) +
            "M19.4 15a1.65 1.65 0 0 0 .33 1.82l.06.06a2 2 0 1 1-2.83 2.83l-.06-.06a1.65 1.65 0 0 0-1.82-.33 1.65 1.65 0 0 0-1 1.51V21a2 2 0 1 1-4 0v-.09" +
            "a1.65 1.65 0 0 0-1-1.51 1.65 1.65 0 0 0-1.82.33l-.06.06a2 2 0 1 1-2.83-2.83l.06-.06a1.65 1.65 0 0 0 .33-1.82 1.65 1.65 0 0 0-1.51-1H3a2 2 0 1 1 0-4h.09" +
            "a1.65 1.65 0 0 0 1.51-1 1.65 1.65 0 0 0-.33-1.82l-.06-.06a2 2 0 1 1 2.83-2.83l.06.06a1.65 1.65 0 0 0 1.82.33h.09a1.65 1.65 0 0 0 1-1.51V3a2 2 0 1 1 4 0v.09" +
            "a1.65 1.65 0 0 0 1 1.51 1.65 1.65 0 0 0 1.82-.33l.06-.06a2 2 0 1 1 2.83 2.83l-.06.06a1.65 1.65 0 0 0-.33 1.82v.09a1.65 1.65 0 0 0 1.51 1H21a2 2 0 1 1 0 4h-.09" +
            "a1.65 1.65 0 0 0-1.51 1z"),
        ["info_line"] = new(Circle(12, 8, 0.8), Circle(12, 12, 10) + "M12 16v-4"),
        ["theme_line"] = new(Circle(7.5, 11.5, 1.2) + Circle(10.5, 7.5, 1.2) + Circle(15, 7.8, 1.2),
            "M12 3a9 9 0 1 0 0 18c1.4 0 2-.9 2-1.8 0-1.2-1-1.6-1-2.7 0-1 .8-1.5 1.8-1.5H17a4 4 0 0 0 4-4c0-4.4-4-8-9-8z"),
        ["globe_line"] = new(null, Circle(12, 12, 10) + "M2 12h20M12 2a15.3 15.3 0 0 0 0 20M12 2a15.3 15.3 0 0 1 0 20"),
        ["keyboard_line"] = new(null, "M4 6h16a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2zM6 10h.01M10 10h.01M14 10h.01M18 10h.01M6 14h12"),
        ["license_line"] = new(null, "M6 2h9l5 5v15H6zM14 2v5h5M8 13h8M8 17h8"),
        ["bulb_line"] = new(null, "M9 18h6M10 21h4M12 3a6 6 0 0 0-4 10.5c.7.7 1 1.5 1 2.5h6c0-1 .3-1.8 1-2.5A6 6 0 0 0 12 3z"),
        ["warn_line"] = new(Circle(12, 17, 0.9), "M12 3L2 20.5h20L12 3zM12 10v4"),
        // new in v2: replace the emoji of the drop zones
        ["book_line"] = new(null, "M12 6C10 4.5 7 4 3 4v14c4 0 7 .5 9 2 2-1.5 5-2 9-2V4c-4 0-7 .5-9 2zM12 6v14"),
        ["clipboard_line"] = new(null, "M8 4H5v17h14V4h-3M8 2.5h8v4H8zM8.5 11h7M8.5 14.5h7M8.5 18h4"),
        // one for each function, showing what it does, and the parts of the window
        ["merge_line"] = new(null, "M4 4h6v5H4zM4 15h6v5H4zM10 6.5h4v11h-4M14 12h6M17 9l3 3-3 3"),
        ["convert_line"] = new(null, "M4 8h14M15 5l3 3-3 3M20 16H6M9 13l-3 3 3 3"),
        ["fix_line"] = new(null, "M4 6h16M4 11h9M4 16h6M13 17l2.5 2.5L20.5 14"),
        ["bulk_line"] = new(null, "M8 4h12v12M4 8h12v12H4zM7 14l2.2 2.2L13 12"),
        ["rename_line"] = new(null, "M4 7h9M4 12h6M4 17h5M13 19l1-3.5L20 9.5l2.5 2.5-6 6z"),
        ["help_line"] = new(Circle(12, 16.8, 0.9), Circle(12, 12, 9) + "M9.5 9.5a2.5 2.5 0 1 1 3.5 2.3c-.7.4-1 .8-1 1.7"),
        ["log_line"] = new(null, "M4 5h16v14H4zM7.5 9.5l2.5 2.5-2.5 2.5M12.5 14.5h4"),
        ["menu"] = new(null, "M4 7h16M4 12h16M4 17h16"),
        ["plus"] = new(null, "M12 5v14M5 12h14"),
        ["trash_line"] = new(null, "M5 7h14M9 7V4h6v3M7 7l1 13h8l1-13"),
        ["up_line"] = new(null, "M12 19V5M6.5 10.5L12 5l5.5 5.5"),
        ["down_line"] = new(null, "M12 5v14M6.5 13.5L12 19l5.5-5.5"),
        ["chevron_up"] = new(null, "M7 14.5l5-5 5 5"),
        ["chevron_down"] = new(null, "M7 9.5l5 5 5-5"),
        ["options_line"] = new(null, "M4 8h8M18 8h2M4 16h2M12 16h8" + Circle(15, 8, 3) + Circle(9, 16, 3)),
        ["search_line"] = new(null, Circle(10.5, 10.5, 6) + "M15 15l5 5"),
        ["copy_line"] = new(null, "M9 9h11v11H9zM5.5 15H4V4h11v1.5"),
        ["save_line"] = new(null, "M4 4h12.5L20 7.5V20H4zM8 4v5h7V4M7.5 20v-6h9v6"),
        ["close_line"] = new(null, "M7 7l10 10M17 7L7 17"),
        ["undo_line"] = new(null, "M8.5 4.5L4 9l4.5 4.5M4 9h10.5a5 5 0 0 1 0 10H9"),
        ["add_file_line"] = new(null, "M13 3H6v18h12V8zM13 3v5h5M12 11.5v6M9 14.5h6"),
        ["check_line"] = new(null, "M5.5 12.5l4.5 4.5 8.5-9.5"),
        ["flow_line"] = new(null, "M4 4h7v5H4zM13 15h7v5h-7zM7.5 9v5.5a3 3 0 0 0 3 3H13"),
        ["shield_line"] = new(null, "M12 3l7 2.8v5.4c0 4.3-2.9 7.7-7 9.8-4.1-2.1-7-5.5-7-9.8V5.8zM9 12l2.2 2.2 4-4.4"),
        ["next_line"] = new(null, "M4 5v5a4 4 0 0 0 4 4h12M15.5 9.5L20 14l-4.5 4.5"),
        // dialog symbols
        ["info"] = new(Circle(12, 7.4, 1.6), "M12 11v6"),
        ["warn"] = new(Circle(12, 16.8, 1.6), "M12 7v6"),
        ["error"] = new(null, "M8.4 8.4l7.2 7.2M15.6 8.4l-7.2 7.2"),
        ["question"] = new(Circle(12, 18.2, 1.5), "M8.6 9.4a3.4 3.4 0 1 1 4.9 3C12.4 13 12 13.5 12 14.3"),
    };

    protected override void OnRender(DrawingContext dc)
    {
        if (!Shapes.TryGetValue(Kind ?? "", out var shape)) return;
        double scale = Math.Min(ActualWidth, ActualHeight) / 24;
        dc.PushTransform(new ScaleTransform(scale, scale));
        if (shape.FillPath != null) dc.DrawGeometry(Foreground, null, shape.FillPath);
        if (shape.LinePath != null)
        {
            double width = Kind is "info" or "warn" or "error" or "question" ? 2.6 : 1.5;
            dc.DrawGeometry(null, new Pen(Foreground, width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }, shape.LinePath);
        }
        dc.Pop();
    }
}
