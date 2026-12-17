using System.Windows.Controls;

namespace FileNexus.App;

/// <summary>The correction options as a row of chips, which leaves the width to the texts below.</summary>
public partial class FixChips : UserControl
{
    public FixChips()
    {
        InitializeComponent();
        Settings = new(Join, Space, Collapse, BlankCount, Split, SplitLength, Preset, LanguageBox);
    }

    public FixSettings Settings { get; }

    /// <summary>Puts the two boxes somewhere else, so that the chips have the whole line.</summary>
    public void MoveChoicesTo(Panel panel)
    {
        (Choices.Parent as Panel)?.Children.Remove(Choices);
        Choices.Margin = new(0, 0, 8, 0);
        panel.Children.Insert(1, Choices);
    }

    /// <param name="t">Looks up a text for the screen.</param>
    public void Retranslate(Func<string, string> t)
    {
        Settings.Retranslate(t);
        (Preset.ToolTip, LanguageBox.ToolTip) = (t("Preset"), t("Merge Mode"));
        SplitUnit.Text = t("chars");
        BlankUnit.Text = t("lines");
    }
}
