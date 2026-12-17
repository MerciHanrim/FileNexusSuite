using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using FileNexus.Core;

namespace FileNexus.App;

/// <summary>Shows a shortcut. After a click it takes the next usable key combination.</summary>
public sealed class KeyButton : Button
{
    private static readonly Dictionary<Key, string> Marks = new()
    {
        [Key.OemMinus] = "-", [Key.OemPlus] = "=", [Key.OemOpenBrackets] = "[", [Key.OemCloseBrackets] = "]", [Key.OemPipe] = "\\",
        [Key.OemSemicolon] = ";", [Key.OemQuotes] = "'", [Key.OemComma] = ",", [Key.OemPeriod] = ".", [Key.OemQuestion] = "/", [Key.OemTilde] = "`",
        [Key.PageUp] = "PgUp", [Key.PageDown] = "PgDown",
    };

    private string _shortcut = "", _action = "";

    public bool Waiting { get; private set; }
    public event Action<string>? Chosen;

    public KeyButton() => InputMethod.SetIsInputMethodEnabled(this, false);   // otherwise Korean input swallows the letters

    public void Show(string shortcut, string action)
    {
        (_shortcut, _action) = (shortcut, action);
        Wait(false);
    }

    private static string T(string source) => Loc.Tr("_KeyCaptureButton", source);

    private void Wait(bool on)
    {
        Waiting = on;
        Content = on ? T("Press a key…") : _shortcut.Length > 0 ? _shortcut : T("None");
        SetResourceReference(BorderBrushProperty, on ? "Accent" : "BtnBorderH");
        SetResourceReference(ForegroundProperty, on ? "Accent" : "Text");
        AutomationProperties.SetName(this, $"{_action}: {Content}");
    }

    protected override void OnClick()
    {
        base.OnClick();
        Focus();
        Wait(!Waiting);
    }

    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);
        if (Waiting) Wait(false);
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (!Waiting) return;
        e.Handled = true;
        var key = e.Key switch { Key.System => e.SystemKey, Key.ImeProcessed => e.ImeProcessedKey, var k => k };
        if (key == Key.Escape) { Wait(false); return; }
        if (Pressed(key, Keyboard.Modifiers) is not { IsUsable: true } shortcut) return;
        Wait(false);
        Chosen?.Invoke(shortcut.ToString());
    }

    public static Shortcut? Pressed(Key key, ModifierKeys with)
    {
        var name = Marks.TryGetValue(key, out var mark) ? mark : key is >= Key.D0 and <= Key.D9 ? (key - Key.D0).ToString() : key.ToString();
        return with.HasFlag(ModifierKeys.Windows) ? null
            : Shortcut.Parse(new Shortcut(with.HasFlag(ModifierKeys.Control), with.HasFlag(ModifierKeys.Shift), with.HasFlag(ModifierKeys.Alt), name).ToString());
    }

    public static KeyBinding Binding(Shortcut s, ICommand command)
    {
        var key = Marks.FirstOrDefault(m => m.Value == s.Key).Key;
        if (key == Key.None) key = Enum.Parse<Key>(char.IsAsciiDigit(s.Key[0]) ? "D" + s.Key : s.Key);
        return new KeyBinding
        {
            Command = command, Key = key,
            Modifiers = (s.Ctrl ? ModifierKeys.Control : 0) | (s.Shift ? ModifierKeys.Shift : 0) | (s.Alt ? ModifierKeys.Alt : 0),
        };
    }
}
