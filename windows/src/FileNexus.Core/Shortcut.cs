namespace FileNexus.Core;

/// <summary>
/// A key combination, written as in v1.x settings ("Ctrl+Shift+A").
/// The key is a letter, a digit, F1–F24, PgUp, PgDown or one of - = [ ] \ ; ' , . / `
/// </summary>
public sealed record Shortcut(bool Ctrl, bool Shift, bool Alt, string Key)
{
    private const string Marks = "-=[]\\;',./`";
    /// <summary>With Shift, v1.x saved the character typed by the key instead of the key.</summary>
    private const string Shifted = "!@#$%^&*()_+{}|:\"<>?~", Unshifted = "1234567890-=[]\\;',./`";
    /// <summary>Copy, paste, undo, search …</summary>
    private const string TakenWithCtrl = "ACFVXYZ";

    public static string Default(int tab) => $"Ctrl+{tab + 1}";

    public override string ToString() => (Ctrl ? "Ctrl+" : "") + (Shift ? "Shift+" : "") + (Alt ? "Alt+" : "") + Key;

    public static Shortcut? Parse(string text)
    {
        bool ctrl = false, shift = false, alt = false;
        while (text.IndexOf('+') is > 0 and var plus)
        {
            switch (text[..plus].Trim().ToLowerInvariant())
            {
                case "ctrl": ctrl = true; break;
                case "shift": shift = true; break;
                case "alt": alt = true; break;
                default: return null;
            }
            text = text[(plus + 1)..];
        }
        var key = text.Trim();
        if (key.Length == 1)
        {
            if (shift && Shifted.IndexOf(key[0]) is >= 0 and var i) key = Unshifted[i].ToString();
            key = key.ToUpperInvariant();
        }
        return IsKey(key) ? new Shortcut(ctrl, shift, alt, key) : null;
    }

    private static bool IsKey(string key) => key.Length == 1
        ? char.IsAsciiLetterUpper(key[0]) || char.IsAsciiDigit(key[0]) || Marks.Contains(key[0])
        : key is "PgUp" or "PgDown" || IsFunctionKey(key);

    private static bool IsFunctionKey(string key) => key.Length > 1 && key[0] == 'F' && int.TryParse(key[1..], out var n) && n is >= 1 and <= 24;

    /// <summary>False when the keys type text or already do something else.</summary>
    public bool IsUsable =>
        !(Ctrl && !Shift && !Alt && TakenWithCtrl.Contains(Key)) && !(Alt && Key == "F4") && (Ctrl || Alt || IsFunctionKey(Key));

    /// <summary>The shortcut of every tab. Unusable entries get the default, repeated ones become empty.</summary>
    public static string[] Clean(IEnumerable<string> saved)
    {
        var all = saved.Select((s, i) => s.Length == 0 ? "" : Parse(s) is { IsUsable: true } ok ? ok.ToString() : Default(i)).ToArray();
        for (int i = 1; i < all.Length; i++)
            if (Array.IndexOf(all, all[i]) < i) all[i] = "";
        return all;
    }

    /// <summary>Gives a tab a shortcut. A tab that already had it gets the old one in exchange.</summary>
    public static void Assign(string[] all, int tab, string shortcut)
    {
        var other = Array.IndexOf(all, shortcut);
        if (other >= 0) all[other] = all[tab];
        all[tab] = shortcut;
    }
}
