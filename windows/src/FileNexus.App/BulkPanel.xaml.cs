using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using FileNexus.Core;
using Microsoft.Win32;

namespace FileNexus.App;

public partial class BulkPanel : UserControl, ITabPanel
{
    private static readonly (string, string) SplitKeys = ("do_auto", "max_auto");

    private CancellationTokenSource? _work;
    private Func<string> _status = () => T("Add files and start bulk fix.");

    public BulkPanel()
    {
        InitializeComponent();
        AppConfig.OutputDirChanged += (old, now) => { if (FolderField.Text.Trim() == old) FolderField.Text = now; };
        FileDrop.Attach(this, Zone, paths => !IsBusy && paths.Any(p => BulkFixer.IsText(p) || Directory.Exists(p)), Add);
    }

    public bool IsBusy => _work != null;
    public void Stop() => _work?.Cancel();

    private static string T(string source, params object[] args) => Loc.Tr("BulkFixerPanel", source, args);
    private Window Owner => Window.GetWindow(this);

    // ── Text ─────────────────────────────────────────────────────

    public void Retranslate()
    {
        Zone.Content = Loc.Tr("BulkFixerDropZone", "Drag files or folders here");
        Zone.Tag = Loc.Tr("BulkFixerDropZone", "TXT (*.txt) supported");
        AddFiles.Content = T("Add Files");
        AddFolder.Content = T("Add Folder");
        DeleteAll.Content = T("Delete All");
        DeleteButton.Content = T("Delete Selected");
        Up.Content = T("Up");
        Down.Content = T("Down");
        Files.SetHeaders(Loc.Tr("BulkFixerFileList", "Filename"), Loc.Tr("BulkFixerFileList", "Path"));
        OptionsTitle.Text = T("// Fix Options");
        Options.Retranslate(s => T(s));
        PreviewTitle.Text = Preview.Caption = T("// Preview");
        Preview.Hint = T("Select a file to preview");
        SaveTitle.Text = T("// Save Settings");
        SaveNote.Text = T("Saves with [Fixed] prefix. If no output folder is specified, saves alongside the original file.");
        FolderField.Tag = T("Empty = save beside source file");
        AutomationProperties.SetName(FolderField, SaveTitle.Text);
        Browse.Content = T("Select Folder");
        KeepFolders.Content = T("Preserve folder structure (when output folder is set)");
        Start.Content = T("Start Bulk Fix");
        StopButton.Content = T("Stop");
        ShowCount();
        Status.Text = _status();
    }

    private void SetStatus(Func<string> text)
    {
        _status = () => Loc.Plain(text());
        Status.Text = _status();
    }

    private void ShowCount() => Count.Text = T("%1 file(s)", Files.Rows.Count);

    // ── Settings (same keys as v1.x) ─────────────────────────────

    public void LoadSettings(JsonObject s)
    {
        FolderField.Text = AppConfig.Get(s, "out_dir", AppConfig.OutputDir);
        KeepFolders.IsChecked = AppConfig.Get(s, "keep_structure", false);
        Options.Load(s, novel: false, SplitKeys);
        FolderChanged(this, null);
    }

    public void SaveSettings(JsonObject s)
    {
        s["out_dir"] = FolderField.Text;
        s["keep_structure"] = KeepFolders.IsChecked == true;
        Options.Save(s, SplitKeys);
    }

    // ── List ─────────────────────────────────────────────────────

    private CancellationTokenSource Begin()
    {
        _work = new CancellationTokenSource();
        SetEnabled(false);
        return _work;
    }

    private void End()
    {
        _work = null;
        Bar.Visibility = Visibility.Hidden;
        SetEnabled(true);
    }

    private void SetEnabled(bool on)
    {
        foreach (var c in new UIElement[] { Zone, AddFiles, AddFolder, DeleteAll, DeleteButton, Up, Down, Options, FolderField, Browse, Start }) c.IsEnabled = on;
        Files.Locked = !on;
        StopButton.IsEnabled = !on;
        FolderChanged(this, null);
    }

    private void Warn(string message) => MessageDialog.Show(Owner, "warn", Loc.Tr("TextConverterPanel", "Warning"), message);

    private void AddFilesClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = T("Add Files"), Multiselect = true, Filter = "TXT|*.txt" };
        if (dialog.ShowDialog(Owner) == true) Add(dialog.FileNames);
    }

    private void AddFolderClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = T("Add Folder") };
        if (dialog.ShowDialog(Owner) == true) Add([dialog.FolderName]);
    }

    private async void Add(string[] paths)
    {
        if (IsBusy || paths.Length == 0) return;
        var known = Files.Rows.Select(r => r.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var before = _status;
        List<string>? found = null;
        using var work = Begin();
        try
        {
            var count = new Progress<int>(n => { if (IsBusy) SetStatus(() => T("Scanning... %1 found", n)); });
            found = await Task.Run(() => FileScanner.Scan(paths, p => BulkFixer.IsText(p) && (!BulkFixer.IsReport(p) || paths.Contains(p)), found: count, cancel: work.Token), work.Token);
        }
        catch (OperationCanceledException) { }
        finally
        {
            End();
            SetStatus(before);
        }
        if (found == null) return;
        var fresh = found.Where(known.Add).ToList();
        if (fresh.Count > 0)
        {
            Files.Append(fresh.Select(p => new FileRow(p)));
            Log.Write($"[Bulk Fixer] Added {fresh.Count} files (total {Files.Rows.Count})");
        }
        else if (found.Count == 0) Warn(T("No TXT files found in the folder."));
    }

    private void DeleteSelected(object? sender, RoutedEventArgs? e)
    {
        if (!IsBusy) Files.RemoveSelected();
    }

    private void DeleteAllClick(object sender, RoutedEventArgs e) => Files.Clear();
    private void UpClick(object sender, RoutedEventArgs e) => Files.Step(-1);
    private void DownClick(object sender, RoutedEventArgs e) => Files.Step(1);

    // ── Preview ──────────────────────────────────────────────────

    private string? _previewed;

    /// <summary>The beginning of the first selected file, to check that it is the right one and readable.</summary>
    private async void SelectionMoved()
    {
        var path = Files.SelectedRows.FirstOrDefault()?.Path;
        if (path == _previewed) return;
        _previewed = path;
        if (path == null) { Preview.Text = ""; return; }
        await Task.Delay(80);   // holding an arrow key must not read every file on the way
        if (path != _previewed) return;
        var read = await Task.Run(() => TextEncodings.ReadSafe(path));
        if (path != _previewed) return;
        Preview.Text = Beginning(read.Text ?? "");
        if (read.Lossy) Log.Write($"⚠ [Bulk Fixer] {Path.GetFileName(path)}: {read.TotalFailures} damaged characters ({read.Encoding})");
    }

    private static string Beginning(string text)
    {
        int end = 0;
        for (int line = 0; line < 80 && end < text.Length; line++)
            end = text.IndexOf('\n', end) is >= 0 and var next ? next + 1 : text.Length;
        return text[..Math.Min(end, 32768)];
    }

    // ── Output folder ────────────────────────────────────────────

    private void FolderChanged(object sender, TextChangedEventArgs? e) => KeepFolders.IsEnabled = !IsBusy && FolderField.Text.Trim().Length > 0;

    private void BrowseClick(object sender, RoutedEventArgs e)
    {
        var start = FolderField.Text.Trim() is { Length: > 0 } typed ? typed : AppConfig.OutputDir;
        var dialog = new OpenFolderDialog { Title = T("Select Folder"), InitialDirectory = Directory.Exists(start) ? start : "" };
        if (dialog.ShowDialog(Owner) == true) FolderField.Text = dialog.FolderName;
    }

    // ── Correct ──────────────────────────────────────────────────

    private void StopClick(object sender, RoutedEventArgs e)
    {
        Stop();
        StopButton.IsEnabled = false;
    }

    private async void StartClick(object sender, RoutedEventArgs e)
    {
        if (IsBusy) return;
        var files = Files.Rows.Select(r => r.Path).ToList();
        var folder = FolderField.Text.Trim();
        if (files.Count == 0) { Warn(T("No files to process.")); return; }
        if (folder.Length > 0 && !AppConfig.HasFolder(folder)) { Warn(Loc.Tr("TextConverterPanel", "Output folder does not exist.")); return; }

        bool keep = KeepFolders.IsChecked == true, overwrite = false;
        if (BulkFixer.CountExisting(files, folder, keep) is > 0 and var existing)
        {
            var answer = MessageDialog.Show(Owner, "question", Loc.Tr("TextConverterPanel", "Warning"), T(Loc.FilesExist, existing), T(Loc.KeepBoth), T(Loc.Overwrite));
            if (answer == null) return;
            overwrite = answer == false;
        }

        var options = Options.Value;
        using var work = Begin();
        Bar.Value = 0;
        Bar.Visibility = Visibility.Visible;
        SetStatus(() => T("⏳ Processing…"));
        Log.Write($"▶ [Bulk Fixer] {files.Count} files");
        IReadOnlyList<BulkFile> results;
        try
        {
            // reports can still arrive after the work is done
            var progress = new Progress<BulkProgress>(p =>
            {
                if (!IsBusy || p.Done == files.Count) return;
                Bar.Value = p.Percent;
                SetStatus(() => $"{Loc.Plain(T("⏳ Processing…"))}  {p.Done + 1} / {files.Count}\n{p.Name}");
            });
            results = await Task.Run(() => BulkFixer.Run(files, folder, keep, options, overwrite, s => Loc.Tr("FileNexusSuite", s), progress, work.Token));
        }
        finally { End(); }
        Report(results, files.Count, folder);
    }

    private void Report(IReadOnlyList<BulkFile> results, int total, string folder)
    {
        string Reason(BulkFile f) => f.Error ?? Loc.Tr("BulkFixerWorker", "Cannot read file with supported encodings");
        foreach (var f in results)
        {
            var name = Path.GetFileName(f.Source);
            Log.Write(f.Outcome switch
            {
                BulkOutcome.Fixed => $"  → {f.Saved}",
                BulkOutcome.Damaged => $"  ⚠ {f.Saved} ({f.Encoding}, {f.Damaged:N0} damaged)",
                BulkOutcome.Skipped => $"  ✗ {name}: skipped ({f.Encoding}, {f.Damaged:N0} damaged)",
                _ => $"  ✗ {name}: {Reason(f)}",
            });
        }

        List<BulkFile> Those(BulkOutcome outcome) => [.. results.Where(f => f.Outcome == outcome)];
        var (good, damaged, skipped, failed) = (Those(BulkOutcome.Fixed), Those(BulkOutcome.Damaged), Those(BulkOutcome.Skipped), Those(BulkOutcome.Failed));
        int saved = good.Count + damaged.Count;
        SetStatus(() => (results.Count < total ? T(Loc.Stopped, saved, total) : Loc.Plain(T("✔  Done — %1 file(s) processed", saved)))
            + (skipped.Count > 0 ? $"  {T("Skipped")} ×{skipped.Count}" : "")
            + (failed.Count > 0 ? $"  {T("Done (with errors)")} ×{failed.Count}" : ""));

        if (damaged.Count + skipped.Count + failed.Count > 0)
        {
            var parts = new List<string> { T("Normally processed: %1", good.Count) };
            void Add(string title, List<BulkFile> group, Func<BulkFile, string> detail)
            {
                if (group.Count == 0) return;
                parts.Add(T(title, group.Count) + "\n" + string.Join('\n', group.Take(5).Select(f => $"  • {Path.GetFileName(f.Source)}{detail(f)}"))
                    + (group.Count > 5 ? $"\n  … +{group.Count - 5}" : ""));
            }
            Add("Processed with warnings: %1 (encoding report generated)", damaged, f => $"  (� × {f.Damaged:N0})");
            Add("Skipped: %1 (review in Text Fixer recommended)", skipped, f => $"  (� × {f.Damaged:N0})");
            Add("Failed: %1 (check debug log)", failed, f => ": " + Reason(f));
            MessageDialog.Show(Owner, "warn", T("Correction Complete"), string.Join("\n\n", parts));
        }
        var target = folder.Length > 0 ? folder : Path.GetDirectoryName(results.Select(f => f.Saved ?? f.Report).FirstOrDefault(p => p != null));
        if (saved + skipped.Count > 0 && Directory.Exists(target)) ShownFolder.Open(target);
    }
}
