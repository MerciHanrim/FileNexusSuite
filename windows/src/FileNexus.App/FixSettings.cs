using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using FileNexus.Core;

namespace FileNexus.App;

/// <summary>What the correction options of Text Fixer and Bulk Fixer have in common. The two only look different.</summary>
public sealed class FixSettings
{
    private const int General = 0, Novel = 1, Own = 2;
    private readonly CheckBox _join, _space, _collapse, _split;
    private readonly NumberBox _blankCount, _splitLength;
    private readonly Selector _preset, _language;
    private bool _setting;
    private int _lastPreset;
    /// <summary>What the user has put together under "custom", kept while a preset is in use.</summary>
    private Choices? _own;

    private sealed record Choices(bool Join, bool Space, bool Collapse, int BlankCount, bool Split, int SplitLength);

    public FixSettings(CheckBox join, CheckBox space, CheckBox collapse, NumberBox blankCount, CheckBox split, NumberBox splitLength, Selector preset, Selector language)
    {
        (_join, _space, _collapse, _split) = (join, space, collapse, split);
        (_blankCount, _splitLength, _preset, _language) = (blankCount, splitLength, preset, language);
        foreach (var option in new[] { join, space, collapse, split }) option.Click += (_, _) => { if (_preset.SelectedIndex != Own) ShowPreset(); KeepOwn(); Changed?.Invoke(); };
        foreach (var number in new[] { blankCount, splitLength }) number.Changed += () => { if (_setting) return; KeepOwn(); Changed?.Invoke(); };
        preset.SelectionChanged += (_, _) => UsePreset();
        language.SelectionChanged += (_, _) => { if (!_setting) Changed?.Invoke(); };
    }

    /// <summary>The user has changed an option.</summary>
    public event Action? Changed;

    /// <summary>The name of the preset in use, as the list shows it.</summary>
    public string Preset => _preset.SelectedItem as string ?? "";

    public LineFixOptions Value => new(_join.IsChecked == true, _collapse.IsChecked == true, _blankCount.Value, _space.IsChecked == true,
        _split.IsChecked == true, _splitLength.Value, (LanguageMode)Math.Max(0, _language.SelectedIndex));

    /// <param name="t">Looks up a text for the screen.</param>
    public void Retranslate(Func<string, string> t)
    {
        AutomationProperties.SetName(_preset, t("Preset"));
        AutomationProperties.SetName(_language, t("Merge Mode"));
        SetItems(_language, t("Auto"), t("Korean·Other"), t("English"));
        SetItems(_preset, t("General Documents"), t("Book/Novel"), t(Loc.Custom));
        foreach (var (option, source) in new[] { (_join, "Merge lines"), (_space, "Insert blanks"), (_collapse, "Reduce blanks — max"), (_split, "Auto-split — max") })
            Loc.Label(option, t(source));
        _splitLength.Caption = $"{t("Auto-split — max")} {t("chars")}";
        _blankCount.Caption = $"{t("Reduce blanks — max")} {t("lines")}";
    }

    private void SetItems(Selector box, params string[] items)
    {
        _setting = true;
        var selected = Math.Max(0, box.SelectedIndex);
        box.ItemsSource = items;
        box.SelectedIndex = selected;
        _setting = false;
    }

    // ── Preset ───────────────────────────────────────────────────

    private Choices Current
    {
        get => new(_join.IsChecked == true, _space.IsChecked == true, _collapse.IsChecked == true, _blankCount.Value, _split.IsChecked == true, _splitLength.Value);
        set
        {
            (_join.IsChecked, _space.IsChecked, _collapse.IsChecked, _split.IsChecked) = (value.Join, value.Space, value.Collapse, value.Split);
            (_blankCount.Value, _splitLength.Value) = (value.BlankCount, value.SplitLength);
        }
    }

    private void KeepOwn() { if (_preset.SelectedIndex == Own) _own = Current; }

    private void UsePreset()
    {
        if (_setting || _preset.SelectedIndex < 0) return;
        _setting = true;
        if (_preset.SelectedIndex == Own) Current = _own ??= Current;   // the first time, it begins with what is there
        else
        {
            _lastPreset = _preset.SelectedIndex;
            bool novel = _lastPreset == Novel;
            Current = Current with { Join = true, Collapse = true, Space = novel, Split = novel };
        }
        _setting = false;
        Changed?.Invoke();
    }

    /// <summary>Shows the preset that the options amount to.</summary>
    private void ShowPreset()
    {
        _setting = true;
        _preset.SelectedIndex = _join.IsChecked != true || _collapse.IsChecked != true || _space.IsChecked != _split.IsChecked ? Own : _space.IsChecked == true ? Novel : General;
        if (_preset.SelectedIndex != Own) _lastPreset = _preset.SelectedIndex;
        _setting = false;
    }

    // ── Settings (same keys as v1.x, and the custom choices) ─────────────────────────────

    /// <param name="novel">Preset of a fresh installation: book, or general document.</param>
    /// <param name="split">Names of the two settings that v1.x calls differently in each tab.</param>
    public void Load(JsonObject s, bool novel, (string On, string Length) split)
    {
        _setting = true;
        _lastPreset = AppConfig.Get(s, "preset_idx", novel ? Novel : General) == Novel ? Novel : General;
        _language.SelectedIndex = AppConfig.Get(s, "lang_mode_idx", 0) is >= 0 and < 3 and var i ? i : 0;
        _join.IsChecked = AppConfig.Get(s, "do_mid", true);
        _space.IsChecked = AppConfig.Get(s, "do_sep", novel);
        _split.IsChecked = AppConfig.Get(s, split.On, novel);
        _splitLength.Value = AppConfig.Get(s, split.Length, 100);
        _collapse.IsChecked = AppConfig.Get(s, "do_blank", true);
        _blankCount.Value = AppConfig.Get(s, "max_blank", 1);
        var now = Current;
        _own = s["own"] is JsonObject own
            ? new(AppConfig.Get(own, "do_mid", now.Join), AppConfig.Get(own, "do_sep", now.Space), AppConfig.Get(own, "do_blank", now.Collapse),
                AppConfig.Get(own, "max_blank", now.BlankCount), AppConfig.Get(own, "do_split", now.Split), AppConfig.Get(own, "max_split", now.SplitLength))
            : null;
        ShowPreset();
        // the same switches as a preset can still be the user's own choice
        _setting = true;
        if (AppConfig.Get(s, "own_chosen", false)) _preset.SelectedIndex = Own;
        _setting = false;
        KeepOwn();
    }

    public void Save(JsonObject s, (string On, string Length) split)
    {
        s["do_mid"] = _join.IsChecked == true;
        s["do_sep"] = _space.IsChecked == true;
        s[split.On] = _split.IsChecked == true;
        s[split.Length] = _splitLength.Value;
        s["do_blank"] = _collapse.IsChecked == true;
        s["max_blank"] = _blankCount.Value;
        s["lang_mode_idx"] = _language.SelectedIndex;
        s["preset_idx"] = _lastPreset;
        s["own_chosen"] = _preset.SelectedIndex == Own;
        if (_own is { } own)
            s["own"] = new JsonObject
            {
                ["do_mid"] = own.Join, ["do_sep"] = own.Space, ["do_blank"] = own.Collapse, ["max_blank"] = own.BlankCount, ["do_split"] = own.Split, ["max_split"] = own.SplitLength,
            };
    }
}
