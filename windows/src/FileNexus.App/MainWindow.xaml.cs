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
            (Batch, "Batch Renamer", "batch"), (Fixer, "Text Fixer", "text_fixer"), (Bulk, "Bulk Fixer", "bulk_fixer"), (Flow, "Workflow", "workflow")];
        VersionText.Text = $"v{App.Version} · {App.Copyright}";
        Tabs.SelectionChanged += (_, e) =>
        {
            if (e.OriginalSource != Tabs) return;
            if (Tabs.SelectedItem != _fromFlow) _fromFlow = null;
            BackToFlow.Visibility = _fromFlow != null ? Visibility.Visible : Visibility.Collapsed;
        };
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        RestorePlace();
        Log.Written += AddToLog;
        StartFrame();
        StartTray();
        Loc.Changed += Retranslate;
        Retranslate();
        foreach (var p in _panels) p.Panel.LoadSettings(AppConfig.Section(p.Section));
        SetNarrow(AppConfig.Get(AppConfig.Section("window"), "narrow_menu", false));
        BindShortcuts();
        Log.Write(T("✅ File Nexus Suite started — select a tab to begin"));
    }

    private static string T(string source) => Loc.Tr("AppSuite", source);

    /// <summary>What a function does, in one line.</summary>
    public static string About(string function) => Loc.Tr("FileNexusSuite", function switch
    {
        "Workflow" => Loc.FlowAbout,
        "Text Merger" => "Merge multiple files into a single text",
        "Text Converter" => "Convert between TXT and EPUB formats",
        "Text Fixer" => "Fix line breaks in a single TXT file",
        "Bulk Fixer" => "Fix line breaks across multiple TXT files",
        "Tag Editor" => "Batch add or remove [tags] from filenames",
        _ => "Rename folders and files in bulk with rules",
    });

    private void Retranslate()
    {
        App.ApplyLanguageTo(this);
        static string W(string source) => Loc.Tr("Window", source);
        Nav.SetGroup(MergerTab, W(Loc.GroupContents));
        Nav.SetGroup(TagsTab, W(Loc.GroupNames));
        Nav.SetGroup(FlowTab, W(Loc.GroupSeveral));
        foreach (TabItem tab in Tabs.Items) Nav.SetAbout(tab, About((string)tab.Header));
        BackToFlow.Content = W(Loc.BackToFlow);
        HelpButton.Content = T("Help");
        SettingsButton.Content = T("Settings");
        LogToggle.Content = LogTitle.Text = T("Debug Log");
        LogClear.Content = T("Clear");
        MenuButton.ToolTip = W(Loc.MenuSize);
        AutomationProperties.SetName(MenuButton, W(Loc.MenuSize));
        AutomationProperties.SetName(MinButton, W(Loc.MinimizeWindow));
        AutomationProperties.SetName(CloseButton, W(Loc.CloseWindow));
        NameTray();
        FitState();
        SetNarrow(Nav.GetNarrow(this));
        foreach (var p in _panels) p.Panel.Retranslate();
    }

    /// <summary>The functions that can go on with files another one has made, for a menu.</summary>
    public IEnumerable<(string Name, string Icon, bool Enabled, Action Go)> NextSteps(RunBar own, string[] files) =>
        from tab in Tabs.Items.Cast<TabItem>()
        let panel = (ITabPanel)tab.Content
        where panel.Bar != own && panel.Wants(files)
        select ((string)tab.Header, FileNexus.App.Icon.GetKind(tab), !panel.IsBusy, (Action)(() =>
        {
            Tabs.SelectedItem = tab;
            panel.Take(files);
        }));

    /// <summary>Shows the screen of a function.</summary>
    /// <param name="fromFlow">Offers the way back to the workflow for as long as that screen stays open.</param>
    public void Open(ITabPanel panel, bool fromFlow = false)
    {
        var tab = Tabs.Items.Cast<TabItem>().First(tab => tab.Content == panel);
        _fromFlow = fromFlow ? tab : null;
        Tabs.SelectedItem = tab;
        BackToFlow.Visibility = _fromFlow != null ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>The function that a workflow step has opened, while it is shown.</summary>
    private TabItem? _fromFlow;

    private void BackToFlowClick(object sender, RoutedEventArgs e) => Tabs.SelectedItem = FlowTab;

    private void BindShortcuts()
    {
        CommandBindings.Clear();
        InputBindings.Clear();
        var keys = AppConfig.Shortcuts;
        TabItem[] tabs = [MergerTab, ConverterTab, TagsTab, BatchTab, FixerTab, BulkTab, FlowTab];   // the order of the shortcuts, as in v1.x
        for (int i = 0; i < keys.Length; i++)
        {
            if (Shortcut.Parse(keys[i]) is not { } shortcut) continue;
            var tab = tabs[i];
            var command = new RoutedCommand();
            CommandBindings.Add(new CommandBinding(command, (_, _) => Tabs.SelectedItem = tab));
            InputBindings.Add(KeyButton.Binding(shortcut, command));
        }
    }

    private void OpenSettings(object sender, RoutedEventArgs e)
    {
        new SettingsWindow { Owner = this }.ShowDialog();
        BindShortcuts();
        FitTray();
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

    private void ClearLog(object sender, RoutedEventArgs e) => LogBox.Clear();

    private void ToggleLog(object sender, RoutedEventArgs e) =>
        LogArea.Visibility = LogArea.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (HideInTray())
        {
            e.Cancel = true;
            return;
        }
        var busy = _panels.Where(p => p.Panel.IsBusy).Select(p => "▸ " + p.Name).ToList();
        if (busy.Count > 0 && !_ending)
        {
            var message = string.Join('\n', busy) + "\n\n" + T("A task is currently running. Quitting now may result in data loss.\n\nAre you sure you want to quit?");
            bool? answer;
            _asking = true;
            try { answer = MessageDialog.Show(this, "warn", T("Task in Progress"), message, T("Cancel"), T("Quit"), danger: true); }
            finally { _asking = false; }
            if (answer != false)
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
        AppConfig.Section("window")["narrow_menu"] = Nav.GetNarrow(this);
        SavePlace();
        AppConfig.Save();
    }
}
