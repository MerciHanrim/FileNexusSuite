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
    private IReadOnlyList<RenamePair> _planned = [];
    private IReadOnlyList<RenamePair> _done = [];
    private Func<string> _status = () => T("Add files then click Preview.");

    public TagPanel()
    {
        InitializeComponent();
        FileDrop.Attach(this, Zone, _ => !IsBusy, Add);
    }

    public bool IsBusy => _work != null;
    public void Stop() => _work?.Cancel();

    private static string T(string source, params object[] args) => Loc.Tr("TagEditorPanel", source, args);
    private Window Owner => Window.GetWindow(this);

    // ── Text ─────────────────────────────────────────────────────

    public void Retranslate()
    {
        RemoveMode.Content = T("Remove Tag");
        AddMode.Content = T("Add Tag");
        ZeroMode.Content = T("Remove Leading Zeros");
        Zone.Content = Loc.Tr("TagDropZone", "Drag files or folders here");
        Zone.Tag = Loc.Tr("TagDropZone", "Click to open folder selection");
        AddFiles.Content = T("Add Files");
        AddFolder.Content = T("Add Folder");
        DeleteAll.Content = T("Delete All");
        DeleteButton.Content = T("Delete Selected");
        Files.SetHeaders(Loc.Tr("_TagFileList", "Filename"), Loc.Tr("_TagFileList", "Path"));
        FilterTitle.Text = T("// Filter Settings");
        ExtensionLabel.Text = T("Extensions");
        ExtensionHint.Text = T("comma-separated");
        Subfolders.Content = T("Include Subfolders");
        AllExtensions.Content = T("All Extensions");

        TargetLabel.Text = T("Target Tag");
        TargetField.Tag = T("Empty = remove all [tags]");
        FromLabel.Text = T("Remove From");
        FromFront.Content = T("Front");
        FromBack.Content = T("Back");
        FromBoth.Content = T("Both");
        FormatLabel.Text = T("Tag Format");
        FormatHint.Text = T("e.g.  [tag]  @tag  #tag");
        TagLabel.Text = T("Tag Value");
        TagField.Tag = T("Comma-separated tags");
        PositionLabel.Text = T("Position");
        BeforeName.Content = T("Before Name");
        AfterName.Content = T("After Name");
        SkipExisting.Content = T("Skip if tag exists");
        ReplaceExisting.Content = T("Replace existing tag");
        SpaceAfter.Content = T("Space after tag");
        SpaceBefore.Content = T("Space before tag");
        Table.SetHeaders(Loc.Tr("_TagPreviewTree", "Folder"), Loc.Tr("_TagPreviewTree", "Original Name"), Loc.Tr("_TagPreviewTree", "New Name"));
        PreviewButton.Content = T("Preview");
        Undo.Content = T("Undo");
        foreach (var (field, name) in new[] { (ExtensionField, ExtensionLabel.Text), (TargetField, TargetLabel.Text), (FormatField, FormatLabel.Text), (TagField, TagLabel.Text) })
            AutomationProperties.SetName(field, name);
        ShowMode();
        ShowCounts();
        Status.Text = _status();
    }

    private void SetStatus(Func<string> text)
    {
        _status = text;
        Status.Text = _status();
    }

    private void ShowCounts()
    {
        Count.Text = T("%1 file(s)", Files.Rows.Count);
        Total.Text = _planned.Count > 0 ? T("Total: %1", _planned.Count) : "";
    }

    private void ShowMode()
    {
        Apply.Content = T(_mode switch { Mode.Remove => "Apply Remove", Mode.Add => "Apply Add", _ => "Apply" });
        RemoveOptions.Visibility = _mode == Mode.Remove ? Visibility.Visible : Visibility.Collapsed;
        AddOptions.Visibility = _mode == Mode.Add ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ModeChecked(object sender, RoutedEventArgs e)
    {
        if (!IsInitialized) return;
        _mode = sender == RemoveMode ? Mode.Remove : sender == AddMode ? Mode.Add : Mode.Zeros;
        if (_mode == Mode.Zeros)
        {
            _allExtensionsBefore ??= AllExtensions.IsChecked == true;
            AllExtensions.IsChecked = true;
        }
        else if (_allExtensionsBefore is { } before)
        {
            AllExtensions.IsChecked = before;
            _allExtensionsBefore = null;
        }
        ShowMode();
        ClearPreview();
    }

    private void AllExtensionsChanged(object sender, RoutedEventArgs e) => ExtensionField.IsEnabled = AllExtensions.IsChecked != true;

    // ── Settings (same keys as v1.x) ─────────────────────────────

    public void LoadSettings(JsonObject s)
    {
        (AppConfig.Get(s, "rm_pos", "front") switch { "back" => FromBack, "both" => FromBoth, _ => FromFront }).IsChecked = true;
        FormatField.Text = AppConfig.Get(s, "fmt", "") is { Length: > 0 } format ? format : "[{tag}]";
        TagField.Text = AppConfig.Get(s, "tagval", "");
        (AppConfig.Get(s, "add_pos", "front") == "back" ? AfterName : BeforeName).IsChecked = true;
        SkipExisting.IsChecked = AppConfig.Get(s, "cb_skip", false);
        ReplaceExisting.IsChecked = AppConfig.Get(s, "cb_replace", false);
        SpaceAfter.IsChecked = AppConfig.Get(s, "cb_space_after", true);
        SpaceBefore.IsChecked = AppConfig.Get(s, "cb_space_before", true);
        Subfolders.IsChecked = AppConfig.Get(s, "cb_recursive", true);
        AllExtensions.IsChecked = AppConfig.Get(s, "cb_allext", false);
        ExtensionField.Text = AppConfig.Get(s, "ext", ExtensionField.Text);
        (AppConfig.Get(s, "mode", "remove") switch { "add" => AddMode, "depad" => ZeroMode, _ => RemoveMode }).IsChecked = true;
    }

    public void SaveSettings(JsonObject s)
    {
        s["mode"] = _mode switch { Mode.Add => "add", Mode.Zeros => "depad", _ => "remove" };
        s["rm_pos"] = RemovePosition.ToString().ToLowerInvariant();
        s["fmt"] = FormatField.Text;
        s["tagval"] = TagField.Text;
        s["add_pos"] = AfterName.IsChecked == true ? "back" : "front";
        s["cb_skip"] = SkipExisting.IsChecked == true;
        s["cb_replace"] = ReplaceExisting.IsChecked == true;
        s["cb_space_after"] = SpaceAfter.IsChecked == true;
        s["cb_space_before"] = SpaceBefore.IsChecked == true;
        s["cb_recursive"] = Subfolders.IsChecked == true;
        s["cb_allext"] = _allExtensionsBefore ?? AllExtensions.IsChecked == true;
        s["ext"] = ExtensionField.Text;
    }

    private TagPosition RemovePosition => FromBack.IsChecked == true ? TagPosition.Back : FromBoth.IsChecked == true ? TagPosition.Both : TagPosition.Front;

    // ── List ─────────────────────────────────────────────────────

    private void Warn(string message) => MessageDialog.Show(Owner, "warn", T("Warning"), message);

    private void AddFilesClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = T("Add Files"), Multiselect = true, Filter = "All Files|*.*" };
        if (dialog.ShowDialog(Owner) == true) Add(dialog.FileNames);
    }

    private void AddFolderClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = T("Add Folder"), Multiselect = true };
        if (dialog.ShowDialog(Owner) == true) Add(dialog.FolderNames);
    }

    private async void Add(string[] paths)
    {
        if (IsBusy) return;
        var extensions = AllExtensions.IsChecked == true ? [] : SplitList(ExtensionField.Text).Select(x => "." + x.TrimStart('*', '.')).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var recursive = Subfolders.IsChecked == true;
        ScanText.Text = "";
        ScanBox.Visibility = Visibility.Visible;
        var found = new Progress<int>(n => ScanText.Text = T("Scanning... %1 found", n));
        var files = await Work(cancel => FileScanner.Scan(paths, p => extensions.Count == 0 || extensions.Contains(Path.GetExtension(p)), recursive, found, cancel));
        ScanBox.Visibility = Visibility.Collapsed;
        if (files == null) return;
        var known = Files.Rows.Select(r => r.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var fresh = files.Where(known.Add).Select(p => new FileRow(p)).ToList();
        if (fresh.Count > 0) Files.Append(fresh);
        if (files.Count == 0) Warn(T(extensions.Count == 0 ? Loc.NoFiles : Loc.NothingMatches, ExtensionField.Text));
        Log.Write($"[Tag Editor] Added {fresh.Count} files (total {Files.Rows.Count})");
    }

    private static List<string> SplitList(string text) => [.. text.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Distinct()];

    private void FilesChanged()
    {
        ClearPreview();
        ShowCounts();
    }

    private void DeleteSelected(object? sender, RoutedEventArgs? e)
    {
        if (!IsBusy) Files.RemoveSelected();
    }

    private void DeleteAllClick(object sender, RoutedEventArgs e) => Files.Clear();

    // ── Preview ──────────────────────────────────────────────────

    /// <summary>The preview always shows exactly what "apply" will do, so any change of files or options removes it.</summary>
    private void ClearPreview()
    {
        if (_planned.Count > 0) ShowPlan([]);
        SetStatus(() => T("Add files then click Preview."));
    }

    private void ShowPlan(IReadOnlyList<RenamePair> renames)
    {
        _planned = renames;
        Table.Show(renames);
        Apply.IsEnabled = renames.Count > 0;
        ShowCounts();
    }

    private void OptionChanged(object sender, RoutedEventArgs e)
    {
        if (IsInitialized) ClearPreview();
    }

    private void TargetChanged(object sender, TextChangedEventArgs e)
    {
        // a named tag is removed wherever it stands
        RemoveFrom.IsEnabled = TargetField.Text.Trim().Length == 0;
        OptionChanged(sender, e);
    }

    private Func<string, string?>? Rule()
    {
        if (_mode == Mode.Zeros) return NameRules.RemoveLeadingZeros;
        if (_mode == Mode.Remove)
        {
            var (position, target) = (RemovePosition, TargetField.Text.Trim());
            return n => NameRules.RemoveTag(n, position, target);
        }
        var tags = SplitList(TagField.Text);
        if (tags.Count == 0) { Warn(T("Please enter a tag to add.")); return null; }
        var format = FormatField.Text.Length > 0 ? FormatField.Text : "[{tag}]";
        var side = AfterName.IsChecked == true ? TagPosition.Back : TagPosition.Front;
        var (skip, replace, after, before) = (SkipExisting.IsChecked == true, ReplaceExisting.IsChecked == true, SpaceAfter.IsChecked == true, SpaceBefore.IsChecked == true);
        return n => NameRules.AddTags(n, tags, format, side, skip, replace, after, before);
    }

    private async void PreviewClick(object sender, RoutedEventArgs e)
    {
        if (IsBusy) return;
        if (Files.Rows.Count == 0) { Warn(T("No files added.")); return; }
        if (Rule() is not { } rule) return;
        var paths = Files.Rows.Select(r => r.Path).ToList();
        var mode = _mode;
        if (await Work(_ => RenameBatch.Plan(paths, rule)) is not { } plan) return;
        ShowPlan(plan.Renames);
        foreach (var s in plan.Skipped) Log.Write($"⚠ [Tag Editor] Skipped: {Path.GetFileName(s.Path)} → {s.NewName} ({s.Reason})");
        SetStatus(() => Summary(plan, mode));
    }

    private static string Summary(RenamePlan plan, Mode mode)
    {
        int n = plan.Renames.Count;
        var text = n == 0 ? T("No files to change.") : T(mode switch
        {
            Mode.Remove => "Tag removable in %1 file(s).", Mode.Add => "Tag addable to %1 file(s).", _ => "Leading zeros removable in %1 file(s).",
        }, n);
        if (plan.Skipped.Count == 0) return text;
        var samples = plan.Skipped.Take(3).Select(s => $"'{s.NewName}' — {T(s.Reason switch
        {
            SkipReason.SameTarget => "Duplicate destination within batch", SkipReason.TargetExists => "Destination file already exists", _ => Loc.InvalidName,
        })}");
        return $"{text}  ({T("%1 skipped", plan.Skipped.Count)}: {string.Join(" / ", samples)}{(plan.Skipped.Count > 3 ? $" / +{plan.Skipped.Count - 3}" : "")})";
    }

    // ── Rename and undo ──────────────────────────────────────────

    /// <summary>Runs something in the background with the tab locked. Returns null when it was cancelled.</summary>
    private async Task<TResult?> Work<TResult>(Func<CancellationToken, TResult> job) where TResult : class
    {
        using var work = _work = new CancellationTokenSource();
        SetEnabled(false);
        try { return await Task.Run(() => job(work.Token), work.Token); }
        catch (OperationCanceledException) { return null; }
        finally
        {
            _work = null;
            SetEnabled(true);
        }
    }

    private void SetEnabled(bool on)
    {
        foreach (var c in new UIElement[]
        {
            RemoveMode, AddMode, ZeroMode, Zone, AddFiles, AddFolder, DeleteAll, DeleteButton, Subfolders, AllExtensions, RemoveOptions, AddOptions, PreviewButton,
        }) c.IsEnabled = on;
        ExtensionField.IsEnabled = on && AllExtensions.IsChecked != true;
        Files.Locked = !on;
        Apply.IsEnabled = on && _planned.Count > 0;
        Undo.IsEnabled = on && _done.Count > 0;
    }

    private async void ApplyClick(object sender, RoutedEventArgs e)
    {
        var planned = _planned;
        if (IsBusy || planned.Count == 0) return;
        if (!MessageDialog.Ask(Owner, T("Confirm"), T("Rename %1 file(s).\nContinue?", planned.Count))) return;
        var label = _mode switch { Mode.Remove => "Remove Tag", Mode.Add => "Add Tag", _ => "Remove Leading Zeros" };
        if (await Work(_ => RenameBatch.Apply(planned)) is not { } result) return;
        if (result.Done.Count > 0) _done = result.Done;
        Files.Clear();
        Report(result, label);
    }

    private async void UndoClick(object sender, RoutedEventArgs e)
    {
        var done = _done;
        if (IsBusy || done.Count == 0) return;
        if (await Work(_ => RenameBatch.Undo(done)) is not { } result) return;
        _done = RenameBatch.Remaining(done, result);   // can be tried again
        ClearPreview();
        Report(result, "Undo");
    }

    private void Report(RenameResult result, string label)
    {
        Undo.IsEnabled = _done.Count > 0;
        string Text() => T("%1 file(s) %2 complete.", result.Done.Count, T(label));
        SetStatus(Text);
        foreach (var p in result.Done) Log.Write($"  {Path.GetFileName(p.Path)} → {p.NewName}");
        foreach (var f in result.Failures) Log.Write($"  ✗ {f.Name}: {f.Message}");
        Log.Write($"[Tag Editor] {label}: {result.Done.Count} done, {result.Failures.Count} failed");
        if (result.Failures.Count == 0) { MessageDialog.Show(Owner, "info", T("Done"), Text()); return; }
        var lines = string.Join('\n', result.Failures.Take(10).Select(f => $"  • {f.Name}: {f.Message}"));
        var more = result.Failures.Count > 10 ? $"\n… +{result.Failures.Count - 10}" : "";
        MessageDialog.Show(Owner, "warn", T("Done (with errors)"), $"{Text()}\n\n{lines}{more}");
    }
}
