using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Glyph = FileNexus.App.Icon;

namespace FileNexus.App;

/// <summary>The help: one page per tab, plus shortcuts and the files the program creates.</summary>
public sealed class HelpWindow : Window
{
    public HelpWindow()
    {
        Style = (Style)FindResource("AppWindow");
        (Width, Height, MinWidth, MinHeight) = (880, Math.Min(700, SystemParameters.WorkArea.Height), 620, 420);
        (ShowInTaskbar, WindowStartupLocation) = (false, WindowStartupLocation.CenterOwner);
        Title = Loc.Plain(T("💡  Help — File Nexus Suite v%1", App.Version));
        App.ApplyLanguageTo(this);
        SourceInitialized += (_, _) => Themes.PaintTitleBar(this);
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };

        var pages = new TabControl { Style = (Style)FindResource("SideTabs") };
        pages.Items.Add(Page("info_line", T("About"), About(i => pages.SelectedIndex = i)));
        foreach (var s in HelpContent.Sections) pages.Items.Add(Page(s.Icon, T(s.Title), Section(s)));
        Content = pages;
    }

    private static string T(string source, params object[] args) => InPlace(Loc.Tr("HelpDialog", source, args));

    /// <summary>The texts name the folder of the portable version; the installed one has it somewhere else.</summary>
    private static string InPlace(string text) => AppConfig.Installed ? text.Replace("Output/", AppConfig.DefaultOutputDir) : text;

    private TabItem Page(string icon, string title, UIElement content)
    {
        var page = new TabItem { Header = title, Content = new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }, Style = (Style)FindResource("SideTab") };
        Glyph.SetKind(page, icon);
        return page;
    }

    // ── Building blocks ──────────────────────────────────────────

    private static TextBlock Text(string html, double size = 13, string color = "Text", double top = 0, bool bold = false)
    {
        var t = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = size, LineHeight = Math.Round(size * 1.6), Margin = new Thickness(0, top, 0, 0) };
        if (bold) t.FontWeight = FontWeights.Bold;
        t.SetResourceReference(TextBlock.ForegroundProperty, color);
        MessageDialog.SetRich(t, html);
        return t;
    }

    private static Border Box(UIElement content, string background, string? border)
    {
        var b = new Border
        {
            Child = content, CornerRadius = new CornerRadius(8), Padding = new Thickness(14, 10, 14, 11), Margin = new Thickness(0, 0, 0, 10), BorderThickness = new Thickness(border == null ? 0 : 1),
        };
        b.SetResourceReference(Border.BackgroundProperty, background);
        if (border != null) b.SetResourceReference(Border.BorderBrushProperty, border);
        return b;
    }

    /// <summary>An icon or number in front of a text.</summary>
    private static DockPanel Lead(FrameworkElement mark, UIElement text)
    {
        mark.VerticalAlignment = VerticalAlignment.Top;
        DockPanel.SetDock(mark, Dock.Left);
        return new DockPanel { Children = { mark, text } };
    }

    private static Border Remark(string icon, string html, string background, string color)
    {
        var mark = new Glyph { Kind = icon, Width = 18, Height = 18, Margin = new Thickness(0, 1, 10, 0) };
        mark.SetResourceReference(Glyph.ForegroundProperty, color);
        return Box(Lead(mark, Text(html)), background, null);
    }

    /// <summary>The first page: what the program is, and the way to the page of each function.</summary>
    private static StackPanel About(Action<int> open)
    {
        var picture = new Image { Source = new BitmapImage(new Uri("pack://application:,,,/FileNexusSuite;component/Assets/app.ico")), Width = 52, Height = 52, Margin = new Thickness(0, 0, 16, 0) };
        RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.HighQuality);
        var page = new StackPanel { Margin = new Thickness(28, 26, 28, 24) };
        page.Children.Add(Lead(picture, new StackPanel { Children = { Text("File Nexus Suite", 19, bold: true), Text($"v{App.Version} · {App.Copyright}", 12, "Muted", top: 2) } }));
        page.Children.Add(Text(T(HelpContent.Intro), top: 18));
        var list = new StackPanel { Margin = new Thickness(0, 18, 0, 0) };
        for (int i = 0; i < HelpContent.Sections.Length && i < 7; i++)
        {
            int number = i + 1;
            var (name, about) = (T(HelpContent.Sections[i].Title), MainWindow.About(HelpContent.Sections[i].Title));
            var title = new TextBlock { Text = name, Width = 124, FontWeight = FontWeights.SemiBold };
            title.SetResourceReference(TextBlock.ForegroundProperty, "Text");
            var b = new Button { Style = (Style)Application.Current.FindResource("NavButton"), Height = 44, Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { title, new TextBlock { Text = about } } } };
            System.Windows.Automation.AutomationProperties.SetName(b, $"{name}, {about}");
            Glyph.SetKind(b, HelpContent.Sections[i].Icon);
            b.Click += (_, _) => open(number);
            list.Children.Add(b);
        }
        var box = Box(list, "Surface", "Border");
        (box.Padding, box.Margin) = (new Thickness(6), new Thickness(0, 18, 0, 0));
        list.Margin = default;
        page.Children.Add(box);
        return page;
    }

    private static StackPanel Section(HelpSection s)
    {
        var page = new StackPanel { Margin = new Thickness(28, 24, 28, 18) };
        page.Children.Add(Text(T(s.Title), 18, bold: true));
        if (s.Subtitle.Length > 0) page.Children.Add(Text(T(s.Subtitle), color: "Accent", top: 2));
        var intro = Text(T(s.Text), color: "Muted");
        intro.Margin = new Thickness(0, 8, 0, 18);
        page.Children.Add(intro);
        int step = 0;
        foreach (var item in s.Items) page.Children.Add(item.Kind == "step" ? Step(++step, T(item.Text)) : Other(item));
        return page;
    }

    /// <summary>"Title — text" becomes two lines behind a number.</summary>
    private static DockPanel Step(int number, string text)
    {
        var digit = new TextBlock { Text = number.ToString(), FontSize = 12, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        digit.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
        var mark = new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Child = digit, Margin = new Thickness(0, 0, 12, 0) };
        mark.SetResourceReference(Border.BackgroundProperty, "AccentSoft");
        var body = new StackPanel();
        if (text.IndexOf('—') is > 0 and var dash)
        {
            body.Children.Add(Text(text[..dash].TrimEnd(), top: 1));
            text = text[(dash + 1)..].TrimStart();
        }
        body.Children.Add(Text(text, top: body.Children.Count == 0 ? 1 : 0));
        var row = Lead(mark, body);
        row.Margin = new Thickness(0, 0, 0, 12);
        return row;
    }

    private static UIElement Other(HelpItem item)
    {
        switch (item.Kind)
        {
            case "formats":
                var formats = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
                foreach (var f in item.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries)) formats.Children.Add(Chip(f));
                return formats;
            case "divider":
                var line = new Border { Height = 1, Margin = new Thickness(0, 6, 0, 16) };
                line.SetResourceReference(Border.BackgroundProperty, "Border");
                return line;
            case "feature":
                return Box(new StackPanel { Children = { Text(Loc.Plain(T(item.Text)), color: "Accent", bold: true), Text(T(item.More), top: 3) } }, "Surface", "Border");
            case "example":
                return Box(new WrapPanel { Children = { Text(T(item.Text), color: "Muted"), Text("   →   ", color: "Muted"), Text(T(item.More), color: "Accent") } }, "Srf2", null);
            case "shortcut":
                // a number stands for a tab, whose keys can be changed in the settings
                var keys = int.TryParse(item.More, out var tab) ? AppConfig.Shortcuts[tab - 1] : T(item.More);
                if (keys.Length == 0) keys = Loc.Tr("_KeyCaptureButton", "None");
                var label = Text(T(item.Text), top: 2);
                var row = Lead(new Border { Width = 190, Child = Chip(keys) }, label);
                row.Margin = new Thickness(0, 0, 0, 4);
                return row;
            case "warn": return Remark("warn_line", T(item.Text), "WarnSoft", "Warn");
            case "note": return Remark("info_line", T(item.Text), "NoteSoft", "Note");
            case "info": return Remark("info_line", T(item.Text), "Srf2", "Muted");
            default: return Remark("bulb_line", T(item.Text), "AccentTint", "Accent");
        }
    }

    private static Border Chip(string text)
    {
        var t = Text(text, 12, bold: true);
        t.TextWrapping = TextWrapping.NoWrap;
        var b = new Border { Child = t, CornerRadius = new CornerRadius(5), BorderThickness = new Thickness(1), Padding = new Thickness(9, 2, 9, 3), Margin = new Thickness(0, 0, 6, 6), HorizontalAlignment = HorizontalAlignment.Left };
        b.SetResourceReference(Border.BackgroundProperty, "Surface");
        b.SetResourceReference(Border.BorderBrushProperty, "BtnBorderH");
        return b;
    }
}
