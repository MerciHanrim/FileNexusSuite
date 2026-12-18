using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using FileNexus.Core;
using Microsoft.Win32;

namespace FileNexus.App;

public partial class TagPanel : UserControl, ITabPanel
{
    private enum Mode { Remove, Add, Zeros }

    private Mode _mode = Mode.Remove;
    /// <summary>The user's choice while "remove leading zeros" has all extensions switched on.</summary>
    private bool? _allExtensionsBefore;
    private CancellationTokenSource? _work;
    private readonly LivePlan _live;
    /// <summary>What can be renamed now. Null while nothing can be said about it, and right after renaming.</summary>
    private RenamePlan? _plan;
    private IReadOnlyList<RenamePair> _done = [];
    /// <summary>Renamed files are being put into the list.</summary>
    private bool _finishing;
    /// <summary>Title and detail of the last result; null until there is one, and after something has changed.</summary>
    private Func<(string, string)>? _result;

    public TagPanel()
    {
        InitializeComponent();
        _live = new(Names, ShowPlan);
        (Files.Table.Status, Files.Table.StatusWidth) = (new DataTemplate(), 0);
        Files.Table.PathWidth = 150;
        Files.Table.Detail = (DataTemplate)Resources["NewName"];
        LabelChoices();
        FileDrop.Attach(this, Files.Zone, _ => !IsBusy, Add);
    }

    public bool IsBusy => _work != null;
    public void Stop() => _work?.Cancel();
    public RunBar Bar => Run;
    public bool Wants(string[] paths) => paths.Length > 0;
    public void Take(string[] paths) => Collect(paths, filter: false);

    private static string T(string source, params object[] args) => Loc.Tr("TagEditorPanel", source, args);
    private Window Owner => Window.GetWindow(this);

    // ── Text ─────────────────────────────────────────────────────

    private void LabelChoices()
    {
        ModeBox.SetItems(T("Remove Tag"), T("Add Tag"), T("Remove Leading Zeros"));
        FromBox.SetItems(T("Front"), T("Back"), T("Both"));
        PositionBox.SetItems(T("Before Name"), T("After Name"));
        FilterBox.SetItems(Loc.Tr("BatchRenamerPanel", "All Files"), Loc.Tr("BatchRenamerPanel", "Specific Extensions"));
    }

    public void Retranslate()
    {
        LabelChoices();
        Files.Retranslate();
        Files.Table.SetHeaders(Loc.Tr("_TagFileList", "Filename"), Loc.Tr("_TagFileList", "Path"), detail: T(Loc.NewName));
        Files.Table.SetEmptyNote(Loc.Tr("TagDropZone", "Drag files or folders here"), T(Loc.NamesAppear));
        TargetLabel.Text = T("Target Tag");
        TargetField.Tag = T("Empty = remove all [tags]");
        FromLabel.Text = T("Remove From");
        TagLabel.Text = T("Tag Value");
        TagField.Tag = T("Comma-separated tags");
        FormatLabel.Text = T("Tag Format");
        FormatHint.Text = T("e.g.  [tag]  @tag  #tag");
        PositionLabel.Text = T("Position");
        OptionsTitle.Text = T(Loc.Options);
        SkipExisting.Content = T("Skip if tag exists");
        ReplaceExisting.Content = T("Replace existing tag");
        SpaceAfter.Content = T("Space after tag");
        SpaceBefore.Content = T("Space before tag");
        ExampleTitle.Text = T(Loc.Example);
        FilterTitle.Text = T(Loc.FilesToAdd);
        ExtensionField.Tag = T("comma-separated");
        Subfolders.Content = T("Include Subfolders");
        foreach (var (field, name) in new (Control, string)[]
        {
            (ModeBox, "Tag Editor"), (TargetField, TargetLabel.Text), (FromBox, FromLabel.Text), (TagField, TagLabel.Text), (FormatField, FormatLabel.Text),
            (PositionBox, PositionLabel.Text), (FilterBox, FilterTitle.Text), (ExtensionField, T("Extensions")),
        }) AutomationProperties.SetName(field, name);
        ShowMode();
        _live.Changed();   // reasons in the list
        ShowState();
    }

    private void ShowMode()
    {
        static Visibility If(bool shown) => shown ? Visibility.Visible : Visibility.Collapsed;
        Run.SetLabels(T(_mode switch { Mode.Remove => "Apply Remove", Mode.Add => "Apply Add", _ => "Apply" }), T(Loc.Stop), "tag_line", T("Undo"), undoMeans: Loc.UndoNames);
        RemoveOptions.Visibility = If(_mode == Mode.Remove);
        AddOptions.Visibility = If(_mode == Mode.Add);
        ZeroOptions.Visibility = If(_mode == Mode.Zeros);
        ExtensionField.Visibility = If(!AllExtensions);
        FilterBox.IsEnabled = _mode != Mode.Zeros;
        // a named tag is removed wherever it stands
        FromBox.IsEnabled = TargetField.Text.Trim().Length == 0;
    }

    private void ShowState()
    {
        int n = Files.Table.Rows.Count;
        var (title, detail) = _result?.Invoke() ?? (n == 0 ? (T(Loc.AddFilesFirst), "")
            : _mode == Mode.Add && Tags.Count == 0 ? (T("Please enter a tag to add."), "")
            : _plan is { } plan ? (Summary(plan), plan.Skipped.Count == 0 ? "" : T(Loc.SomeSkipped, $"{plan.Skipped.Count:N0}"))
            : (T("%1 file(s)", $"{n:N0}"), ""));
        Run.SetText(title, detail);
        if (_result == null) (Run.Mark, Run.Results) = ("", []);
        Run.CanStart = _plan is { Renames.Count: > 0 };
        Run.CanUndo = _done.Count > 0;
    }

    private string Summary(RenamePlan plan) => plan.Renames.Count == 0 ? T("No files to change.") : T(_mode switch
    {
        Mode.Remove => "Tag removable in %1 file(s).", Mode.Add => "Tag addable to %1 file(s).", _ => "Leading zeros removable in %1 file(s).",
    }, $"{plan.Renames.Count:N0}");

    private void ModeChanged(object sender, SelectionChangedEventArgs e)
    {
        _mode = (Mode)ModeBox.SelectedIndex;
        if (_mode == Mode.Zeros)
        {
            _allExtensionsBefore ??= AllExtensions;
            AllExtensions = true;
        }
        else if (_allExtensionsBefore is { } before)
        {
            AllExtensions = before;
            _allExtensionsBefore = null;
        }
        OptionChanged(sender, e);
    }

    private bool AllExtensions { get => FilterBox.SelectedIndex == 0; set => FilterBox.SelectedIndex = value ? 0 : 1; }
    private void FilterChanged(object sender, SelectionChangedEventArgs e) => ShowMode();

    // ── Settings (same keys as v1.x) ─────────────────────────────

    public void LoadSettings(JsonObject s)
    {
        FromBox.SelectedIndex = AppConfig.Get(s, "rm_pos", "front") switch { "back" => 1, "both" => 2, _ => 0 };
        FormatField.Text = AppConfig.Get(s, "fmt", "") is { Length: > 0 } format ? format : "[{tag}]";
        TagField.Text = AppConfig.Get(s, "tagval", "");
        PositionBox.SelectedIndex = AppConfig.Get(s, "add_pos", "front") == "back" ? 1 : 0;
        SkipExisting.IsChecked = AppConfig.Get(s, "cb_skip", false);
        ReplaceExisting.IsChecked = AppConfig.Get(s, "cb_replace", false);
        SpaceAfter.IsChecked = AppConfig.Get(s, "cb_space_after", true);
        SpaceBefore.IsChecked = AppConfig.Get(s, "cb_space_before", true);
        Subfolders.IsChecked = AppConfig.Get(s, "cb_recursive", true);
        AllExtensions = AppConfig.Get(s, "cb_allext", false);
        ExtensionField.Text = AppConfig.Get(s, "ext", ExtensionField.Text);
        ModeBox.SelectedIndex = AppConfig.Get(s, "mode", "remove") switch { "add" => 1, "depad" => 2, _ => 0 };
        ShowMode();
    }

    public void SaveSettings(JsonObject s)
    {
        s["mode"] = _mode switch { Mode.Add => "add", Mode.Zeros => "depad", _ => "remove" };
        s["rm_pos"] = RemovePosition.ToString().ToLowerInvariant();
        s["fmt"] = FormatField.Text;
        s["tagval"] = TagField.Text;
        s["add_pos"] = PositionBox.SelectedIndex == 1 ? "back" : "front";
        s["cb_skip"] = SkipExisting.IsChecked == true;
        s["cb_replace"] = ReplaceExisting.IsChecked == true;
        s["cb_space_after"] = SpaceAfter.IsChecked == true;
        s["cb_space_before"] = SpaceBefore.IsChecked == true;
        s["cb_recursive"] = Subfolders.IsChecked == true;
        s["cb_allext"] = _allExtensionsBefore ?? AllExtensions;
        s["ext"] = ExtensionField.Text;
    }

    private TagPosition RemovePosition => FromBox.SelectedIndex switch { 1 => TagPosition.Back, 2 => TagPosition.Both, _ => TagPosition.Front };

    // ── List ─────────────────────────────────────────────────────

    private void Warn(string message) => MessageDialog.Show(Owner, "warn", T("Warning"), message);

    private void PickFiles()
    {
        var dialog = new OpenFileDialog { Title = T("Add Files"), Multiselect = true, Filter = "All Files|*.*" };
        if (dialog.ShowDialog(Owner) == true) Add(dialog.FileNames);
    }

    private void PickFolder()
    {
        var dialog = new OpenFolderDialog { Title = T("Add Folder"), Multiselect = true };
        if (dialog.ShowDialog(Owner) == true) Add(dialog.FolderNames);
    }

    private void Add(string[] paths) => Collect(paths, true);

    /// <param name="filter">Whether only files with the chosen extensions are wanted.</param>
    private async void Collect(string[] paths, bool filter)
    {
        if (IsBusy) return;
        var extensions = AllExtensions || !filter ? [] : SplitList(ExtensionField.Text).Select(x => "." + x.TrimStart('*', '.')).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var recursive = Subfolders.IsChecked == true;
        var found = new Progress<int>(n => { if (IsBusy) Run.SetText(T("Scanning... %1 found", $"{n:N0}")); });
        var files = await Work(cancel => FileScanner.Scan(paths, p => extensions.Count == 0 || extensions.Contains(Path.GetExtension(p)), recursive, found, cancel));
        if (files == null) return;
        var known = Files.Table.Rows.Select(r => r.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var fresh = files.Where(known.Add).Select(p => new RenameRow(p)).ToList();
        if (fresh.Count > 0) Files.Table.Append(fresh);
        if (files.Count == 0) Warn(T(extensions.Count == 0 ? Loc.NoFiles : Loc.NothingMatches, ExtensionField.Text));
        Log.Write($"[Tag Editor] Added {fresh.Count} files (total {Files.Table.Rows.Count})");
    }

    private static List<string> SplitList(string text) => [.. text.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Distinct()];
    private List<string> Tags => SplitList(TagField.Text);

    /// <summary>For a workflow, which only adds tags: shows the options for adding, with the cursor where the tags go.</summary>
    public void ShowAdding()
    {
        if (ModeBox.IsEnabled) ModeBox.SelectedIndex = (int)Mode.Add;
        Dispatcher.BeginInvoke(() => TagField.Focus(), System.Windows.Threading.DispatcherPriority.Input);
    }

    /// <summary>For a workflow: the rule that adds the tags entered here, whatever the mode shown, and how they will read. Null without tags.</summary>
    public (Func<string, string?> Rule, string Shown)? AddingTags
    {
        get
        {
            var tags = Tags;
            if (tags.Count == 0) return null;
            var format = FormatField.Text.Length > 0 ? FormatField.Text : "[{tag}]";
            var side = PositionBox.SelectedIndex == 1 ? TagPosition.Back : TagPosition.Front;
            var (replace, after, before) = (ReplaceExisting.IsChecked == true, SpaceAfter.IsChecked == true, SpaceBefore.IsChecked == true);
            return (n => NameRules.AddTags(n, tags, format, side, true, replace, after, before), string.Join(' ', tags.Select(t => format.Replace("{tag}", t))));
        }
    }

    // ── New names ────────────────────────────────────────────────

    private void ListChanged()
    {
        if (!_finishing) Renew();
    }

    private void ChoiceChanged(object sender, SelectionChangedEventArgs e) => OptionChanged(sender, e);

    private void OptionChanged(object sender, RoutedEventArgs e)
    {
        if (!IsInitialized) return;
        ShowMode();
        Renew();
    }

    /// <summary>The list always shows exactly what the button will do, so any change of files or options gives new names.</summary>
    private void Renew()
    {
        _result = null;
        if (Files.Table.Rows.Any(r => ((RenameRow)r).IsDone)) Files.Table.Replace(Files.Table.Rows.Select(r => new RenameRow(r.Path)));
        _live.Changed();
        ShowState();
    }

    private Func<List<RenamePair>> Names()
    {
        // a file that has its new name is left alone: adding a tag again would put it there twice
        var paths = Files.Table.Rows.Select(r => (r.Path, Done: ((RenameRow)r).IsDone)).ToList();
        var rule = Rule();
        return () => [.. paths.Select(p => new RenamePair(p.Path, (p.Done ? null : rule(Path.GetFileName(p.Path))) ?? Path.GetFileName(p.Path)))];
    }

    /// <summary>New name for a file name, or null when it stays as it is.</summary>
    private Func<string, string?> Rule()
    {
        if (_mode == Mode.Zeros) return NameRules.RemoveLeadingZeros;
        if (_mode == Mode.Remove)
        {
            var (position, target) = (RemovePosition, TargetField.Text.Trim());
            return n => NameRules.RemoveTag(n, position, target);
        }
        var tags = Tags;
        if (tags.Count == 0) return _ => null;
        var format = FormatField.Text.Length > 0 ? FormatField.Text : "[{tag}]";
        var side = PositionBox.SelectedIndex == 1 ? TagPosition.Back : TagPosition.Front;
        var (skip, replace, after, before) = (SkipExisting.IsChecked == true, ReplaceExisting.IsChecked == true, SpaceAfter.IsChecked == true, SpaceBefore.IsChecked == true);
        return n => NameRules.AddTags(n, tags, format, side, skip, replace, after, before);
    }

    private void ShowPlan(List<RenamePair> names, RenamePlan plan)
    {
        _plan = plan;
        var problems = plan.Skipped.ToDictionary(s => s.Path, s => s.Reason, StringComparer.OrdinalIgnoreCase);
        foreach (var (row, name) in Files.Table.Rows.Cast<RenameRow>().Zip(names))
            row.Show(name.NewName, problems.TryGetValue(row.Path, out var reason) ? RenameRow.Explain(reason) : null);
        ShowState();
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
        ModeBox.IsEnabled = Options.IsEnabled = on;
        Files.Locked = !on;
        Run.Busy = !on;
    }

    private async void Start()
    {
        // looks at the disk once more
        if (IsBusy || await _live.Now() is not { Renames: { Count: > 0 } planned } || IsBusy) return;
        if (!MessageDialog.Ask(Owner, T("Confirm"), T("Rename %1 file(s).\nContinue?", $"{planned.Count:N0}"))) return;
        var label = _mode switch { Mode.Remove => "Remove Tag", Mode.Add => "Add Tag", _ => "Remove Leading Zeros" };
        var steps = Run.StartSteps(planned.Count, T(label));
        if (await Work(cancel => RenameBatch.Apply(planned, steps, cancel)) is not { } result) return;
        if (result.Done.Count > 0) _done = result.Done;
        Finish(result, RenameBatch.After(result), planned.Count, label, true);
    }

    private async void Undo()
    {
        var done = _done;
        if (IsBusy || done.Count == 0) return;
        var steps = Run.StartSteps(done.Count, T("Undo"));
        if (await Work(cancel => RenameBatch.Undo(done, steps, cancel)) is not { } result) return;
        _done = RenameBatch.Remaining(done, result);   // can be tried again
        Finish(result, RenameBatch.AfterUndo(result), done.Count, "Undo", false);
    }

    private void Finish(RenameResult result, Func<string, string> moved, int total, string label, bool mark)
    {
        int count = result.Done.Count, seen = count + result.Failures.Count;
        // The same rule would go on from the new names, so they are left alone until something changes.
        // When something is left to do, it can be tried again at once: only for the files that were not renamed.
        var renamed = mark ? result.Done.Select(RenameBatch.Target).ToHashSet(StringComparer.OrdinalIgnoreCase) : [];
        mark &= count == total;
        _finishing = true;
        Files.Table.Replace([.. Files.Table.Rows.Select(r => moved(r.Path)).Select(p => new RenameRow(p) { IsDone = renamed.Contains(p) })]);
        _finishing = false;
        _live.Changed();
        if (mark)
        {
            _live.Hold();
            _plan = null;
        }
        _result = () => seen < total ? (T(Loc.Stopped, $"{seen:N0}", $"{total:N0}"), "")
            : (T("%1 file(s) %2 complete.", $"{count:N0}", T(label)), result.Failures.Count == 0 ? "" : $"{T(Loc.NotDone)} {result.Failures.Count:N0}");
        Run.Mark = count == 0 ? "bad" : count < total ? "caution" : "good";
        Run.Results = mark ? [.. result.Done.Select(RenameBatch.Target)] : [];
        ShowState();

        foreach (var p in result.Done) Log.Write($"  {Path.GetFileName(p.Path)} → {p.NewName}");
        foreach (var f in result.Failures) Log.Write($"  ✗ {f.Name}: {f.Message}");
        Log.Write($"[Tag Editor] {label}: {count} done, {result.Failures.Count} failed");
        if (result.Failures.Count == 0) return;
        var lines = string.Join('\n', result.Failures.Take(10).Select(f => $"  • {f.Name}: {f.Message}"));
        var more = result.Failures.Count > 10 ? $"\n… +{result.Failures.Count - 10}" : "";
        MessageDialog.Show(Owner, "warn", T("Done (with errors)"), $"{Run.Text}\n\n{lines}{more}");
    }
}
