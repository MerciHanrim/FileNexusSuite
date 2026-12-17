using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace FileNexus.App;

/// <summary>Message window in the look of the app.</summary>
public static partial class MessageDialog
{
    /// <param name="kind">info, warn, error or question.</param>
    /// <param name="message">May contain &lt;b&gt;, &lt;code&gt; and &lt;br&gt; when <paramref name="rich"/> is set.</param>
    /// <param name="other">Label of a second button. Without it there is only OK.</param>
    /// <param name="danger">Paints the second button red.</param>
    /// <returns>True for the main button, false for the second one, null when the window was closed.</returns>
    public static bool? Show(Window? owner, string kind, string title, string message, string? main = null, string? other = null, bool rich = false, bool danger = false)
    {
        bool? result = null;
        if (owner is MainWindow { IsVisible: false, IsLoaded: true } hidden) hidden.ShowAgain();   // closed to the notification area
        var dialog = new Window
        {
            Title = Loc.Plain(title), Owner = owner, SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = owner == null,
            WindowStartupLocation = owner == null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner,
            MinWidth = 380, MaxWidth = 620, MaxHeight = 620, Style = (Style)Application.Current.FindResource("AppWindow"),
        };
        dialog.SetResourceReference(Control.BackgroundProperty, "Surface");
        App.ApplyLanguageTo(dialog);
        dialog.SourceInitialized += (_, _) => Themes.PaintTitleBar(dialog);

        var text = new TextBlock { TextWrapping = TextWrapping.Wrap, LineHeight = 20 };
        if (rich) AddRich(text.Inlines, message); else text.Text = message;

        var icon = new Icon { Kind = kind, Width = 26, Height = 26 };
        icon.SetResourceReference(Icon.ForegroundProperty, "Muted");
        var badge = new Border
        {
            Width = 42, Height = 42, CornerRadius = new CornerRadius(21), BorderThickness = new Thickness(1), Child = icon,
            VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 0, 16, 0),
        };
        badge.SetResourceReference(Border.BackgroundProperty, "Srf2");
        badge.SetResourceReference(Border.BorderBrushProperty, "BtnBorderH");

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        void Add(string label, bool value)
        {
            var b = new Button { Content = label, MinWidth = 96, Margin = new Thickness(10, 0, 0, 0), IsDefault = value };
            if (value)
            {
                b.Style = (Style)Application.Current.FindResource("Primary");
                b.Loaded += (_, _) => b.Focus();
            }
            else if (danger) b.Style = (Style)Application.Current.FindResource("Danger");
            b.Click += (_, _) => { result = value; dialog.Close(); };
            buttons.Children.Add(b);
        }
        if (other != null) Add(other, false);
        Add(main ?? Loc.Tr("FileNexusSuite", "OK"), true);

        var line = new Border { Height = 1, Margin = new Thickness(0, 18, 0, 16) };
        line.SetResourceReference(Border.BackgroundProperty, "Border");

        var body = new DockPanel();
        DockPanel.SetDock(badge, Dock.Left);
        body.Children.Add(badge);
        body.Children.Add(new ScrollViewer { Content = text, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalAlignment = VerticalAlignment.Center, Focusable = false });

        var root = new DockPanel { Margin = new Thickness(26, 22, 26, 20) };
        DockPanel.SetDock(buttons, Dock.Bottom);
        DockPanel.SetDock(line, Dock.Bottom);
        root.Children.Add(buttons);
        root.Children.Add(line);
        root.Children.Add(body);
        dialog.Content = root;
        dialog.PreviewKeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Escape) dialog.Close(); };
        dialog.ShowDialog();
        return result;
    }

    public static bool Ask(Window? owner, string title, string message, bool rich = false) =>
        Show(owner, "question", title, message, Loc.Tr("FileNexusSuite", "Yes"), Loc.Tr("FileNexusSuite", "No"), rich) == true;

    /// <summary>Fills a text block with text that contains &lt;b&gt;, &lt;code&gt; and &lt;br&gt;.</summary>
    public static void SetRich(TextBlock block, string html)
    {
        block.Inlines.Clear();
        AddRich(block.Inlines, html);
    }

    private static void AddRich(InlineCollection inlines, string html)
    {
        bool bold = false, code = false;
        foreach (var part in Tags().Split(html.Replace("\n", "<br>")))
            switch (part)
            {
                case "": break;
                case "<br>": inlines.Add(new LineBreak()); break;
                case "<b>" or "</b>": bold = part == "<b>"; break;
                case "<code>" or "</code>": code = part == "<code>"; break;
                default:
                    var run = new Run(part);
                    if (bold) run.FontWeight = FontWeights.Bold;
                    if (code) run.FontFamily = new FontFamily("Consolas, Malgun Gothic");
                    inlines.Add(run);
                    break;
            }
    }

    [GeneratedRegex("(</?(?:b|br|code)>)")] private static partial Regex Tags();
}
