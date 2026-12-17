using System.Text.Json.Nodes;
using System.Windows.Automation;
using System.Windows.Controls;
using FileNexus.Core;

namespace FileNexus.App;

/// <summary>The correction options, shared by Text Fixer and Bulk Fixer.</summary>
public partial class FixOptions : UserControl
{
    private bool _settingItems;

    public FixOptions() => InitializeComponent();

    public LineFixOptions Value => new(Join.IsChecked == true, Collapse.IsChecked == true, BlankCount.Value, Space.IsChecked == true,
        Split.IsChecked == true, SplitLength.Value, (LanguageMode)LanguageBox.SelectedIndex);

    /// <param name="t">Looks up a text for the tab.</param>
    public void Retranslate(Func<string, string> t)
    {
        LanguageLabel.Text = t("Merge Mode");
        SetItems(LanguageBox, t("Auto"), t("Korean·Other"), t("English"));
        PresetLabel.Text = t("Preset");
        SetItems(PresetBox, t("General Documents"), t("Book/Novel"));
        Join.Content = t("Merge lines");
        Space.Content = t("Insert blanks");
        Split.Content = t("Auto-split — max");
        SplitUnit.Text = t("chars");
        Collapse.Content = t("Reduce blanks — max");
        BlankUnit.Text = t("lines");
        SplitLength.Caption = $"{Split.Content} {SplitUnit.Text}";
        BlankCount.Caption = $"{Collapse.Content} {BlankUnit.Text}";
        AutomationProperties.SetName(LanguageBox, LanguageLabel.Text);
        AutomationProperties.SetName(PresetBox, PresetLabel.Text);
    }

    private void SetItems(ComboBox box, params string[] items)
    {
        _settingItems = true;
        var selected = Math.Max(0, box.SelectedIndex);
        box.ItemsSource = items;
        box.SelectedIndex = selected;
        _settingItems = false;
    }

    private void PresetChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_settingItems || PresetBox.SelectedIndex < 0) return;
        Join.IsChecked = Collapse.IsChecked = true;
        Space.IsChecked = Split.IsChecked = PresetBox.SelectedIndex == 1;
    }

    /// <param name="novel">Preset of a fresh installation: book, or general document.</param>
    /// <param name="split">Names of the two settings that v1.x calls differently in each tab.</param>
    public void Load(JsonObject s, bool novel, (string On, string Length) split)
    {
        PresetBox.SelectedIndex = AppConfig.Get(s, "preset_idx", novel ? 1 : 0) == 1 ? 1 : 0;   // the options saved with it follow
        LanguageBox.SelectedIndex = AppConfig.Get(s, "lang_mode_idx", 0) is >= 0 and < 3 and var i ? i : 0;
        Join.IsChecked = AppConfig.Get(s, "do_mid", true);
        Space.IsChecked = AppConfig.Get(s, "do_sep", novel);
        Split.IsChecked = AppConfig.Get(s, split.On, novel);
        SplitLength.Value = AppConfig.Get(s, split.Length, 100);
        Collapse.IsChecked = AppConfig.Get(s, "do_blank", true);
        BlankCount.Value = AppConfig.Get(s, "max_blank", 1);
    }

    public void Save(JsonObject s, (string On, string Length) split)
    {
        s["do_mid"] = Join.IsChecked == true;
        s["do_sep"] = Space.IsChecked == true;
        s[split.On] = Split.IsChecked == true;
        s[split.Length] = SplitLength.Value;
        s["do_blank"] = Collapse.IsChecked == true;
        s["max_blank"] = BlankCount.Value;
        s["lang_mode_idx"] = LanguageBox.SelectedIndex;
        s["preset_idx"] = PresetBox.SelectedIndex;
    }
}
