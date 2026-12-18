using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using FileNexus.Core;
using Microsoft.VisualBasic.FileIO;
using Microsoft.Win32;

namespace FileNexus.App;

public partial class BulkPanel : UserControl, ITabPanel
{
    private static readonly (string, string) SplitKeys = ("do_auto", "max_auto");

    private CancellationTokenSource? _work;
    /// <summary>Title and detail of the last result; null until there is one, and after the list has changed.</summary>
    private Func<(string, string)>? _result;

    private readonly RowProgress<BulkFile> _progress;
    /// <summary>The corrected texts and reports of the last run, to take them back.</summary>
    private IReadOnlyList<string> _created = [];

    public BulkPanel()
    {
        InitializeComponent();
        AppConfig.OutputDirChanged += (old, now) => { if (Folder.Text == old) Folder.Text = now; };
        FileDrop.Attach(this, Files.Zone, paths => !IsBusy && paths.Any(p => BulkFixer.IsText(p) || Directory.Exists(p)), Add);
        _progress = new(Files.Table);
        Run.Looked += _progress.Show;
    }

    public bool IsBusy => _work != null;
    public void Stop() => _work?.Cancel();
    public RunBar Bar => Run;
    public bool Wants(string[] paths) => paths.Length > 0 && paths.All(BulkFixer.IsText);
    public void Take(string[] paths) => Add(paths);

    /// <summary>For a workflow: the options as they are set here.</summary>
    public (LineFixOptions Options, string Preset) FixChoice => (Options.Settings.Value, Options.Settings.Preset);

    private static string T(string source, params object[] args) => Loc.Tr("BulkFixerPanel", source, args);
    private Window Owner => Window.GetWindow(this);

    // ── Text ─────────────────────────────────────────────────────

    public void Retranslate()
    {
        Files.Retranslate();
        Files.Table.SetHeaders(Loc.Tr("BulkFixerFileList", "Filename"), Loc.Tr("BulkFixerFileList", "Path"), T(Loc.Status));
        Files.Table.SetEmptyNote(Loc.Tr("BulkFixerDropZone", "Drag files or folders here"), Loc.Tr("BulkFixerDropZone", "TXT (*.txt) supported"));
        Options.Retranslate(s => T(s));
        PreviewTitle.Text = Preview.Caption = Loc.Title(T("// Preview"));
        Preview.Hint = T("Select a file to preview");
        SaveTitle.Text = T(Loc.SaveFolder);
        SaveTitle.ToolTip = T("Saves with [Fixed] prefix. If no output folder is specified, saves alongside the original file.");
        Folder.SetLabels(SaveTitle.Text, T("Empty = save beside source file"));
        Loc.Label(KeepFolders, T("Preserve folder structure (when output folder is set)"));
        Run.SetLabels(T("Start Bulk Fix"), T("Stop"), "bulk_line");
        ShowState();
    }

    /// <summary>What the run bar says.</summary>
    private void ShowState()
    {
        int n = Files.Table.Rows.Count;
        var (title, detail) = _result?.Invoke() ?? (n == 0 ? T("Add files and start bulk fix.") : T(Loc.ReadyToStart, $"{n:N0}"), "");
        Run.SetText(title, detail);
        if (_result == null) (Run.Mark, Run.Results) = ("", []);
        Run.CanStart = n > 0;
        Run.CanUndo = _created.Count > 0;
    }

    private void ListChanged()
    {
        _result = null;
        ShowState();
    }

    // ── Settings (same keys as v1.x) ─────────────────────────────

    public void LoadSettings(JsonObject s)
    {
        Folder.Text = AppConfig.Get(s, "out_dir", AppConfig.TabFolder);
        KeepFolders.IsChecked = AppConfig.Get(s, "keep_structure", false);
        Options.Settings.Load(s, novel: false, SplitKeys);
        FolderChanged();
    }

    public void SaveSettings(JsonObject s)
    {
        AppConfig.KeepFolder(s, "out_dir", Folder.Text);
        s["keep_structure"] = KeepFolders.IsChecked == true;
        Options.Settings.Save(s, SplitKeys);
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
        SetEnabled(true);
        ShowState();
    }

    private void SetEnabled(bool on)
    {
        foreach (var c in new UIElement[] { Options, Folder }) c.IsEnabled = on;
        Files.Locked = !on;
        Run.Busy = !on;
        FolderChanged();
    }

    private void Warn(string message) => MessageDialog.Show(Owner, "warn", Loc.Tr("TextConverterPanel", "Warning"), message);

    private void PickFiles()
    {
        var dialog = new OpenFileDialog { Title = T("Add Files"), Multiselect = true, Filter = "TXT|*.txt" };
        if (dialog.ShowDialog(Owner) == true) Add(dialog.FileNames);
    }

    private void PickFolder()
    {
        var dialog = new OpenFolderDialog { Title = T("Add Folder") };
        if (dialog.ShowDialog(Owner) == true) Add([dialog.FolderName]);
    }

    private async void Add(string[] paths)
    {
        if (IsBusy || paths.Length == 0) return;
        var known = Files.Table.Rows.Select(r => r.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        List<string>? found = null;
        using var work = Begin();
        try
        {
            var count = new Progress<int>(n => { if (IsBusy) Run.SetText(T("Scanning... %1 found", $"{n:N0}")); });
            found = await Task.Run(() => FileScanner.Scan(paths, p => BulkFixer.IsText(p) && (!Earlier(p) || paths.Contains(p)), found: count, cancel: work.Token), work.Token);
        }
        catch (OperationCanceledException) { }
        finally { End(); }
        if (found == null) return;
        var fresh = found.Where(known.Add).ToList();
        if (fresh.Count > 0)
        {
            Files.Table.Append(fresh.Select(p => new BulkRow(p)));
            Log.Write($"[Bulk Fixer] Added {fresh.Count} files (total {Files.Table.Rows.Count})");
        }
        else if (found.Count == 0) Warn(T("No TXT files found in the folder."));
    }

    /// <summary>
    /// What an earlier run has left in a folder: a report, or a corrected text next to its source.
    /// Such a file is corrected again only when it is added by itself.
    /// </summary>
    public static bool Earlier(string path)
    {
        if (BulkFixer.IsReport(path)) return true;
        var name = Path.GetFileName(path);
        return name.StartsWith(BulkFixer.Prefix, StringComparison.Ordinal) && File.Exists(Path.Combine(Path.GetDirectoryName(path)!, name[BulkFixer.Prefix.Length..]));
    }

    // ── Preview ──────────────────────────────────────────────────

    private string? _previewed;

    /// <summary>The beginning of the first selected file, to check that it is the right one and readable.</summary>
    private async void SelectionMoved()
    {
        var path = Files.Table.SelectedRows.FirstOrDefault()?.Path;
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

    private void FolderChanged() => KeepFolders.IsEnabled = !IsBusy && Folder.Text.Length > 0;

    // ── Correct ──────────────────────────────────────────────────

    private async void Start()
    {
        if (IsBusy) return;
        var files = Files.Table.Rows.Select(r => r.Path).ToList();
        if (files.Count == 0) { Warn(T("No files to process.")); return; }
        if (!Folder.Ready()) return;
        var folder = Folder.Text;

        bool keep = KeepFolders.IsChecked == true, overwrite = false;
        if (BulkFixer.CountExisting(files, folder, keep) is > 0 and var existing)
        {
            var answer = MessageDialog.Show(Owner, "question", Loc.Tr("TextConverterPanel", "Warning"), T(Loc.FilesExist, existing), T(Loc.KeepBoth), T(Loc.Overwrite));
            if (answer == null) return;
            overwrite = answer == false;
        }

        var options = Options.Settings.Value;
        using var work = Begin();
        _result = null;
        _progress.Start();
        Run.StartProgress(files.Count, Path.GetFileName(files[0]));
        Log.Write($"▶ [Bulk Fixer] {files.Count} files");
        IReadOnlyList<BulkFile> results;
        try
        {
            results = await Task.Run(() => BulkFixer.Run(files, folder, keep, options, overwrite, s => Loc.Tr("FileNexusSuite", s), Run, work.Token, _progress.Finished));
        }
        finally
        {
            Run.EndProgress();
            _progress.End();
            End();
        }
        Report(results, files.Count, folder);
    }

    private void Report(IReadOnlyList<BulkFile> results, int total, string folder)
    {
        foreach (var f in results)
        {
            var name = Path.GetFileName(f.Source);
            Log.Write(f.Outcome switch
            {
                BulkOutcome.Fixed => $"  → {f.Saved}",
                BulkOutcome.Damaged => $"  ⚠ {f.Saved} ({f.Encoding}, {f.Damaged:N0} damaged)",
                BulkOutcome.Skipped => $"  ✗ {name}: skipped ({f.Encoding}, {f.Damaged:N0} damaged)",
                _ => $"  ✗ {name}: {BulkRow.Reason(f)}",
            });
        }

        List<BulkFile> Those(BulkOutcome outcome) => [.. results.Where(f => f.Outcome == outcome)];
        var (good, damaged, skipped, failed) = (Those(BulkOutcome.Fixed), Those(BulkOutcome.Damaged), Those(BulkOutcome.Skipped), Those(BulkOutcome.Failed));
        int saved = good.Count + damaged.Count;
        _result = () => (results.Count < total ? T(Loc.Stopped, $"{saved:N0}", $"{total:N0}") : Loc.Plain(T("✔  Done — %1 file(s) processed", $"{saved:N0}")),
            string.Join("  ·  ", new[] { (damaged.Count, Loc.WithDamage), (skipped.Count, "Skipped"), (failed.Count, Loc.NotDone) }
                .Where(x => x.Item1 > 0).Select(x => $"{T(x.Item2)} {x.Item1:N0}")));
        Run.Mark = saved == 0 ? "bad" : saved < total || damaged.Count > 0 ? "caution" : "good";
        Run.Results = [.. good.Concat(damaged).Select(f => f.Saved!)];
        // reports about damaged files count as well
        string[] written = [.. results.Select(f => f.Saved ?? f.Report).OfType<string>()];
        string[] made = [.. results.SelectMany(f => new[] { f.Saved, f.Report }).OfType<string>()];
        if (made.Length > 0) _created = made;
        if (written.Length > 0) Run.Shown = written.Length == 1 ? written[0] : folder.Length > 0 ? folder : Path.GetDirectoryName(written[0])!;
        ShowState();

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
            Add("Failed: %1 (check debug log)", failed, f => ": " + BulkRow.Reason(f));
            MessageDialog.Show(Owner, "warn", T("Correction Complete"), string.Join("\n\n", parts));
        }
    }

    /// <summary>Sends what the last run has made to the recycle bin. The source files were never changed.</summary>
    private void Undo()
    {
        if (IsBusy || _created.Count == 0) return;
        int deleted = 0;
        List<string> left = [], errors = [];
        foreach (var path in _created)
            try
            {
                if (File.Exists(path)) FileSystem.DeleteFile(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
                deleted++;
            }
            catch (Exception x) when (x is IOException or UnauthorizedAccessException or OperationCanceledException)
            {
                if (File.Exists(path)) left.Add(path);
                errors.Add($"  • {Path.GetFileName(path)}: {x.Message}");
            }
        _created = left;
        foreach (var row in Files.Table.Rows.Cast<BulkRow>()) row.Result = null;
        _result = () => (Loc.Tr("TextConverterPanel", "%1 file(s) %2 complete.", deleted, Loc.Tr("TextConverterPanel", "Undo")), "");
        (Run.Mark, Run.Results) = (errors.Count > 0 ? "caution" : "good", []);
        ShowState();
        Log.Write($"↩ [Bulk Fixer] Undo — {deleted} files deleted, {errors.Count} failed");
        if (errors.Count > 0)
            MessageDialog.Show(Owner, "warn", Loc.Tr("TextConverterPanel", "Undo"),
                $"{Loc.Tr("TextConverterPanel", "Done (with errors)")} ×{errors.Count}\n{string.Join('\n', errors.Take(10))}");
    }
}
