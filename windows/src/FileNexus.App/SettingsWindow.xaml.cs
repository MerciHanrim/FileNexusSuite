using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using FileNexus.Core;
using Microsoft.Win32;

namespace FileNexus.App;

/// <summary>Theme, language, output folder, shortcuts and licenses. Every change takes effect at once.</summary>
public partial class SettingsWindow : Window
{
    private static readonly string[] TabNames = ["Text Merger", "Text Converter", "Tag Editor", "Batch Renamer", "Text Fixer", "Bulk Fixer"];

    private readonly string[] _keys = AppConfig.Shortcuts;
    private readonly KeyButton[] _keyButtons = new KeyButton[TabNames.Length];
    private readonly TextBlock[] _keyLabels = new TextBlock[TabNames.Length];
    private readonly Button[] _keyDefaults = new Button[TabNames.Length];

    public SettingsWindow()
    {
        InitializeComponent();
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        SourceInitialized += (_, _) => Themes.PaintTitleBar(this);
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape && !_keyButtons.Any(b => b.Waiting)) Close(); };
        Closing += (_, _) => UseFolder(FolderField.Text);
        foreach (var (key, name) in Themes.All)
        {
            var card = new RadioButton { GroupName = "theme", Style = (Style)FindResource("ThemeCard"), Content = Picture(key), Tag = name, IsChecked = key == Themes.Current };
            card.Checked += (_, _) => { if (Themes.Current != key) Themes.Apply(key); };
            Cards.Children.Add(card);
        }
        foreach (var (code, name) in Loc.Languages)
        {
            var choice = new RadioButton { GroupName = "language", Content = name, Margin = new Thickness(0, 5, 0, 5), IsChecked = code == Loc.Language };
            choice.Checked += (_, _) =>
            {
                Loc.Use(code);
                Log.Write($"Language changed: {code}");
                Retranslate();
            };
            LanguageList.Children.Add(choice);
        }
        for (int i = 0; i < TabNames.Length; i++) AddKeyRow(i);
        ShowFolder();
        LicenseList.Fill(Licenses);
        Retranslate();
    }

    private static string T(string source, params object[] args) => Loc.Tr("SettingsDialog", source, args);

    private void Retranslate()
    {
        App.ApplyLanguageTo(this);
        Title = T("Settings");
        ThemePage.Header = T("Theme");
        GeneralPage.Header = T("General");
        KeysPage.Header = T("Shortcuts");
        LicensePage.Header = LicenseTitle.Text = T("License");
        ThemeTitle.Text = T("Color Mode");
        foreach (RadioButton card in Cards.Children)
        {
            var label = (TextBlock)((Panel)card.Content).Children[1];
            label.Text = Loc.Tr("FileNexusSuite", (string)card.Tag);
            AutomationProperties.SetName(card, label.Text);
        }
        LanguageTitle.Text = T("Language");
        FolderTitle.Text = T("Output Folder");
        AutomationProperties.SetName(FolderField, T("Output Folder"));
        FolderNote.Text = T(Loc.FolderUse);
        FolderBrowse.Content = T("Select Folder");
        FolderReset.Content = T("Reset");
        KeysTitle.Text = T("Keyboard Shortcuts");
        KeysNote.Text = T("Click a button then press the desired key. Press ESC to cancel.");
        KeysRule.Text = T(Loc.KeyRule);
        KeysReset.Content = T("Reset All Shortcuts");
        for (int i = 0; i < TabNames.Length; i++)
        {
            _keyLabels[i].Text = T("Switch to " + TabNames[i]);
            _keyDefaults[i].Content = T("Default");
            AutomationProperties.SetName(_keyDefaults[i], $"{T("Default")}: {_keyLabels[i].Text}");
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
        FolderField.Text = AppConfig.OutputDir;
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

    private void FolderTyped(object sender, KeyboardFocusChangedEventArgs e) => UseFolder(FolderField.Text);
    private void FolderKey(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) UseFolder(FolderField.Text); }
    private void ResetFolder(object sender, RoutedEventArgs e) => UseFolder("");

    private void BrowseFolder(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = T("Output Folder"), InitialDirectory = Directory.Exists(AppConfig.OutputDir) ? AppConfig.OutputDir : "" };
        if (dialog.ShowDialog(this) == true) UseFolder(dialog.FolderName);
    }

    // ── Shortcuts ────────────────────────────────────────────────

    private void AddKeyRow(int tab)
    {
        _keyLabels[tab] = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
        _keyButtons[tab] = new KeyButton { Width = 170, Style = (Style)FindResource(typeof(Button)) };
        _keyButtons[tab].Chosen += s => { Shortcut.Assign(_keys, tab, s); SaveKeys(); };
        _keyDefaults[tab] = new Button { Margin = new Thickness(8, 0, 0, 0) };
        _keyDefaults[tab].Click += (_, _) => { Shortcut.Assign(_keys, tab, Shortcut.Default(tab)); SaveKeys(); };
        var row = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        DockPanel.SetDock(_keyDefaults[tab], Dock.Right);
        DockPanel.SetDock(_keyButtons[tab], Dock.Right);
        row.Children.Add(_keyDefaults[tab]);
        row.Children.Add(_keyButtons[tab]);
        row.Children.Add(_keyLabels[tab]);
        KeyRows.Children.Add(row);
    }

    private void ShowKeys()
    {
        for (int i = 0; i < _keys.Length; i++) _keyButtons[i].Show(_keys[i], _keyLabels[i].Text);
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
