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
    /// <summary>The new names on screen. Null without a preview.</summary>
    private RenamePlan? _plan;
    private IReadOnlyList<RenamePair> _done = [];
    private CancellationTokenSource? _work;
    private Func<string> _status = () => "";

    public BatchPanel()
    {
        InitializeComponent();
        FileDrop.Attach(this, Zone, paths => !IsBusy && paths.Any(Directory.Exists), paths => Add([.. paths.Where(Directory.Exists)]));
    }

    public bool IsBusy => _work != null;
    public void Stop() => _work?.Cancel();

    private bool OnFolders => FileMode.IsChecked != true;
    private List<RenameGroup> Groups => OnFolders ? _folderGroups : _fileGroups;

    private static string T(string source, params object[] args) => Loc.Tr("BatchRenamerPanel", source, args);
    private static string M(string source) => Loc.Tr("BatchPreviewModel", source).Trim();
    /// <summary>v1's texts start right after the number, with a space only in English.</summary>
    private static string Counted(int n, string source) => n + (Loc.Language == "en" ? " " : "") + T(source);
    private Window Owner => Window.GetWindow(this);

    // ── Text ─────────────────────────────────────────────────────

    public void Retranslate()
    {
        FolderMode.Content = Loc.Plain(T("📁  Rename Folders"));
        FileMode.Content = Loc.Plain(T("📄  Rename Files"));
        Zone.Tag = T("Multiple folders supported");
        AddFolder.Content = T("Select Folder");
        DeleteAll.Content = T("Delete All");
        PreviewButton.Content = T("Preview");
        Apply.Content = T("Rename");
        Undo.Content = T("Undo");
        CancelButton.Content = T("Cancel");

        SmartMode.Content = T("Smart Extract");
        SequentialMode.Content = T("Sequential");
        SmartAffixTitle.Text = SeqAffixTitle.Text = T("// Prefix / Suffix");
        SmartPrefixLabel.Text = SeqPrefixLabel.Text = T("Prefix");
        SmartSuffixLabel.Text = SeqSuffixLabel.Text = T("Suffix");
        SmartPrefix.Tag = T("e.g. ch_");
        SmartSuffix.Tag = T("e.g. ep");
        SeqPrefix.Tag = T("e.g. chapter_");
        SeqSuffix.Tag = T("e.g. _final");
        CommonTitle.Text = T("// Common Prefix");
        CommonAuto.Content = T("Auto Detect");
        CommonManual.Content = T("Manual");
        CommonNone.Content = T("Keep As-Is");
        CommonField.Tag = T("Prefix to remove");
        ResetTitle.Text = T("// Number Reset");
        Continuous.Content = T("Continuous");
        ResetPerGroup.Content = T("Reset per Group");
        StartTitle.Text = T("// Start Number");
        FolderFrom0.Content = T("From 00");
        FolderFrom1.Content = T("From 01");
        DigitsTitle.Text = PadTitle.Text = T("// Digits");
        DigitsAuto.Content = PadAuto.Content = T("Auto (Recommended)");
        Digits2.Content = T("2 Fixed");
        Digits3.Content = T("3 Fixed");
        Digits4.Content = T("4 Fixed");
        NameTitle.Text = T("// Name Mode");
        NumberOnly.Content = T("Number Only");
        KeepName.Content = T("Number + Name");
        SeqSeparatorLabel.Text = FileSeparatorLabel.Text = T("Separator");

        FormatTitle.Text = T("Output Format");
        FormatText.Text = T("{folder}{sep}{number}.{ext}");
        PrefixTitle.Text = T("// Prefix");
        PrefixFolder.Content = T("Use Folder Name (Recommended)");
        PrefixCustom.Content = T("Custom Input");
        PrefixField.Tag = T("Apply to all folders");
        SeparatorTitle.Text = T("// Separator / Start");
        FileFrom0.Content = T("From 0");
        FileFrom1.Content = T("From 1");
        PadNone.Content = T("None (1,2…)");
        Pad2.Content = T("Min 2 digits");
        Pad3.Content = T("Min 3 digits");
        FilterTitle.Text = T("// File Filter");
        AllFiles.Content = T("All Files");
        SomeFiles.Content = T("Specific Extensions");
        FilterField.Tag = T("e.g. jpg, png, gif");
        foreach (var (field, name) in new (TextBox, object)[]
        {
            (SmartPrefix, SmartPrefixLabel.Text), (SmartSuffix, SmartSuffixLabel.Text), (SeqPrefix, SeqPrefixLabel.Text), (SeqSuffix, SeqSuffixLabel.Text),
            (CommonField, CommonField.Tag), (SeqSeparator, SeqSeparatorLabel.Text), (FileSeparator, FileSeparatorLabel.Text), (PrefixField, PrefixCustom.Content), (FilterField, SomeFiles.Content),
        }) AutomationProperties.SetName(field, (string)name);
        ShowMode();
        ShowLines();
        Status.Text = _status();
    }

    private void SetStatus(Func<string> text)
    {
        _status = text;
        Status.Text = _status();
    }

    /// <summary>Everything that differs between renaming folders and files.</summary>
    private void ShowMode()
    {
        Zone.Content = T(OnFolders ? "Drag parent folder → rename subfolders" : "Drag folder → rename files");
        Table.SetHeaders(M(OnFolders ? "Folder Name" : "Original Name"), M("New Name"));
        FolderOptions.Visibility = OnFolders ? Visibility.Visible : Visibility.Collapsed;
        FileOptions.Visibility = OnFolders ? Visibility.Collapsed : Visibility.Visible;
        MessageDialog.SetRich(Hint, T(OnFolders ? FolderHint : FileHint).Replace("📌", "•"));
        HintButton.Content = T("How to Use") + (HintBox.Visibility == Visibility.Visible ? "  ▲" : "  ▼");
    }

    private const string FolderHint = "<b>How to Use</b><br>① Drag parent folder or use button<br>② Select renaming method<br>③ Check <b>Preview</b><br>④ <b>Execute Rename</b><br><br>📌 Parent folder is <b>NOT renamed</b><br>📌 Only subfolders are renamed";
    private const string FileHint = "📌 <b>Folder name</b> used as prefix<br>📌 Files sorted by name then numbered<br>📌 Original extension preserved<br>📌 Hidden files (.*) excluded";

    private void HintClick(object sender, RoutedEventArgs e)
    {
        HintBox.Visibility = HintBox.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
        ShowMode();
    }

    private void ModeChecked(object sender, RoutedEventArgs e)
    {
        if (!IsInitialized) return;
        ShowMode();
        ClearPreview();
    }

    private void NamingChecked(object sender, RoutedEventArgs e)
    {
        if (!IsInitialized) return;
        SmartOptions.Visibility = SmartMode.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        SequentialOptions.Visibility = SmartMode.IsChecked == true ? Visibility.Collapsed : Visibility.Visible;
        ClearPreview();
    }

    private void OptionChanged(object sender, RoutedEventArgs e)
    {
        if (IsInitialized) ClearPreview();
    }

    // ── Settings (same keys as v1.x) ─────────────────────────────

    public void LoadSettings(JsonObject s)
    {
        string Get(string key, string fallback = "") => AppConfig.Get(s, key, fallback);
        static string Or(string text, string fallback) => text.Length > 0 ? text : fallback;

        SmartPrefix.Text = Get("sm_prefix");
        SmartSuffix.Text = Get("sm_suffix");
        (Get("sm_pfx_mode") switch { "manual" => CommonManual, "none" => CommonNone, _ => CommonAuto }).IsChecked = true;
        CommonField.Text = Get("sm_manual_pfx");
        (Get("sq_seq_mode") == "reset" ? ResetPerGroup : Continuous).IsChecked = true;
        (Get("sq_start") == "1" ? FolderFrom1 : FolderFrom0).IsChecked = true;
        (Get("sq_digits") switch { "2" => Digits2, "3" => Digits3, "4" => Digits4, _ => DigitsAuto }).IsChecked = true;
        SeqPrefix.Text = Get("sq_prefix");
        SeqSuffix.Text = Get("sq_suffix");
        (Get("sq_name_mode") == "keep" ? KeepName : NumberOnly).IsChecked = true;
        SeqSeparator.Text = Or(Get("sq_sep"), "_");
        (Get("p_pfx_mode") == "custom" ? PrefixCustom : PrefixFolder).IsChecked = true;
        PrefixField.Text = Get("p_custom_pfx");
        FileSeparator.Text = Or(Get("p_sep"), "-");
        (Get("p_start") == "0" ? FileFrom0 : FileFrom1).IsChecked = true;
        (Get("p_pad") switch { "none" => PadNone, "2" => Pad2, "3" => Pad3, _ => PadAuto }).IsChecked = true;
        (Get("p_filter") == "ext" ? SomeFiles : AllFiles).IsChecked = true;
        FilterField.Text = Get("p_ext");
        (Get("opt_tab") == "seq" ? SequentialMode : SmartMode).IsChecked = true;
        (Get("main_tab") == "file" ? FileMode : FolderMode).IsChecked = true;
    }

    public void SaveSettings(JsonObject s)
    {
        static bool On(RadioButton b) => b.IsChecked == true;
        s["main_tab"] = OnFolders ? "folder" : "file";
        s["opt_tab"] = On(SequentialMode) ? "seq" : "smart";
        s["sm_prefix"] = SmartPrefix.Text;
        s["sm_suffix"] = SmartSuffix.Text;
        s["sm_pfx_mode"] = On(CommonManual) ? "manual" : On(CommonNone) ? "none" : "auto";
        s["sm_manual_pfx"] = CommonField.Text;
        s["sq_seq_mode"] = On(ResetPerGroup) ? "reset" : "global";
        s["sq_start"] = On(FolderFrom1) ? "1" : "0";
        s["sq_digits"] = FixedDigits?.ToString() ?? "auto";
        s["sq_prefix"] = SeqPrefix.Text;
        s["sq_suffix"] = SeqSuffix.Text;
        s["sq_name_mode"] = On(KeepName) ? "keep" : "numonly";
        s["sq_sep"] = SeqSeparator.Text;
        s["p_pfx_mode"] = On(PrefixCustom) ? "custom" : "folder";
        s["p_custom_pfx"] = PrefixField.Text;
        s["p_sep"] = FileSeparator.Text;
        s["p_start"] = On(FileFrom0) ? "0" : "1";
        s["p_pad"] = On(PadNone) ? "none" : On(Pad2) ? "2" : On(Pad3) ? "3" : "auto";
        s["p_filter"] = On(SomeFiles) ? "ext" : "all";
        s["p_ext"] = FilterField.Text;
    }

    private int? FixedDigits => Digits2.IsChecked == true ? 2 : Digits3.IsChecked == true ? 3 : Digits4.IsChecked == true ? 4 : null;

    // ── Groups ───────────────────────────────────────────────────

    private void AddFolderClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = T("Select Folder"), Multiselect = true };
        if (dialog.ShowDialog(Owner) == true) Add(dialog.FolderNames);
    }

    private async void Add(string[] folders)
    {
        if (IsBusy) return;
        var onFolders = OnFolders;
        var groups = Groups;
        var known = groups.Select(g => g.Folder).ToList();
        var current = new Progress<string>(f => ProgressText.Text = f);
        var scan = await Work(T("Scanning folders..."), null, cancel => onFolders ? GroupScanner.Folders(folders, known, current, cancel) : GroupScanner.Files(folders, known, current, cancel));
        if (scan == null) return;
        groups.AddRange(scan.Groups);
        ClearPreview();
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
        ClearPreview();
    }

    /// <summary>The groups as they are to be renamed, without the files the filter leaves out.</summary>
    private List<RenameGroup> Shown()
    {
        if (OnFolders || SomeFiles.IsChecked != true) return Groups;
        var wanted = FilterField.Text.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(x => "." + x.TrimStart('*', '.')).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (wanted.Count == 0) return Groups;
        return [.. Groups.Select(g => new RenameGroup(g.Folder, [.. g.Items.Where(f => wanted.Contains(Path.GetExtension(f)))])).Where(g => g.Items.Count > 0)];
    }

    // ── Preview ──────────────────────────────────────────────────

    /// <summary>The preview always shows exactly what "rename" will do, so any change of groups or options removes it.</summary>
    private void ClearPreview()
    {
        _plan = null;
        ShowLines();
        SetStatus(() => "");
    }

    private void ShowLines(IReadOnlyList<RenamePair>? names = null)
    {
        var shown = Shown();
        int count = shown.Sum(g => g.Items.Count);
        Count.Text = T(OnFolders ? "%1 groups / %2 folders" : "%1 groups / %2 files", shown.Count, count);
        PreviewButton.IsEnabled = !IsBusy && count > 0;
        Apply.IsEnabled = !IsBusy && _plan is { Skipped.Count: 0, Renames.Count: > 0 };

        names ??= _plan == null ? null : Names();
        var problems = _plan?.Skipped.ToDictionary(s => s.Path, s => Problem(s.Reason), StringComparer.OrdinalIgnoreCase);
        var (note, hint) = (M(OnFolders ? "  (parent folder — not renamed)" : "  (folder)"), M("← Click Preview"));
        var lines = new List<object>(shown.Count + count);
        ItemLine? first = null;
        int i = 0;
        foreach (var g in shown)
        {
            lines.Add(new GroupLine(g.Folder, note));
            foreach (var path in g.Items)
            {
                var line = new ItemLine(path, names?[i++].NewName ?? hint, names == null, problems?.GetValueOrDefault(path));
                if (line.Problem != null) first ??= line;
                lines.Add(line);
            }
        }
        Table.Show(lines);
        if (first != null) Table.ScrollTo(first);
    }

    private static string Problem(SkipReason reason) => T(reason switch
    {
        SkipReason.SameTarget => Loc.NamedTwice, SkipReason.TargetExists => Loc.NameTaken, _ => Loc.InvalidName,
    });

    /// <summary>New name of every item shown, in the same order.</summary>
    private List<RenamePair> Names()
    {
        var groups = Shown();
        if (!OnFolders)
            return NameRules.NumberFiles(groups.Select(g => (g.Folder, g.Items)), FileFrom0.IsChecked == true ? 0 : 1,
                PadNone.IsChecked == true ? 0 : Pad2.IsChecked == true ? 2 : Pad3.IsChecked == true ? 3 : 1,
                FileSeparator.Text, PrefixCustom.IsChecked == true ? PrefixField.Text : null);
        List<IReadOnlyList<string>> items = [.. groups.Select(g => g.Items)];
        return SmartMode.IsChecked == true
            ? NameRules.SmartNumbers(items, SmartPrefix.Text, SmartSuffix.Text, CommonNone.IsChecked == true ? "" : CommonManual.IsChecked == true ? CommonField.Text : null)
            : NameRules.Sequential(items, FolderFrom1.IsChecked == true ? 1 : 0, FixedDigits, ResetPerGroup.IsChecked == true, KeepName.IsChecked == true,
                SeqPrefix.Text, SeqSuffix.Text, SeqSeparator.Text);
    }

    private async void PreviewClick(object sender, RoutedEventArgs e)
    {
        if (IsBusy) return;
        var names = Names();
        if (await Work("", null, _ => RenameBatch.Plan(names)) is not { } plan) return;
        _plan = plan;
        ShowLines(names);
        SetStatus(() => plan.Skipped.Count > 0 ? T(Loc.NameConflicts, plan.Skipped.Count)
            : plan.Renames.Count == 0 ? T("No names to change.") : T(Loc.WillRename, plan.Renames.Count));
        Log.Write($"[Batch Renamer] Preview: {plan.Renames.Count} to rename, {plan.Skipped.Count} conflicts");
        foreach (var s in plan.Skipped) Log.Write($"⚠ {s.Path} → {s.NewName} ({s.Reason})");
    }

    // ── Rename and undo ──────────────────────────────────────────

    /// <summary>Runs something in the background with the tab locked. Returns null when it was cancelled.</summary>
    /// <param name="total">Number of steps, if known.</param>
    private async Task<TResult?> Work<TResult>(string label, int? total, Func<CancellationToken, TResult> job) where TResult : class
    {
        using var work = _work = new CancellationTokenSource();
        SetEnabled(false);
        Bar.IsIndeterminate = total == null;
        Bar.Value = 0;
        Bar.Maximum = total ?? 1;
        ProgressText.Text = label;
        try
        {
            var task = Task.Run(() => job(work.Token), work.Token);
            // short work should not flicker
            if (await Task.WhenAny(task, Task.Delay(400)) != task) ProgressBox.Visibility = Visibility.Visible;
            return await task;
        }
        catch (OperationCanceledException) { return null; }
        finally
        {
            _work = null;
            Bar.IsIndeterminate = false;
            ProgressBox.Visibility = Visibility.Collapsed;
            SetEnabled(true);
        }
    }

    private void SetEnabled(bool on)
    {
        foreach (var c in new UIElement[] { FolderMode, FileMode, Zone, AddFolder, DeleteAll, Options }) c.IsEnabled = on;
        PreviewButton.IsEnabled = on && Groups.Count > 0;
        Apply.IsEnabled = on && _plan is { Skipped.Count: 0, Renames.Count: > 0 };
        Undo.IsEnabled = on && _done.Count > 0;
    }

    private void CancelClick(object sender, RoutedEventArgs e) => Stop();

    private async void ApplyClick(object sender, RoutedEventArgs e)
    {
        if (IsBusy || _plan is not { Skipped.Count: 0, Renames: { Count: > 0 } planned }) return;
        var windows = new ExplorerWindows(OnFolders ? planned.Select(p => p.Path) : []);
        var question = Counted(planned.Count, "items will be renamed") + (Loc.Language == "en" ? "." : "") + Notice(windows);
        if (MessageDialog.Show(Owner, "question", T("Rename Confirmation"), question, T("Rename"), T("Cancel")) != true) return;
        if (await Run(windows, planned.Count, (progress, cancel) => RenameBatch.Apply(planned, progress, cancel)) is not { } result) return;
        if (result.Done.Count > 0) _done = result.Done;
        Finish(result, RenameBatch.After(result), windows, "Rename");
    }

    private async void UndoClick(object sender, RoutedEventArgs e)
    {
        var done = _done;
        if (IsBusy || done.Count == 0) return;
        var after = RenameBatch.After(new(done, []));
        var windows = new ExplorerWindows(done.Where(p => Directory.Exists(after(p.Path))).Select(p => after(p.Path)));
        if (windows.Count > 0 && MessageDialog.Show(Owner, "question", T("Undo"), Notice(windows).Trim(), T("Undo"), T("Cancel")) != true) return;
        if (await Run(windows, done.Count, (progress, cancel) => RenameBatch.Undo(done, progress, cancel)) is not { } result) return;
        _done = RenameBatch.Remaining(done, result);
        Finish(result, RenameBatch.AfterUndo(result), windows, "Undo");
    }

    private static string Notice(ExplorerWindows windows) => windows.Count == 0 ? "" : "\n\n" + T(Loc.ExplorerMoves, windows.Count);

    private async Task<RenameResult?> Run(ExplorerWindows windows, int total, Func<IProgress<int>, CancellationToken, RenameResult> job)
    {
        var label = T("Renaming...");
        int last = 0;
        var progress = new Progress<int>(n =>
        {
            Bar.Value = n;
            ProgressText.Text = $"{label}  {n:N0} / {total:N0}";
        });
        // thousands of updates would only keep the window busy
        IProgress<int> thinned = new Thinned(n => { if (n == total || n - last >= Math.Max(1, total / 100)) { last = n; ((IProgress<int>)progress).Report(n); } });
        IsEnabled = false;
        try { await windows.MoveAway(); }
        finally { IsEnabled = true; }
        var result = await Work(label, total, cancel => job(thinned, cancel));
        if (result == null) windows.Return(folder => folder);
        return result;
    }

    private sealed class Thinned(Action<int> report) : IProgress<int> { public void Report(int value) => report(value); }

    private void Finish(RenameResult result, Func<string, string> moved, ExplorerWindows windows, string label)
    {
        windows.Return(moved);
        // either list may contain what the other one has renamed
        List<RenameGroup> Follow(List<RenameGroup> groups) => [.. groups.Select(g => new RenameGroup(moved(g.Folder), [.. g.Items.Select(moved)]))];
        (_folderGroups, _fileGroups) = (Follow(_folderGroups), Follow(_fileGroups));
        ClearPreview();
        Undo.IsEnabled = _done.Count > 0;

        string Text() => Counted(result.Done.Count, "items renamed");
        string Full() => label == "Undo" ? $"{T("Undo")}: {Text()}" : Text();
        SetStatus(() => Full());
        foreach (var p in result.Done) Log.Write($"  {Path.GetFileName(p.Path)} → {p.NewName}");
        foreach (var f in result.Failures) Log.Write($"  ✗ {f.Name}: {f.Message}");
        Log.Write($"[Batch Renamer] {label}: {result.Done.Count} done, {result.Failures.Count} failed");
        if (result.Failures.Count == 0) { MessageDialog.Show(Owner, "info", T("Done"), Full()); return; }
        var lines = string.Join('\n', result.Failures.Take(10).Select(f => $"  • {f.Name}: {f.Message}"));
        var more = result.Failures.Count > 10 ? $"\n… +{result.Failures.Count - 10}" : "";
        var note = label == "Undo" ? "" : "\n\n" + T("Failed items were not changed and are excluded from undo.");
        MessageDialog.Show(Owner, "warn", T("Partial Failure"), $"{Full()}\n\n{lines}{more}{note}");
    }
}
