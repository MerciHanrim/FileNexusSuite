using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace FileNexus.App;

/// <summary>The light and the dark palette, published as brush resources that the styles refer to.</summary>
public static partial class Themes
{
    private static readonly string[] Keys =
    [
        "Bg", "Surface", "Srf2", "Border", "Accent", "AccentHover", "Text", "Muted",
        "BtnHover", "BtnBorderH", "BtnPressed", "Disabled", "ScrollbarH", "InputH", "OnAccent",
    ];

    private static readonly Dictionary<string, string> Palettes = new()
    {
        ["light"] = "F8F8F9 FFFFFF F1F2F4 E2E4E8 2F5FD0 264FB2 1D1F23 5A5F67 EEF0F2 C9CDD3 E4E6EA ADB2B9 BCC0C7 B6BBC2 FFFFFF",
        ["dark"] = "18191B 222326 2A2C2F 393B40 84A6F5 9DB9F8 E9EAED A9ADB4 2E3034 55585F 3A3C41 6B6F76 55585F 6A6D74 15171B",
    };

    /// <summary>Setting value and English name, in the order shown to the user.</summary>
    public static readonly (string Key, string Name)[] All =
    [
        ("auto", "Auto (Default)"), ("light", "White"), ("dark", "Dark"),
    ];

    public static string Current { get; private set; } = "auto";

    public static void Apply(string name)
    {
        Current = All.Any(t => t.Key == name) ? name : "auto";
        var colors = Palettes[Current == "auto" ? SystemTheme() : Current].Split(' ');
        var res = Application.Current.Resources;
        void Put(string key, System.Windows.Media.Color c) { var b = new SolidColorBrush(c); b.Freeze(); res[key] = b; }
        for (int i = 0; i < Keys.Length; i++) Put(Keys[i], Parse(colors[i]));
        var accent = Parse(colors[4]);
        // letters in the accent colour on a ground that is tinted with it
        Put("AccentText", Parse(Parse(colors[0]).R < 128 ? "9DB9F8" : "234DAE"));
        // line numbers: there when looked for, quieter than the text
        Put("Faint", Parse(Parse(colors[0]).R < 128 ? "868A91" : "7B8089"));
        Put("AccentSoft", System.Windows.Media.Color.FromArgb(0x2C, accent.R, accent.G, accent.B));
        Put("AccentTint", System.Windows.Media.Color.FromArgb(0x16, accent.R, accent.G, accent.B));
        Put("AccentDisabled", System.Windows.Media.Color.FromArgb(0x66, accent.R, accent.G, accent.B));
        var dark = Parse(colors[0]).R < 128;
        Put("Good", Parse(dark ? "86B789" : "3A6A3F"));
        Put("Caution", Parse(dark ? "DDA45A" : "8C5212"));
        Put("Chosen", Parse(dark ? "44474D" : "FFFFFF"));
        Put("Warn", Parse(dark ? "EF9182" : "A83120"));
        Put("WarnSoft", Parse("22D04030"));
        Put("Note", Parse(dark ? "86A8E8" : "3E68B8"));
        Put("NoteSoft", Parse("1C5080D0"));
        foreach (Window w in Application.Current.Windows) PaintTitleBar(w);
    }

    /// <summary>One colour of a theme, whichever is in use.</summary>
    public static SolidColorBrush Color(string theme, string key) => new(Parse(Palettes[theme].Split(' ')[Array.IndexOf(Keys, key)]));

    /// <summary>Follows Windows when it switches between light and dark.</summary>
    public static void WatchSystem() => SystemEvents.UserPreferenceChanged += (_, e) =>
    {
        if (e.Category == UserPreferenceCategory.General)
            Application.Current?.Dispatcher.BeginInvoke(() => { if (Current == "auto") Apply("auto"); });
    };

    private static string SystemTheme()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("AppsUseLightTheme") is 0 ? "dark" : "light";
    }

    private static System.Windows.Media.Color Parse(string hex) => (System.Windows.Media.Color)ColorConverter.ConvertFromString("#" + hex);

    // ── Title bar ────────────────────────────────────────────────

    [LibraryImport("dwmapi.dll")] private static partial int DwmSetWindowAttribute(nint window, int attribute, in int value, int size);

    /// <summary>Colours the native title bar like the window (Windows 11; only dark/light on Windows 10).</summary>
    public static void PaintTitleBar(Window w)
    {
        var handle = new WindowInteropHelper(w).Handle;
        if (handle == 0) return;
        var bg = ((SolidColorBrush)w.FindResource("Bg")).Color;
        var text = ((SolidColorBrush)w.FindResource("Text")).Color;
        _ = DwmSetWindowAttribute(handle, 20, bg.R < 128 ? 1 : 0, 4);
        _ = DwmSetWindowAttribute(handle, 35, bg.R | bg.G << 8 | bg.B << 16, 4);
        _ = DwmSetWindowAttribute(handle, 36, text.R | text.G << 8 | text.B << 16, 4);
    }
}
