using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Shapes;

namespace FileNexus.App;

/// <summary>One step of a workflow: its place in the order, what it does with which options, and the switch that leaves it out.</summary>
public sealed class StepCard : Border
{
    private readonly Ellipse _ground = new();
    private readonly TextBlock _number = new() { FontSize = 12.5, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    private readonly Icon _mark = new() { Width = 15, Height = 15, Visibility = Visibility.Collapsed };
    private readonly TextBlock _title = new() { FontSize = 14, FontWeight = FontWeights.Bold, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock _detail = new() { FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 2) };
    private readonly StackPanel _text = new();

    public StepCard()
    {
        (CornerRadius, BorderThickness, Padding) = (new CornerRadius(10), new Thickness(1), new Thickness(12, 6, 12, 9));
        SetResourceReference(BackgroundProperty, "Surface");
        SetResourceReference(BorderBrushProperty, "Border");
        _detail.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        Switch = new CheckBox { Style = (Style)Application.Current.FindResource("Switch"), Height = 30, Content = _title };
        var badge = new Grid { Width = 26, Height = 26, Margin = new Thickness(0, 3, 11, 0), VerticalAlignment = VerticalAlignment.Top, Children = { _ground, _number, _mark } };
        _text.Children.Add(Switch);
        _text.Children.Add(_detail);
        var row = new DockPanel { Children = { badge, _text } };
        Child = row;
    }

    /// <summary>Turns the step on or off.</summary>
    public CheckBox Switch { get; }
    /// <summary>The link under the name was clicked: the user wants to see the options of the function.</summary>
    public event Action? Opened;

    public string Title
    {
        get => _title.Text;
        set { _title.Text = value; AutomationProperties.SetName(Switch, value); }
    }

    /// <summary>What the step will do, or what it has done, and the link to its options if there is one.</summary>
    public void Describe(string text, string? link)
    {
        _detail.Inlines.Clear();
        _detail.Inlines.Add(new Run(text));
        if (link == null) return;
        var options = new Hyperlink(new Run(link)) { TextDecorations = null, FontWeight = FontWeights.SemiBold };
        options.SetResourceReference(TextElement.ForegroundProperty, "Accent");
        options.Click += (_, _) => Opened?.Invoke();
        _detail.Inlines.Add(new LineBreak());
        _detail.Inlines.Add(options);
    }

    /// <param name="state">"off", "" while waiting, "run", "good" or "bad".</param>
    /// <param name="number">The place among the steps that are on.</param>
    public void Show(string state, int number)
    {
        bool sign = state is "good" or "bad";
        (_number.Visibility, _mark.Visibility) = (sign ? Visibility.Collapsed : Visibility.Visible, sign ? Visibility.Visible : Visibility.Collapsed);
        _number.Text = state == "off" ? "–" : $"{number}";
        _mark.Kind = state == "good" ? "check_line" : "close_line";
        _ground.SetResourceReference(Shape.FillProperty, state switch { "off" => "Srf2", "run" => "Accent", "good" => "Good", "bad" => "Warn", _ => "AccentSoft" });
        _number.SetResourceReference(TextBlock.ForegroundProperty, state switch { "off" => "Muted", "run" => "OnAccent", _ => "AccentText" });
        _mark.SetResourceReference(Icon.ForegroundProperty, "OnAccent");
        SetResourceReference(BackgroundProperty, state == "off" ? "Bg" : "Surface");
        _title.Opacity = _detail.Opacity = state == "off" ? 0.6 : 1;
    }
}
