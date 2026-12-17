using System.ComponentModel;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using FileNexus.Core;

namespace FileNexus.App;

public partial class MainWindow : Window
{
    /// <summary>The tabs with their name and settings section.</summary>
    private readonly (ITabPanel Panel, string Name, string Section)[] _panels;

    public MainWindow()
    {
        InitializeComponent();
        _panels = [(Merger, "Text Merger", "text_merger"), (Converter, "Text Converter", "text_converter"), (Tags, "Tag Editor", "tag_editor"),
            (Batch, "Batch Renamer", "batch"), (Fixer, "Text Fixer", "text_fixer"), (Bulk, "Bulk Fixer", "bulk_fixer")];
        VersionText.Text = "v" + App.Version;
        CopyrightText.Text = App.Copyright;
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        Log.Written += AddToLog;
        SourceInitialized += (_, _) => Themes.PaintTitleBar(this);
        Loc.Changed += Retranslate;
        Retranslate();
        foreach (var p in _panels) p.Panel.LoadSettings(AppConfig.Section(p.Section));
        BindShortcuts();
        Log.Write(T("✅ File Nexus Suite started — select a tab to begin"));
    }

    private static string T(string source) => Loc.Tr("AppSuite", source);

    private void Retranslate()
    {
        App.ApplyLanguageTo(this);
        Subtitle.Text = T("Integrated File Tool");
        HelpButton.ToolTip = T("Help");
        SettingsButton.ToolTip = T("Settings");
        AutomationProperties.SetName(HelpButton, T("Help"));
        AutomationProperties.SetName(SettingsButton, T("Settings"));
        LogClear.Content = T("Clear");
        LabelLogToggle();
        foreach (var p in _panels) p.Panel.Retranslate();
    }

    private void BindShortcuts()
    {
        CommandBindings.Clear();
        InputBindings.Clear();
        var keys = AppConfig.Shortcuts;
        for (int i = 0; i < keys.Length; i++)
        {
            if (Shortcut.Parse(keys[i]) is not { } shortcut) continue;
            var index = i;
            var command = new RoutedCommand();
            CommandBindings.Add(new CommandBinding(command, (_, _) => Tabs.SelectedIndex = index));
            InputBindings.Add(KeyButton.Binding(shortcut, command));
        }
    }

    private void OpenSettings(object sender, RoutedEventArgs e)
    {
        new SettingsWindow { Owner = this }.ShowDialog();
        BindShortcuts();
        SaveSettings();
    }

    private void OpenHelp(object sender, RoutedEventArgs e) => new HelpWindow { Owner = this }.ShowDialog();

    // ── Debug log ────────────────────────────────────────────────

    private readonly StringBuilder _newLog = new();

    /// <summary>Thousands of lines at once go to the window together; one by one they would block it.</summary>
    private void AddToLog(string line)
    {
        lock (_newLog)
        {
            _newLog.Append(line).Append('\n');
            if (_newLog.Length > line.Length + 1) return;   // already on its way
        }
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            string text;
            lock (_newLog) { text = _newLog.ToString(); _newLog.Clear(); }
            const int limit = 500_000;
            if (LogBox.Text.Length + text.Length > limit)
            {
                text = LogBox.Text + text;
                LogBox.Text = text[(text.IndexOf('\n', text.Length - limit / 2) + 1)..];
            }
            else LogBox.AppendText(text);
            LogBox.ScrollToEnd();
        });
    }

    private void LabelLogToggle() => LogToggle.Content = T("Debug Log") + (LogBox.Visibility == Visibility.Visible ? "  ▲" : "  ▼");
    private void ClearLog(object sender, RoutedEventArgs e) => LogBox.Clear();

    private void ToggleLog(object sender, RoutedEventArgs e)
    {
        LogBox.Visibility = LogClear.Visibility = LogBox.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
        LabelLogToggle();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        var busy = _panels.Where(p => p.Panel.IsBusy).Select(p => "▸ " + p.Name).ToList();
        if (busy.Count > 0)
        {
            var message = string.Join('\n', busy) + "\n\n" + T("A task is currently running. Quitting now may result in data loss.\n\nAre you sure you want to quit?");
            if (MessageDialog.Show(this, "warn", T("Task in Progress"), message, T("Cancel"), T("Quit"), danger: true) != false)
            {
                e.Cancel = true;
                return;
            }
        }
        foreach (var p in _panels) p.Panel.Stop();
        SaveSettings();
    }

    private void SaveSettings()
    {
        foreach (var p in _panels) p.Panel.SaveSettings(AppConfig.Section(p.Section));
        AppConfig.Set("theme", Themes.Current);
        AppConfig.Set("language", Loc.Language);
        AppConfig.Save();
    }
}
