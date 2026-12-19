using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using FileNexus.Core;
using Microsoft.Win32;

namespace FileNexus.App;

public partial class BatchPanel : UserControl, ITabPanel
{
    private List<RenameGroup> _folderGroups = [];
    private List<RenameGroup> _fileGroups = [];
    /// <summary>The new name of every item shown, in the same order. Null until it is known, and right after renaming.</summary>
    private List<RenamePair>? _names;
    private RenamePlan? _plan;
    private readonly LivePlan _live;
    private IReadOnlyList<RenamePair> _done = [];
    /// <summary>What has just been renamed, until something changes.</summary>
    private HashSet<string> _renamed = [];
    private CancellationTokenSource? _work;
    /// <summary>Title and detail of the last result; null until there is one, and after something has changed.</summary>
    private Func<(string, string)>? _result;

    public BatchPanel()
    {
        InitializeComponent();
        _live = new(Names, ShowPlan);
        LabelChoices();
        FileDrop.Attach(this, Zone, paths => !IsBusy && paths.Any(Directory.Exists), paths => Add([.. paths.Where(Directory.Exists)]));
    }

    public bool IsBusy => _work != null;
    public void Stop() => _work?.Cancel();
    public RunBar Bar => Run;
    public bool Wants(string[] paths) => false;   // it works on folders
    public void Take(string[] paths) { }

    private bool OnFolders => ModeBox.SelectedIndex == 0;
    private bool Smart => MethodBox.SelectedIndex == 0;
    private List<RenameGroup> Groups => OnFolders ? _folderGroups : _fileGroups;

    private static string T(string source, params object[] args) => Loc.Tr("BatchRenamerPanel", source, args);
    private static string M(string source) => Loc.Tr("BatchPreviewModel", source).Trim();
    /// <summary>v1's texts start right after the number, with a space only in English.</summary>
    private static string Counted(int n, string source) => $"{n:N0}" + (Loc.Language == "en" ? " " : "") + T(source);
    private Window Owner => Window.GetWindow(this);

    // ── Text ─────────────────────────────────────────────────────

    private void LabelChoices()
    {
        var auto = Loc.Short(T("Auto (Recommended)"));
        ModeBox.SetItems(Loc.Plain(T("📁  Rename Folders")), Loc.Plain(T("📄  Rename Files")));
        MethodBox.SetItems(T("Smart Extract"), T("Sequential"));
        CommonBox.SetItems(T("Auto Detect"), T("Manual"), T("Keep As-Is"));
        FolderStart.SetItems("00", "01");
        FolderDigits.SetItems(auto, T(Loc.Digits, 2), T(Loc.Digits, 3), T(Loc.Digits, 4));
        ResetBox.SetItems(T("Continuous"), T("Reset per Group"));
        NameBox.SetItems(T("Number Only"), T("Number + Name"));
        PrefixBox.SetItems(Loc.Short(T("Use Folder Name (Recommended)")), T("Custom Input"));
        FileStart.SetItems("0", "1");
        FileDigits.SetItems(auto, Loc.Short(T("None (1,2…)")), T(Loc.Digits, 2), T(Loc.Digits, 3));
        FilterBox.SetItems(T("All Files"), T("Specific Extensions"));
    }

    public void Retranslate()
    {
        LabelChoices();
        AddFolder.Content = T("Select Folder");
        DeleteAll.Content = T(Loc.ClearList);
        DeleteAll.ToolTip = T(Loc.ClearListNote);
        Table.RemoveNote = T(Loc.RemoveFolder);
        Run.SetLabels(T("Rename"), T(Loc.Stop), "rename_line", T("Undo"), undoMeans: Loc.UndoNames);

        MethodTitle.Text = T(Loc.Method);
        SmartPrefixLabel.Text = SeqPrefixLabel.Text = PrefixTitle.Text = T("Prefix");
        SmartSuffixLabel.Text = SeqSuffixLabel.Text = T("Suffix");
        SmartPrefix.Tag = T("e.g. ch_");
        SmartSuffix.Tag = T("e.g. ep");
        SeqPrefix.Tag = T("e.g. chapter_");
        SeqSuffix.Tag = T("e.g. _final");
        CommonTitle.Text = Loc.Title(T("// Common Prefix"));
        CommonField.Tag = T("Prefix to remove");
        ResetTitle.Text = Loc.Title(T("// Number Reset"));
        FolderStartLabel.Text = FileStartLabel.Text = Loc.Title(T("// Start Number"));
        FolderDigitsTitle.Text = FileDigitsTitle.Text = Loc.Title(T("// Digits"));
        NameTitle.Text = Loc.Title(T("// Name Mode"));
        SeqSeparatorLabel.Text = FileSeparatorLabel.Text = T("Separator");
        PrefixField.Tag = T("Apply to all folders");
        FilterTitle.Text = Loc.Title(T("// File Filter"));
        FilterField.Tag = T("e.g. jpg, png, gif");
        foreach (var (control, name) in new (Control, string)[]
        {
            (ModeBox, "Batch Renamer"), (DeleteAll, T(Loc.ClearList)), (MethodBox, MethodTitle.Text), (SmartPrefix, SmartPrefixLabel.Text), (SmartSuffix, SmartSuffixLabel.Text),
            (CommonBox, CommonTitle.Text), (CommonField, T("Prefix to remove")), (FolderStart, FolderStartLabel.Text), (FolderDigits, FolderDigitsTitle.Text), (ResetBox, ResetTitle.Text),
            (SeqPrefix, SeqPrefixLabel.Text), (SeqSuffix, SeqSuffixLabel.Text), (NameBox, NameTitle.Text), (SeqSeparator, SeqSeparatorLabel.Text), (PrefixBox, PrefixTitle.Text),
            (PrefixField, T("Custom Input")), (FileStart, FileStartLabel.Text), (FileSeparator, FileSeparatorLabel.Text), (FileDigits, FileDigitsTitle.Text), (FilterBox, FilterTitle.Text),
            (FilterField, T("Specific Extensions")),
        }) AutomationProperties.SetName(control, name);
        ShowMode();
        ShowLines();
        ShowState();
    }

    /// <summary>Shows the options that count, and nothing else.</summary>
    private void ShowMode()
    {
        static Visibility If(bool shown) => shown ? Visibility.Visible : Visibility.Collapsed;
        Table.SetHeaders(M(OnFolders ? "Folder Name" : "Original Name"), T(Loc.NewName));
        Table.SetEmptyNote(T(OnFolders ? "Drag parent folder → rename subfolders" : "Drag folder → rename files"), T("Multiple folders supported"));
        FolderOptions.Visibility = If(OnFolders);
        FileOptions.Visibility = If(!OnFolders);
        SmartOptions.Visibility = If(Smart);
        SequentialOptions.Visibility = If(!Smart);
        CommonField.Visibility = If(CommonBox.SelectedIndex == 1);
        SeqSeparatorRow.Visibility = If(NameBox.SelectedIndex == 1);
        PrefixField.Visibility = If(PrefixBox.SelectedIndex == 1);
        FilterField.Visibility = If(FilterBox.SelectedIndex == 1);
    }

    private void ShowState()
    {
        int n = Groups.Count;
        var (title, detail) = _result?.Invoke() ?? (n == 0 ? (T(Loc.AddFolderFirst), "")
            : _plan is not { } plan ? (Count.Text, "")
            : plan.Skipped.Count > 0 ? (T(Loc.NameConflicts, $"{plan.Skipped.Count:N0}"), T(Loc.SolveConflicts))
            : (plan.Renames.Count == 0 ? T("No names to change.") : T(Loc.WillRename, $"{plan.Renames.Count:N0}"), ""));
        Run.SetText(title, detail);
        if (_result == null) Run.Mark = "";
        Run.CanStart = _plan is { Skipped.Count: 0, Renames.Count: > 0 };
        Run.CanUndo = _done.Count > 0;
        DeleteAll.IsEnabled = !IsBusy && n > 0;
        DeleteAll.Visibility = Count.Visibility = n > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ChoiceChanged(object sender, SelectionChangedEventArgs e) => OptionChanged(sender, e);

    private void OptionChanged(object sender, RoutedEventArgs e)
    {
        if (IsInitialized) Renew();
    }

    /// <summary>The list always shows exactly what the button will do, so any change of folders or options gives new names.</summary>
    private void Renew()
    {
        _result = null;
        _renamed = [];
        _names = null;
        ShowMode();
        _live.Changed();
    }

    // ── Settings (same keys as v1.x) ─────────────────────────────

    public void LoadSettings(JsonObject s)
    {
        string Get(string key, string fallback = "") => AppConfig.Get(s, key, fallback);
        static string Or(string text, string fallback) => text.Length > 0 ? text : fallback;

        SmartPrefix.Text = Get("sm_prefix");
        SmartSuffix.Text = Get("sm_suffix");
        CommonBox.SelectedIndex = Get("sm_pfx_mode") switch { "manual" => 1, "none" => 2, _ => 0 };
        CommonField.Text = Get("sm_manual_pfx");
        ResetBox.SelectedIndex = Get("sq_seq_mode") == "reset" ? 1 : 0;
        FolderStart.SelectedIndex = Get("sq_start") == "1" ? 1 : 0;
        FolderDigits.SelectedIndex = Get("sq_digits") switch { "2" => 1, "3" => 2, "4" => 3, _ => 0 };
        SeqPrefix.Text = Get("sq_prefix");
        SeqSuffix.Text = Get("sq_suffix");
        NameBox.SelectedIndex = Get("sq_name_mode") == "keep" ? 1 : 0;
        SeqSeparator.Text = Or(Get("sq_sep"), "_");
        PrefixBox.SelectedIndex = Get("p_pfx_mode") == "custom" ? 1 : 0;
        PrefixField.Text = Get("p_custom_pfx");
        FileSeparator.Text = Or(Get("p_sep"), "-");
        FileStart.SelectedIndex = Get("p_start") == "0" ? 0 : 1;
        FileDigits.SelectedIndex = Get("p_pad") switch { "none" => 1, "2" => 2, "3" => 3, _ => 0 };
        FilterBox.SelectedIndex = Get("p_filter") == "ext" ? 1 : 0;
        FilterField.Text = Get("p_ext");
        MethodBox.SelectedIndex = Get("opt_tab") == "seq" ? 1 : 0;
        ModeBox.SelectedIndex = Get("main_tab") == "file" ? 1 : 0;
        ShowMode();
    }

    public void SaveSettings(JsonObject s)
    {
        s["main_tab"] = OnFolders ? "folder" : "file";
        s["opt_tab"] = Smart ? "smart" : "seq";
        s["sm_prefix"] = SmartPrefix.Text;
        s["sm_suffix"] = SmartSuffix.Text;
        s["sm_pfx_mode"] = CommonBox.SelectedIndex switch { 1 => "manual", 2 => "none", _ => "auto" };
        s["sm_manual_pfx"] = CommonField.Text;
        s["sq_seq_mode"] = ResetBox.SelectedIndex == 1 ? "reset" : "global";
        s["sq_start"] = FolderStart.SelectedIndex.ToString();
        s["sq_digits"] = FixedDigits?.ToString() ?? "auto";
        s["sq_prefix"] = SeqPrefix.Text;
        s["sq_suffix"] = SeqSuffix.Text;
        s["sq_name_mode"] = NameBox.SelectedIndex == 1 ? "keep" : "numonly";
        s["sq_sep"] = SeqSeparator.Text;
        s["p_pfx_mode"] = PrefixBox.SelectedIndex == 1 ? "custom" : "folder";
        s["p_custom_pfx"] = PrefixField.Text;
        s["p_sep"] = FileSeparator.Text;
        s["p_start"] = FileStart.SelectedIndex.ToString();
        s["p_pad"] = FileDigits.SelectedIndex switch { 1 => "none", 2 => "2", 3 => "3", _ => "auto" };
        s["p_filter"] = FilterBox.SelectedIndex == 1 ? "ext" : "all";
        s["p_ext"] = FilterField.Text;
    }

    private int? FixedDigits => FolderDigits.SelectedIndex is > 0 and var i ? i + 1 : null;

    // ── Groups ───────────────────────────────────────────────────

    private void AddFolderClick(object sender, RoutedEventArgs e) => PickFolder();

    private void PickFolder()
    {
        if (IsBusy) return;
        var dialog = new OpenFolderDialog { Title = T("Select Folder"), Multiselect = true };
        if (dialog.ShowDialog(Owner) == true) Add(dialog.FolderNames);
    }

    private async void Add(string[] folders)
    {
        if (IsBusy) return;
        var onFolders = OnFolders;
        var groups = Groups;
        var known = groups.Select(g => g.Folder).ToList();
        var current = new Progress<string>(f => { if (IsBusy) Run.SetText(T("Scanning folders..."), f); });
        var scan = await Work(cancel => onFolders ? GroupScanner.Folders(folders, known, current, cancel) : GroupScanner.Files(folders, known, current, cancel));
        if (scan == null) return;
        groups.AddRange(scan.Groups);
        Renew();
        ShowLines();
        Log.Write($"[Batch Renamer] Added {scan.Groups.Count} groups with {scan.Groups.Sum(g => g.Items.Count)} items");
        foreach (var error in scan.Errors) Log.Write("⚠ " + error);

        static string List(string title, IReadOnlyList<string> lines) =>
            lines.Count == 0 ? "" : (title.Length > 0 ? title + "\n\n" : "") + string.Join('\n', lines.Take(10)) + (lines.Count > 10 ? $"\n… +{lines.Count - 10}" : "");
        var message = string.Join("\n\n", new[] { List(T(onFolders ? "No subfolders found." : "No files found."), scan.Empty), List("", scan.Errors) }.Where(m => m.Length > 0));
        if (message.Length > 0) MessageDialog.Show(Owner, scan.Errors.Count > 0 ? "warn" : "info", T("OK"), message);
    }

    private void DeleteAllClick(object sender, RoutedEventArgs e)
    {
        Groups.Clear();
        Renew();
        ShowLines();
    }

    /// <summary>Takes one folder out of the list. Nothing on the disk changes.</summary>
    private void RemoveGroup(string folder)
    {
        if (IsBusy) return;
        Groups.RemoveAll(g => g.Folder.Equals(folder, StringComparison.OrdinalIgnoreCase));
        // after renaming, the folders that stay keep their result; new names would go on from the new ones
        if (_renamed.Count == 0) Renew();
        ShowLines();
        ShowState();
    }

    /// <summary>The groups as they are to be renamed, without the files the filter leaves out.</summary>
    private List<RenameGroup> Shown()
    {
        if (OnFolders || FilterBox.SelectedIndex == 0) return Groups;
        var wanted = FilterField.Text.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(x => "." + x.TrimStart('*', '.')).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (wanted.Count == 0) return Groups;
        return [.. Groups.Select(g => new RenameGroup(g.Folder, [.. g.Items.Where(f => wanted.Contains(Path.GetExtension(f)))])).Where(g => g.Items.Count > 0)];
    }

    // ── New names ────────────────────────────────────────────────

    private Func<List<RenamePair>> Names()
    {
        var groups = Shown().ToList();
        List<IReadOnlyList<string>> items = [.. groups.Select(g => g.Items)];
        if (!OnFolders)
        {
            var (start, digits, separator) = (FileStart.SelectedIndex, FileDigits.SelectedIndex switch { 1 => 0, 2 => 2, 3 => 3, _ => 1 }, FileSeparator.Text);
            var custom = PrefixBox.SelectedIndex == 1 ? PrefixField.Text : null;
            return () => NameRules.NumberFiles(groups.Select(g => (g.Folder, g.Items)), start, digits, separator, custom);
        }
        if (Smart)
        {
            var (prefix, suffix, strip) = (SmartPrefix.Text, SmartSuffix.Text, CommonBox.SelectedIndex switch { 1 => CommonField.Text, 2 => "", _ => null });
            return () => NameRules.SmartNumbers(items, prefix, suffix, strip);
        }
        else
        {
            var (start, digits, reset, keep) = (FolderStart.SelectedIndex, FixedDigits, ResetBox.SelectedIndex == 1, NameBox.SelectedIndex == 1);
            var (prefix, suffix, separator) = (SeqPrefix.Text, SeqSuffix.Text, SeqSeparator.Text);
            return () => NameRules.Sequential(items, start, digits, reset, keep, prefix, suffix, separator);
        }
    }

    private void ShowPlan(List<RenamePair> names, RenamePlan plan)
    {
        bool fine = _plan is not { Skipped.Count: > 0 };
        (_names, _plan) = (names, plan);
        var problem = ShowLines();
        ShowState();
        if (fine && problem != null) Table.ScrollTo(problem);
    }

    /// <returns>The first line with a problem.</returns>
    private ItemLine? ShowLines()
    {
        var shown = Shown();
        int count = shown.Sum(g => g.Items.Count);
        Count.Text = T(OnFolders ? "%1 groups / %2 folders" : "%1 groups / %2 files", $"{shown.Count:N0}", $"{count:N0}");

        var problems = _names == null ? null : _plan?.Skipped.ToDictionary(s => s.Path, s => RenameRow.Explain(s.Reason), StringComparer.OrdinalIgnoreCase);
        var (note, done) = (M(OnFolders ? "  (parent folder — not renamed)" : "  (folder)"), T(Loc.Finished));
        var lines = new List<object>(shown.Count + count);
        ItemLine? first = null;
        int i = 0;
        foreach (var g in shown)
        {
            lines.Add(new GroupLine(g.Folder, note));
            foreach (var path in g.Items)
            {
                bool renamed = _renamed.Contains(path);
                var line = new ItemLine(path, renamed ? done : _names?[i++].NewName ?? "", renamed, problems?.GetValueOrDefault(path));
                if (line.Problem != null) first ??= line;
                lines.Add(line);
            }
        }
        Table.Show(lines);
        return first;
    }

    // ── Rename and undo ──────────────────────────────────────────

    /// <summary>Runs something in the background with the screen locked. Returns null when it was cancelled.</summary>
    private async Task<TResult?> Work<TResult>(Func<CancellationToken, TResult> job) where TResult : class
    {
        using var work = _work = new CancellationTokenSource();
        SetEnabled(false);
        try { return await Task.Run(() => job(work.Token), work.Token); }
        catch (OperationCanceledException) { return null; }
        finally
        {
            _work = null;
            Run.EndProgress();
            SetEnabled(true);
            ShowState();
        }
    }

    private void SetEnabled(bool on)
    {
        foreach (var c in new UIElement[] { ModeBox, AddFolder, DeleteAll, Options }) c.IsEnabled = on;
        Table.CanRemove = on;
        Run.Busy = !on;
    }

    private async void Start()
    {
        // looks at the disk once more
        if (IsBusy || await _live.Now() is not { Skipped.Count: 0, Renames: { Count: > 0 } planned } || IsBusy) return;
        var windows = new ExplorerWindows(OnFolders ? planned.Select(p => p.Path) : []);
        var question = Counted(planned.Count, "items will be renamed") + (Loc.Language == "en" ? "." : "") + Notice(windows);
        if (MessageDialog.Show(Owner, "question", T("Rename Confirmation"), question, T("Rename"), T("Cancel")) != true) return;
        if (await Rename(windows, planned.Count, (progress, cancel) => RenameBatch.Apply(planned, progress, cancel)) is not { } result) return;
        if (result.Done.Count > 0) _done = result.Done;
        Finish(result, RenameBatch.After(result), windows, planned.Count, "Rename");
    }

    private async void Undo()
    {
        var done = _done;
        if (IsBusy || done.Count == 0) return;
        var after = RenameBatch.After(new(done, []));
        var windows = new ExplorerWindows(done.Where(p => Directory.Exists(after(p.Path))).Select(p => after(p.Path)));
        if (windows.Count > 0 && MessageDialog.Show(Owner, "question", T("Undo"), Notice(windows).Trim(), T("Undo"), T("Cancel")) != true) return;
        if (await Rename(windows, done.Count, (progress, cancel) => RenameBatch.Undo(done, progress, cancel)) is not { } result) return;
        _done = RenameBatch.Remaining(done, result);
        Finish(result, RenameBatch.AfterUndo(result), windows, done.Count, "Undo");
    }

    private static string Notice(ExplorerWindows windows) => windows.Count == 0 ? "" : "\n\n" + T(Loc.ExplorerMoves, windows.Count);

    private async Task<RenameResult?> Rename(ExplorerWindows windows, int total, Func<IProgress<int>, CancellationToken, RenameResult> job)
    {
        IsEnabled = false;
        try { await windows.MoveAway(); }
        finally { IsEnabled = true; }
        var steps = Run.StartSteps(total, T("Renaming..."));
        var result = await Work(cancel => job(steps, cancel));
        if (result == null) windows.Return(folder => folder);
        return result;
    }

    private void Finish(RenameResult result, Func<string, string> moved, ExplorerWindows windows, int total, string label)
    {
        windows.Return(moved);
        // either list may contain what the other one has renamed
        List<RenameGroup> Follow(List<RenameGroup> groups) => [.. groups.Select(g => new RenameGroup(moved(g.Folder), [.. g.Items.Select(moved)]))];
        (_folderGroups, _fileGroups) = (Follow(_folderGroups), Follow(_fileGroups));
        Renew();
        if (label == "Rename" && result.Done.Count == total)
        {
            // the same options would go on from the new names, so they are left alone until something changes
            _live.Hold();
            _plan = null;
            _renamed = result.Done.Select(p => moved(p.Path)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        }
        ShowLines();

        int count = result.Done.Count, failed = result.Failures.Count;
        string Text() => label == "Undo" ? $"{T("Undo")}: {Counted(count, "items renamed")}" : Counted(count, "items renamed");
        _result = () => (Text(), failed > 0 ? $"{T(Loc.NotDone)} {failed:N0}" : count < total ? T(Loc.StoppedEarly) : "");
        Run.Mark = count == 0 ? "bad" : count < total ? "caution" : "good";
        ShowState();
        foreach (var p in result.Done) Log.Write($"  {Path.GetFileName(p.Path)} → {p.NewName}");
        foreach (var f in result.Failures) Log.Write($"  ✗ {f.Name}: {f.Message}");
        Log.Write($"[Batch Renamer] {label}: {count} done, {failed} failed");
        if (failed == 0) return;
        var lines = string.Join('\n', result.Failures.Take(10).Select(f => $"  • {f.Name}: {f.Message}"));
        var more = failed > 10 ? $"\n… +{failed - 10}" : "";
        var note = label == "Undo" ? "" : "\n\n" + T("Failed items were not changed and are excluded from undo.");
        MessageDialog.Show(Owner, "warn", T("Partial Failure"), $"{Text()}\n\n{lines}{more}{note}");
    }
}
