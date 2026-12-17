using System.Windows.Controls;

namespace FileNexus.App;

/// <summary>The correction options as a column of switches.</summary>
public partial class FixRules : UserControl
{
    public FixRules()
    {
        InitializeComponent();
        Settings = new(Join, Space, Collapse, BlankCount, Split, SplitLength, Preset, LanguageBox);
    }

    public FixSettings Settings { get; }

    /// <param name="t">Looks up a text for the screen.</param>
    public void Retranslate(Func<string, string> t)
    {
        Settings.Retranslate(t);
        PresetTitle.Text = t("Preset");
        LanguageTitle.Text = t("Merge Mode");
        OptionsTitle.Text = Loc.Title(t("// Fix Options"));
        SplitUnit.Text = t("chars");
        BlankUnit.Text = t("lines");
    }
}
