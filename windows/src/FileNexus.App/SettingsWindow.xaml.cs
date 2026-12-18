using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using FileNexus.Core;

namespace FileNexus.App;

/// <summary>Theme, language, output folder, shortcuts, and a page about the program with its licenses. Every change takes effect at once.</summary>
public partial class SettingsWindow : Window
{
    private static readonly (string Name, string Icon)[] Functions =
        [("Text Merger", "merge_line"), ("Text Converter", "convert_line"), ("Tag Editor", "tag_line"), ("Batch Renamer", "rename_line"), ("Text Fixer", "fix_line"), ("Bulk Fixer", "bulk_line"), ("Workflow", "flow_line")];

    private readonly string[] _keys = AppConfig.Shortcuts;
    private readonly KeyButton[] _keyButtons = new KeyButton[Functions.Length];
    private readonly Button[] _keyDefaults = new Button[Functions.Length];

    public SettingsWindow()
    {
        InitializeComponent();
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        SourceInitialized += (_, _) => Themes.PaintTitleBar(this);
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape && !_keyButtons.Any(b => b.Waiting)) Close(); };
        Closing += (_, _) => UseFolder(Folder.Text);
        foreach (var (key, name) in Themes.All)
        {
            var card = new RadioButton { GroupName = "theme", Style = (Style)FindResource("ThemeCard"), Content = Picture(key), Tag = name, IsChecked = key == Themes.Current };
            card.Checked += (_, _) => { if (Themes.Current != key) Themes.Apply(key); };
            Cards.Children.Add(card);
        }
        LanguageBox.ItemsSource = Loc.Languages.Select(l => l.Name).ToList();
        LanguageBox.SelectedIndex = Array.FindIndex(Loc.Languages, l => l.Code == Loc.Language);
        LanguageBox.SelectionChanged += (_, _) =>
        {
            var code = Loc.Languages[LanguageBox.SelectedIndex].Code;
            if (code == Loc.Language) return;
            Loc.Use(code);
            Log.Write($"Language changed: {code}");
            Retranslate();
        };
        for (int i = 0; i < Functions.Length; i++) AddKeyRow(i);
        TrayBox.IsChecked = AppConfig.InTray;
        BesideBox.IsChecked = AppConfig.BesideSource;
        ShowFolder();
        LicenseList.Fill(Licenses);
        Retranslate();
    }

    private static string T(string source, params object[] args) => Loc.Tr("SettingsDialog", source, args);

    private void Retranslate()
    {
        App.ApplyLanguageTo(this);
        Title = T("Settings");
        GeneralPage.Header = T("General");
        KeysPage.Header = T("Shortcuts");
        LicensePage.Header = T(Loc.About);
        LicenseTitle.Text = T("License");
        AboutVersion.Text = $"{T(Loc.VersionIs, App.Version)} · {App.Copyright}";
        AboutLocal.Text = T(Loc.OnThisPc);
        AboutNew.Content = T(Loc.NewVersion);
        AboutLog.Content = T(Loc.Changelog);
        AboutBrowser.Text = T(Loc.InBrowser);
        BesideBox.Content = T(Loc.BesideKeep);
        BesideNote.Text = T(Loc.BesideNote);
        ThemeTitle.Text = T("Theme");
        foreach (RadioButton card in Cards.Children)
        {
            var label = (TextBlock)((Panel)card.Content).Children[1];
            label.Text = Loc.Tr("FileNexusSuite", (string)card.Tag);
            AutomationProperties.SetName(card, label.Text);
        }
        LanguageTitle.Text = T("Language");
        FolderTitle.Text = T("Output Folder");
        AutomationProperties.SetName(LanguageBox, T("Language"));
        Folder.SetLabels(T("Output Folder"), AppConfig.DefaultOutputDir);
        FolderNote.Text = T(Loc.FolderUse);
        TrayTitle.Text = T(Loc.TrayTitle);
        TrayBox.Content = T(Loc.TrayKeep);
        TrayNote.Text = T(Loc.TrayNote);
        KeysTitle.Text = T("Keyboard Shortcuts");
        KeysNote.Text = T("Click a button then press the desired key. Press ESC to cancel.");
        KeysRule.Text = T(Loc.KeyRule);
        KeysReset.Content = T("Reset All Shortcuts");
        for (int i = 0; i < Functions.Length; i++)
        {
            _keyDefaults[i].Content = T("Default");
            AutomationProperties.SetName(_keyDefaults[i], $"{T("Default")}: {Functions[i].Name}");
        }
        ShowKeys();
        LicenseList.Retranslate(Licenses);
    }

    // ── Themes ───────────────────────────────────────────────────

    /// <summary>A small drawing of the window in the colours of a theme, with its name below.</summary>
    private static StackPanel Picture(string theme)
    {
        static Border Box(Brush fill, double left, double top, double width, double height, Brush? line = null) => new()
        {
            Background = fill, BorderBrush = line, BorderThickness = new Thickness(line == null ? 0 : 1), CornerRadius = new CornerRadius(3), Width = width, Height = height,
            Margin = new Thickness(left, top, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
        };
        static Grid Screen(string palette)
        {
            Brush C(string name) => Themes.Color(palette, name);
            return new Grid
            {
                Width = 122, Height = 74, Background = C("Bg"),
                Children =
                {
                    Box(C("Accent"), 10, 10, 36, 6), Box(C("Surface"), 10, 24, 102, 40, C("Border")),
                    Box(C("Text"), 18, 32, 62, 4), Box(C("Muted"), 18, 41, 46, 4), Box(C("Accent"), 82, 50, 22, 8),
                },
            };
        }
        // follows Windows: half light, half dark
        var picture = Screen(theme == "auto" ? "light" : theme);
        if (theme == "auto")
        {
            var dark = Screen("dark");
            dark.Clip = new RectangleGeometry(new Rect(61, 0, 61, 74));
            picture.Children.Add(dark);
        }
        picture.Clip = new RectangleGeometry(new Rect(0, 0, 122, 74), 6, 6);
        return new StackPanel { Children = { picture, new TextBlock { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 7, 0, 1) } } };
    }

    // ── Output folder ────────────────────────────────────────────

    private void ShowFolder()
    {
        Folder.Text = AppConfig.OutputDir;
        FolderError.Text = "";
    }

    /// <summary>Takes a folder over when it can be created; otherwise the old one stays in use.</summary>
    private void UseFolder(string folder)
    {
        folder = folder.Trim().Trim('"');
        if (folder == AppConfig.OutputDir) { ShowFolder(); return; }
        try
        {
            if (folder.Length > 0)
            {
                if (!Path.IsPathFullyQualified(folder)) throw new ArgumentException("not a full path");
                folder = Directory.CreateDirectory(folder).FullName;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            FolderError.Text = T(Loc.BadFolder, AppConfig.OutputDir);
            return;
        }
        AppConfig.OutputDir = folder;
        Log.Write($"Output folder changed: {AppConfig.OutputDir}");
        ShowFolder();
    }

    /// <summary>A folder picked in the dialog counts at once, a typed one when the field is left.</summary>
    private void FolderChosen() { if (IsLoaded && !Folder.IsKeyboardFocusWithin && Folder.Text.Length > 0) UseFolder(Folder.Text); }
    private void FolderTyped(object sender, KeyboardFocusChangedEventArgs e) { if (!Folder.IsKeyboardFocusWithin) UseFolder(Folder.Text); }
    private void FolderKey(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) UseFolder(Folder.Text); }

    private void TrayClick(object sender, RoutedEventArgs e) => AppConfig.InTray = TrayBox.IsChecked == true;

    private void BesideClick(object sender, RoutedEventArgs e)
    {
        AppConfig.BesideSource = BesideBox.IsChecked == true;
        Log.Write($"Save next to the original: {AppConfig.BesideSource}");
    }

    // ── About ────────────────────────────────────────────────────

    private const string Site = "https://github.com/MerciHanrim/FileNexusSuite";

    /// <summary>The program itself never goes online: these pages open in the browser.</summary>
    private static void Browse(string address) => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(address) { UseShellExecute = true });

    private void OpenSite(object sender, RoutedEventArgs e) => Browse(Site);
    private void OpenReleases(object sender, RoutedEventArgs e) => Browse(Site + "/releases/latest");
    private void OpenChangelog(object sender, RoutedEventArgs e) => Browse($"{Site}/blob/main/windows/{(Loc.Language == "ko" ? "CHANGELOG_KO" : "CHANGELOG")}.md");

    // ── Shortcuts ────────────────────────────────────────────────

    private void AddKeyRow(int tab)
    {
        _keyButtons[tab] = new KeyButton { Width = 170, Height = 34, BorderThickness = new Thickness(1), Style = (Style)FindResource(typeof(Button)) };
        _keyButtons[tab].Chosen += s => { Shortcut.Assign(_keys, tab, s); SaveKeys(); };
        _keyDefaults[tab] = new Button { Style = (Style)FindResource("Quiet"), Margin = new Thickness(0, 0, 6, 0) };
        _keyDefaults[tab].Click += (_, _) => { Shortcut.Assign(_keys, tab, Shortcut.Default(tab)); SaveKeys(); _keyButtons[tab].Focus(); };
        var icon = new FileNexus.App.Icon { Kind = Functions[tab].Icon, Width = 18, Height = 18, Margin = new Thickness(0, 0, 12, 0) };
        icon.SetResourceReference(FileNexus.App.Icon.ForegroundProperty, "Muted");
        var row = new DockPanel { Height = 50 };
        foreach (var right in new Button[] { _keyButtons[tab], _keyDefaults[tab] })
        {
            DockPanel.SetDock(right, Dock.Right);
            row.Children.Add(right);
        }
        row.Children.Add(icon);
        row.Children.Add(new TextBlock { Text = Functions[tab].Name, VerticalAlignment = VerticalAlignment.Center });
        var line = new Border { Child = row, BorderThickness = new Thickness(0, tab == 0 ? 0 : 1, 0, 0) };
        line.SetResourceReference(BorderBrushProperty, "Border");
        KeyRows.Children.Add(line);
    }

    private void ShowKeys()
    {
        for (int i = 0; i < _keys.Length; i++)
        {
            _keyButtons[i].Show(_keys[i], Functions[i].Name);
            _keyDefaults[i].Visibility = _keys[i] == Shortcut.Default(i) ? Visibility.Hidden : Visibility.Visible;
        }
    }

    private void SaveKeys()
    {
        AppConfig.Shortcuts = _keys;
        ShowKeys();
    }

    private void ResetKeys(object sender, RoutedEventArgs e)
    {
        for (int i = 0; i < _keys.Length; i++) _keys[i] = Shortcut.Default(i);
        SaveKeys();
    }
}
