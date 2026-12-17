using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace FileNexus.App;

/// <summary>The v1.x palettes, published as brush resources that the styles refer to.</summary>
public static partial class Themes
{
    private static readonly string[] Keys =
    [
        "Bg", "Surface", "Srf2", "Border", "Accent", "AccentHover", "Text", "Muted",
        "BtnHover", "BtnBorderH", "BtnPressed", "Disabled", "ScrollbarH", "InputH",
    ];

    private static readonly Dictionary<string, string> Palettes = new()
    {
        ["light"] = "F9F8F6 FFFFFF F3F2EF E5E3DD CC785C B86A4E 1A1A1A 8A8680 F3F2EF C9C5BF ECEAE5 C2BDB7 C2BDB7 C9C5BF",
        ["dark"] = "1A1A1A 242424 2C2C2C 3D3D3D CC785C B86A4E EBEBEB 8A8A8A 2C2C2C 555555 383838 555555 555555 555555",
        ["sakura"] = "FEF5F7 FFFFFF FDF0F3 F2D5DC D4637A C2526A 2C1F26 9E8490 FDE8ED E8B8C5 FAE0E7 CDBABE DFBAC3 E5C0CB",
        ["choco"] = "1E1916 26211D 2D2720 3D3530 B87333 A56628 EDE8E2 8A7D74 2D2720 5C4F46 352E28 5C4F46 5C4F46 5C4F46",
        ["mint"] = "F4F9F1 FFFFFF EBF5EE C5DFC9 5C9E70 4D8A60 1C2E20 7A967E E3F0E6 A8CEB0 D4EAD8 AECAB4 AECAB4 A8CEB0",
        ["ocean"] = "EEF6FF FFFFFF E0EFFC A8CEE8 2878B8 1E68A0 0A1E30 5E8AAA D4E9F8 82B8D8 C0DCF2 8ABDD6 8ABDD6 82B8D8",
        ["sand"] = "FBF5EE FFFFFF F5EDE0 E0C4A0 B86838 A45830 281808 9A7A5A EEE0CC C8A07A E8D0B4 C0A080 C0A080 C8A07A",
        ["honey"] = "FDFAF0 FFFFFF FAF5DC E8D880 C8A030 B48E28 2A2200 8A7A40 F5EEC0 D8C060 EEE0A0 C8B870 C8B870 D8C060",
        ["lavender"] = "F7F5FF FFFFFF EEE9FF D0C4E8 6D4FC2 5C3FAF 1E1535 8876A8 E8E0FF B0A0D8 DDD5F8 B8A8DC B8A8DC B0A0D8",
    };

    /// <summary>Setting value and English name, in the order shown to the user.</summary>
    public static readonly (string Key, string Name)[] All =
    [
        ("auto", "Auto (Default)"), ("light", "White"), ("dark", "Dark"), ("choco", "Antique Bronze"), ("ocean", "Ocean"),
        ("mint", "Mint"), ("sand", "Sand"), ("honey", "Honey"), ("sakura", "Sakura"), ("lavender", "Lavender"),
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
        Put("AccentSoft", System.Windows.Media.Color.FromArgb(0x38, accent.R, accent.G, accent.B));
        Put("AccentTint", System.Windows.Media.Color.FromArgb(0x16, accent.R, accent.G, accent.B));
        Put("AccentDisabled", System.Windows.Media.Color.FromArgb(0x66, accent.R, accent.G, accent.B));
        var dark = Parse(colors[0]).R < 128;
        Put("Warn", Parse(dark ? "E87868" : "B83A28"));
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
