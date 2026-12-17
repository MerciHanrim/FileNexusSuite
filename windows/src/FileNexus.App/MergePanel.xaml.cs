using System.Diagnostics;
using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using FileNexus.Core;
using Microsoft.VisualBasic.FileIO;
using Microsoft.Win32;

namespace FileNexus.App;

public partial class MergePanel : UserControl, ITabPanel
{
    /// <summary>Setting value and its label in the translation files.</summary>
    private static readonly (string Key, string Label)[] Encodings =
    [
        ("UTF-8", "UTF-8"), ("UTF-8-BOM", "UTF-8-BOM (Excel compatible)"), ("EUC-KR", "EUC-KR (Korean)"), ("CP949", "CP949 (Korean Windows)"),
        ("UTF-16", "UTF-16"), ("Shift-JIS", "Shift-JIS (Japanese)"), ("GBK", "GBK (Simplified Chinese)"), ("Big5", "Big5 (Traditional Chinese)"),
    ];

    private CancellationTokenSource? _work;
    private Func<string> _status = () => T("Ready");
    private string _saveDir = "";
    private string? _savedFile;
    private string _recommended = "UTF-8";

    public MergePanel()
    {
        InitializeComponent();
        FileDrop.Attach(this, Zone, _ => !IsBusy, Add);
    }

    private IEnumerable<MergeRow> Rows => Files.Rows.Cast<MergeRow>();

    public bool IsBusy => _work != null;
    public void Stop() => _work?.Cancel();

    private static string T(string source, params object[] args) => Loc.Tr("TextMergerPanel", source, args);
    private Window Owner => Window.GetWindow(this);

    // ── Text ─────────────────────────────────────────────────────

    public void Retranslate()
    {
        Zone.Content = T("Drag files or folders here");
        Zone.Tag = "txt · md · csv · docx · pdf · xlsx · hwpx " + T("supported");
        AddFiles.Content = T("Add Files");
        AddFolder.Content = T("Add Folder");
        DeleteAll.Content = T("Delete All");
        DeleteButton.Content = T("Delete Selected");
        Up.Content = T("Up");
        Down.Content = T("Down");
        Files.SetHeaders(Loc.Tr("MergeFileTree", "Filename"), Loc.Tr("MergeFileTree", "Path"));
        SaveTitle.Text = T("// Save Settings");
        EncodingLabel.Text = T("Save Encoding:");
        AutomationProperties.SetName(EncodingBox, EncodingLabel.Text);
        var selected = Math.Max(0, EncodingBox.SelectedIndex);
        EncodingBox.ItemsSource = Encodings.Select(e => T(e.Label)).ToList();
        EncodingBox.SelectedIndex = selected;
        Apply.Content = T("Apply");
        PathLabel.Text = T("Save Path:");
        Browse.Content = T("Select Path");
        Reset.Content = T("Reset");
        Separator.Content = T("Insert File Separator");
        Merge.Content = T("Merge && Save");
        Undo.Content = T("Undo");
        ShowSaveDir();
        ShowSelection();
        ShowSummary();
        Status.Text = _status();
    }

    private void SetStatus(Func<string> text)
    {
        _status = () => Loc.Plain(text());
        Status.Text = _status();
    }

    private void ShowSaveDir() => PathText.Text = _saveDir.Length > 0 ? _saveDir : T("No save path specified");

    /// <summary>Line count and encoding recommendation for the current list.</summary>
    private void ShowSummary()
    {
        int count = Files.Rows.Count;
        Stats.Text = T("%1 files | %2 lines total", count, Rows.Sum(r => (long)r.File.Lines).ToString("N0"));
        _recommended = TextMerger.RecommendEncoding(Rows.Select(r => r.File));
        Hint.Text = count == 0 ? T("If unsure, select UTF-8") : Loc.Plain(T("💡 Recommended: %1", _recommended));
        Apply.Visibility = count == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    // ── Settings (same keys as v1.x) ─────────────────────────────

    public void LoadSettings(JsonObject s)
    {
        var dir = AppConfig.Get(s, "save_dir", "");
        if (Directory.Exists(dir)) { _saveDir = dir; ShowSaveDir(); }
        var key = AppConfig.Get(s, "combo_enc", "UTF-8");
        EncodingBox.SelectedIndex = Math.Max(0, Array.FindIndex(Encodings, e => e.Key == key));
        Separator.IsChecked = AppConfig.Get(s, "sep_check", false);
    }

    public void SaveSettings(JsonObject s)
    {
        s["save_dir"] = _saveDir;
        s["combo_enc"] = Encodings[EncodingBox.SelectedIndex].Key;
        s["sep_check"] = Separator.IsChecked == true;
    }

    // ── List ─────────────────────────────────────────────────────

    private void ShowSelection()
    {
        static string Short(string s) => s.Length <= 20 ? s : s[..19] + "…";
        var names = Files.SelectedRows.Select(r => r.Name).ToList();
        SelectionText.Text = names.Count switch
        {
            0 => T("Selected: None"),
            1 => T("Selected: %1", names[0]),
            _ => T("%1 files selected: %2%3", names.Count, string.Join(", ", names.Take(2).Select(Short)), names.Count > 2 ? $" +{names.Count - 2}" : ""),
        };
    }

    private void AddFilesClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = T("Add Files"), Multiselect = true,
            Filter = $"Supported Files|{string.Join(';', TextMerger.SupportedExtensions.Select(x => "*" + x))}|All Files|*.*",
        };
        if (dialog.ShowDialog(Owner) == true) Add(dialog.FileNames);
    }

    private void AddFolderClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = T("Add Folder") };
        if (dialog.ShowDialog(Owner) == true) Add([dialog.FolderName]);
    }

    private async void Add(IReadOnlyList<string> paths)
    {
        if (IsBusy || paths.Count == 0) return;
        var known = Files.Rows.Select(r => r.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        using var work = Begin();
        ScanBox.Visibility = Visibility.Visible;
        ScanBar.Value = 0;
        ScanText.Text = "";
        var found = new Progress<int>(n => ScanText.Text = T("Scanning... %1 found", n));
        IProgress<int> percent = new Progress<int>(p => ScanBar.Value = p);
        FolderScan? scan = null;
        List<MergeRow> added = [];
        try
        {
            (scan, added) = await Task.Run(() =>
            {
                var s = TextMerger.Scan(paths, found, work.Token);
                var fresh = s.Files.Where(f => !known.Contains(f)).ToList();
                var rows = new List<MergeRow>(fresh.Count);
                int last = -1;
                for (int i = 0; i < fresh.Count; i++)
                {
                    work.Token.ThrowIfCancellationRequested();
                    rows.Add(new MergeRow(TextMerger.Inspect(fresh[i])));
                    int p = (i + 1) * 100 / fresh.Count;
                    if (p != last) percent.Report(last = p);
                }
                return (s, rows);
            }, work.Token);
        }
        catch (OperationCanceledException) { }
        finally
        {
            ScanBox.Visibility = Visibility.Collapsed;
            End();
        }
        if (scan == null) return;

        if (added.Count > 0)
        {
            Files.Append(added);
            SetStatus(() => T("%1 file(s) added (encoding auto-detected)", added.Count));
            Log.Write($"[Text Merger] Added {added.Count} files (total {Files.Rows.Count})");
        }
        if (scan.LegacyHwp > 0)
        {
            Log.Write($"⚠ [Text Merger] Skipped {scan.LegacyHwp} legacy HWP files");
            MessageDialog.Show(Owner, "warn", T("HWP (legacy) files are not supported"),
                T("%1 legacy HWP file(s) detected and skipped.\n\nPlease open the file in Hancom Office and use <b>Save As → HWPX</b>, then try again.\n\nText Merger only supports the HWPX format (KS X 6101 OWPML standard).", scan.LegacyHwp), rich: true);
        }
        else if (scan.Files.Count == 0)
            MessageDialog.Show(Owner, "warn", T("Warning"), T("No supported files found in folder.\nSupported: txt · md · csv · docx · pdf · xlsx · hwpx, etc."));
    }

    private void DeleteSelected(object? sender, RoutedEventArgs? e)
    {
        if (!IsBusy && Files.RemoveSelected() is > 0 and var n) SetStatus(() => T("%1 file(s) removed", n));
    }

    private void DeleteAllClick(object sender, RoutedEventArgs e)
    {
        if (Files.Rows.Count == 0 || !MessageDialog.Ask(Owner, T("Confirm"), T("Remove all files from the list?"))) return;
        Files.Clear();
        SetStatus(() => T("All files cleared"));
    }

    private void UpClick(object sender, RoutedEventArgs e) => Files.Step(-1);
    private void DownClick(object sender, RoutedEventArgs e) => Files.Step(1);

    // ── Save settings ────────────────────────────────────────────

    private void ApplyRecommendation(object sender, RoutedEventArgs e)
    {
        EncodingBox.SelectedIndex = Array.FindIndex(Encodings, x => x.Key == _recommended);
        Log.Write($"[Text Merger] Recommended encoding applied: {_recommended}");
    }

    private void BrowseClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = T("Select Path"), InitialDirectory = _saveDir };
        if (dialog.ShowDialog(Owner) != true) return;
        _saveDir = dialog.FolderName;
        ShowSaveDir();
        SetStatus(() => T("Save path set: %1", _saveDir));
    }

    private void ResetClick(object sender, RoutedEventArgs e)
    {
        _saveDir = "";
        ShowSaveDir();
        SetStatus(() => T("Save path reset"));
    }

    // ── Merge, save, undo ────────────────────────────────────────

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
    }

    private void SetEnabled(bool on)
    {
        foreach (var b in new Control[] { Zone, AddFiles, AddFolder, DeleteAll, DeleteButton, Up, Down, Merge, EncodingBox, Separator }) b.IsEnabled = on;
        Files.Locked = !on;
        Undo.IsEnabled = on && _savedFile != null;
    }

    private async void MergeClick(object sender, RoutedEventArgs e)
    {
        if (IsBusy) return;
        if (Files.Rows.Count == 0) { MessageDialog.Show(Owner, "warn", T("Warning"), T("No files to merge.")); return; }
        var files = Rows.Select(r => r.File).ToList();
        var encoding = Encodings[EncodingBox.SelectedIndex].Key;
        var separator = Separator.IsChecked == true;
        using var work = Begin();
        MergeBar.Value = 0;
        MergeBar.Visibility = Visibility.Visible;
        SetStatus(() => T("📂  Reading files..."));
        Log.Write($"▶ [Text Merger] Merge started — {files.Count} files");
        try
        {
            var progress = new Progress<int>(p => MergeBar.Value = p);
            var text = await Task.Run(() => TextMerger.Merge(files, separator, progress, work.Token), work.Token);
            MergeBar.Visibility = Visibility.Hidden;
            SetStatus(() => T("Ready"));
            await SaveAs(text, encoding, files);
        }
        catch (OperationCanceledException) { }
        catch (MergeReadException x)
        {
            SetStatus(() => T("❌ Error occurred"));
            Log.Write("❌ [Text Merger] " + x.Message);
            MessageDialog.Show(Owner, "error", T("Error"), x.Message);
        }
        finally
        {
            MergeBar.Visibility = Visibility.Hidden;
            End();
        }
    }

    private async Task SaveAs(string text, string encoding, List<MergeFile> files)
    {
        var dialog = new SaveFileDialog
        {
            Title = T("Merge && Save"), FileName = "merged.txt", DefaultExt = ".txt", Filter = "Text Files|*.txt|All Files|*.*", InitialDirectory = StartFolder(),
        };
        if (dialog.ShowDialog(Owner) != true) return;
        var path = dialog.FileName;

        var compat = await Task.Run(() => TextEncodings.CheckCompat(text, TextMerger.Codec(encoding)));
        if (compat.Lossy)
        {
            var message = T("The selected save encoding <b>%1</b> cannot represent some characters.<br><br>• Distinct incompatible characters: about <b>%2</b><br>• Total affected characters: about <b>%3</b> (<b>%4%</b> of file)<br>• Sample: <code>%5</code><br><br>If you continue, those characters will be replaced with <code>?</code>.<br><br>Proceed with save?",
                encoding, compat.DistinctBad, compat.TotalBad, (long)compat.TotalBad * 100 / Math.Max(1, compat.TotalChars), string.Join(' ', compat.Samples));
            if (!MessageDialog.Ask(Owner, T("⚠ Encoding compatibility warning"), message, rich: true)) return;
            Log.Write($"⚠ [Text Merger] {encoding}: {compat.TotalBad} characters replaced with ?");
        }

        try { await Task.Run(() => TextMerger.Save(path, text, encoding)); }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException)
        {
            Log.Write("❌ [Text Merger] Save failed: " + x.Message);
            MessageDialog.Show(Owner, "error", T("Save Error"), x.Message);
            return;
        }
        _savedFile = path;
        SetStatus(() => T("Saved (%1): %2", encoding, path));
        Log.Write($"✅ [Text Merger] Saved: {path}  ({encoding})");
        var list = string.Join('\n', files.Select(f => $"  • {f.Name}  ({f.Encoding.ToUpperInvariant()})"));
        if (MessageDialog.Show(Owner, "info", T("Done"), $"{T("Done")} ({encoding})\n{path}\n\nEncoding:\n{list}", other: T("Open in Explorer")) == false)
            Process.Start("explorer.exe", $"/select,\"{path}\"");
    }

    private string StartFolder()
    {
        if (_saveDir.Length > 0) return _saveDir;
        try { return Directory.CreateDirectory(AppConfig.OutputDir).FullName; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { return ""; }
    }

    private void UndoClick(object sender, RoutedEventArgs e)
    {
        if (_savedFile is not { } path || IsBusy) return;
        try
        {
            bool exists = File.Exists(path);
            // recycle bin, so a file edited after merging can still be recovered
            if (exists) FileSystem.DeleteFile(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
            _savedFile = null;
            Undo.IsEnabled = false;
            SetStatus(() => T("Ready"));
            Log.Write($"↩ [Text Merger] Undo — {path}");
            MessageDialog.Show(Owner, exists ? "info" : "warn", T("Undo"), (exists ? T("Merged file deleted.") : T("File not found.")) + "\n" + path);
        }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException or OperationCanceledException)
        {
            Log.Write("❌ [Text Merger] Undo failed: " + x.Message);
            MessageDialog.Show(Owner, "error", T("Undo Failed"), x.Message);
        }
    }
}
