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
    /// <summary>Title and detail of the last result; null until there is one, and after the list has changed.</summary>
    private Func<(string, string)>? _result;
    private string? _savedFile;
    private string _recommended = "UTF-8";
    private bool _naming;

    public MergePanel()
    {
        InitializeComponent();
        Files.Table.StatusWidth = 140;
        Files.Table.Status = (DataTemplate)Resources["FileKind"];
        Files.ConfirmClear = () => MessageDialog.Ask(Owner, T("Confirm"), T("Remove all files from the list?"));
        FileDrop.Attach(this, Files.Zone, _ => !IsBusy, Add);
    }

    private IEnumerable<MergeRow> Rows => Files.Table.Rows.Cast<MergeRow>();

    public bool IsBusy => _work != null;
    public void Stop() => _work?.Cancel();
    public RunBar Bar => Run;
    public bool Wants(string[] paths) => paths.Length > 0 && paths.All(p => TextMerger.SupportedExtensions.Contains(Path.GetExtension(p).ToLowerInvariant()));
    public void Take(string[] paths) => Add(paths);

    /// <summary>For a workflow: whether a line with the name goes before each file.</summary>
    public bool WithSeparator => Separator.IsChecked == true;

    private static string T(string source, params object[] args) => Loc.Tr("TextMergerPanel", source, args);
    private Window Owner => Window.GetWindow(this);

    // ── Text ─────────────────────────────────────────────────────

    public void Retranslate()
    {
        Files.Retranslate();
        Files.Table.SetHeaders(Loc.Tr("MergeFileTree", "Filename"), Loc.Tr("MergeFileTree", "Path"), T(Loc.Encoding));
        Files.Table.SetEmptyNote(T("Drag files or folders here"), "txt · md · csv · docx · pdf · xlsx · hwpx " + T("supported"));
        FolderTitle.Text = T(Loc.SaveFolder);
        Folder.SetLabels(FolderTitle.Text, T(Loc.ChooseWhenSaving));
        EncodingTitle.Text = T(Loc.Encoding);
        AutomationProperties.SetName(EncodingBox, T("Save Encoding:"));
        Apply.Content = T("Apply");
        OptionsTitle.Text = T(Loc.Options);
        Separator.Content = T("Insert File Separator");
        Run.SetLabels(T("Merge && Save"), T(Loc.Stop), "merge_line", T("Undo"));
        NameEncodings();
        ShowState();
    }

    /// <summary>Fills the box with the encodings, one of them marked as recommended.</summary>
    private void NameEncodings()
    {
        var selected = Math.Max(0, EncodingBox.SelectedIndex);
        _naming = true;
        EncodingBox.ItemsSource = Encodings.Select(e => e.Key == _recommended ? T(Loc.Recommended, T(e.Label)) : T(e.Label)).ToList();
        EncodingBox.SelectedIndex = selected;
        _naming = false;
        Hint.Text = Loc.Plain(T("💡 Recommended: %1", _recommended));
        ShowAdvice();
    }

    private void EncodingChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_naming) ShowAdvice();
    }

    /// <summary>The recommendation is worth a line of its own only while something else is chosen.</summary>
    private void ShowAdvice() => Advice.Visibility =
        Files.Table.Rows.Count > 0 && Encodings[Math.Max(0, EncodingBox.SelectedIndex)].Key != _recommended ? Visibility.Visible : Visibility.Collapsed;

    private void ShowState()
    {
        int n = Files.Table.Rows.Count;
        var (title, detail) = _result?.Invoke() ?? (n == 0 ? (T(Loc.NothingToMerge), "")
            : (T(Loc.ReadyToMerge, $"{n:N0}"), T(Loc.LinesInOrder, $"{Rows.Sum(r => (long)r.File.Lines):N0}")));
        Run.SetText(title, detail);
        if (_result == null) (Run.Mark, Run.Results) = ("", []);
        Run.CanStart = n > 0;
        Run.CanUndo = _savedFile != null;
    }

    private void ListChanged()
    {
        _result = null;
        _recommended = TextMerger.RecommendEncoding(Rows.Select(r => r.File));
        NameEncodings();
        ShowState();
    }

    // ── Settings (same keys as v1.x) ─────────────────────────────

    public void LoadSettings(JsonObject s)
    {
        Folder.Text = AppConfig.Get(s, "save_dir", "");
        var key = AppConfig.Get(s, "combo_enc", "UTF-8");
        EncodingBox.SelectedIndex = Math.Max(0, Array.FindIndex(Encodings, e => e.Key == key));
        Separator.IsChecked = AppConfig.Get(s, "sep_check", false);
    }

    public void SaveSettings(JsonObject s)
    {
        s["save_dir"] = Folder.Text;
        s["combo_enc"] = Encodings[EncodingBox.SelectedIndex].Key;
        s["sep_check"] = Separator.IsChecked == true;
    }

    private void ApplyRecommendation(object sender, RoutedEventArgs e)
    {
        EncodingBox.SelectedIndex = Array.FindIndex(Encodings, x => x.Key == _recommended);
        Log.Write($"[Text Merger] Recommended encoding applied: {_recommended}");
    }

    // ── List ─────────────────────────────────────────────────────

    private void PickFiles()
    {
        var dialog = new OpenFileDialog
        {
            Title = T("Add Files"), Multiselect = true,
            Filter = $"Supported Files|{string.Join(';', TextMerger.SupportedExtensions.Select(x => "*" + x))}|All Files|*.*",
        };
        if (dialog.ShowDialog(Owner) == true) Add(dialog.FileNames);
    }

    private void PickFolder()
    {
        var dialog = new OpenFolderDialog { Title = T("Add Folder") };
        if (dialog.ShowDialog(Owner) == true) Add([dialog.FolderName]);
    }

    private async void Add(IReadOnlyList<string> paths)
    {
        if (IsBusy || paths.Count == 0) return;
        var known = Files.Table.Rows.Select(r => r.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        FolderScan scan;
        List<MergeRow> added = [];
        using var work = Begin();
        try
        {
            var count = new Progress<int>(n => { if (IsBusy) Run.SetText(T("Scanning... %1 found", $"{n:N0}")); });
            scan = await Task.Run(() => TextMerger.Scan(paths, count, work.Token), work.Token);
            var fresh = scan.Files.Where(f => !known.Contains(f)).ToList();
            if (fresh.Count > 0)
            {
                // finding the encodings takes a while with many or big files
                Run.StartProgress(fresh.Count, Path.GetFileName(fresh[0]));
                await Task.Run(() =>
                {
                    foreach (var path in fresh)
                    {
                        work.Token.ThrowIfCancellationRequested();
                        Run.Report(new(added.Count, Path.GetFileName(path), 0, added.Count * 100.0 / fresh.Count));
                        added.Add(new MergeRow(TextMerger.Inspect(path)));
                    }
                }, work.Token);
            }
        }
        catch (OperationCanceledException) { return; }
        finally
        {
            Run.EndProgress();
            End();
        }

        if (added.Count > 0)
        {
            Files.Table.Append(added);
            Log.Write($"[Text Merger] Added {added.Count} files (total {Files.Table.Rows.Count})");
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
        ShowState();
    }

    private void SetEnabled(bool on)
    {
        foreach (var c in new UIElement[] { Folder, EncodingBox, Advice, Separator }) c.IsEnabled = on;
        Files.Locked = !on;
        Run.Busy = !on;
    }

    private async void Start()
    {
        if (IsBusy) return;
        if (Files.Table.Rows.Count == 0) { MessageDialog.Show(Owner, "warn", T("Warning"), T("No files to merge.")); return; }
        var files = Rows.Select(r => r.File).ToList();
        var encoding = Encodings[EncodingBox.SelectedIndex].Key;
        var separator = Separator.IsChecked == true;
        using var work = Begin();
        _result = null;
        Run.StartProgress(files.Count, files[0].Name);
        Log.Write($"▶ [Text Merger] Merge started — {files.Count} files");
        try
        {
            var text = await Task.Run(() => TextMerger.Merge(files, separator, Run, work.Token), work.Token);
            Run.SetText(T(Loc.Saving));
            Run.EndProgress();
            await SaveAs(text, encoding, files);
        }
        catch (OperationCanceledException) { }
        catch (MergeReadException x)
        {
            var name = x.Message.Split('\n')[0];
            _result = () => (Loc.Plain(T("❌ Error occurred")), name);
            (Run.Mark, Run.Results) = ("bad", []);
            Log.Write("❌ [Text Merger] " + x.Message);
            MessageDialog.Show(Owner, "error", T("Error"), x.Message);
        }
        finally
        {
            Run.EndProgress();
            End();
        }
    }

    private async Task SaveAs(string text, string encoding, List<MergeFile> files)
    {
        var dialog = new SaveFileDialog
        {
            Title = T("Merge && Save"), FileName = "merged.txt", DefaultExt = ".txt", Filter = "Text Files|*.txt|All Files|*.*", InitialDirectory = AppConfig.Nearest(Folder.Text.Length > 0 ? Folder.Text : AppConfig.DialogFolder(files.FirstOrDefault()?.Path)),
        };
        if (Owner is MainWindow { IsVisible: false } hidden) hidden.ShowAgain();   // closed to the notification area meanwhile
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
        _result = () => ($"{T("Done")} ({encoding})", path);
        (Run.Mark, Run.Results) = ("good", [path]);
        Run.Shown = path;
        Log.Write($"✅ [Text Merger] Saved: {path}  ({encoding})");
        foreach (var f in files) Log.Write($"  • {f.Name}  ({f.Encoding.ToUpperInvariant()})");
    }

    private void Undo()
    {
        if (_savedFile is not { } path || IsBusy) return;
        try
        {
            bool exists = File.Exists(path);
            // recycle bin, so a file edited after merging can still be recovered
            if (exists) FileSystem.DeleteFile(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
            _savedFile = null;
            _result = () => (exists ? T("Merged file deleted.") : T("File not found."), path);
            (Run.Mark, Run.Results) = (exists ? "good" : "caution", []);
            ShowState();
            Log.Write($"↩ [Text Merger] Undo — {path}");
        }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException or OperationCanceledException)
        {
            Log.Write("❌ [Text Merger] Undo failed: " + x.Message);
            MessageDialog.Show(Owner, "error", T("Undo Failed"), x.Message);
        }
    }
}
