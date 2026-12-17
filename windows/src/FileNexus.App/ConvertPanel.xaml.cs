using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using FileNexus.Core;
using Microsoft.VisualBasic.FileIO;
using Microsoft.Win32;

namespace FileNexus.App;

public partial class ConvertPanel : UserControl, ITabPanel
{
    private static readonly (string Code, string Name)[] BookLanguages =
        [("ko", "한국어 (ko)"), ("en", "English (en)"), ("ja", "日本語 (ja)"), ("zh-CN", "中文 简体 (zh-CN)"), ("zh-TW", "中文 繁體 (zh-TW)")];
    private static readonly string[] Encodings = ["utf-8", "utf-8-sig", "cp949", "euc-kr"];

    /// <summary>Files of the direction that is not shown.</summary>
    private List<FileRow> _otherFiles = [];
    private bool _toText;
    private CancellationTokenSource? _work;
    private IReadOnlyList<string> _created = [];
    private Func<string> _status = () => T("Add files and start conversion.");

    public ConvertPanel()
    {
        InitializeComponent();
        AppConfig.OutputDirChanged += (old, now) => { if (FolderField.Text.Trim() == old) FolderField.Text = now; };
        LanguageBox.ItemsSource = BookLanguages.Select(l => l.Name).ToList();
        EncodingBox.ItemsSource = Encodings;
        FileDrop.Attach(this, Zone, paths => !IsBusy && paths.Any(Matches), Add);
    }

    public bool IsBusy => _work != null;
    public void Stop() => _work?.Cancel();

    private static string T(string source, params object[] args) => Loc.Tr("TextConverterPanel", source, args);
    private Window Owner => Window.GetWindow(this);
    private string SourceExtension => _toText ? ".epub" : ".txt";
    private string TargetExtension => _toText ? ".txt" : ".epub";
    private string Direction => _toText ? "EPUB→TXT" : "TXT→EPUB";
    private bool Matches(string path) => path.EndsWith(SourceExtension, StringComparison.OrdinalIgnoreCase) && File.Exists(path);

    // ── Text ─────────────────────────────────────────────────────

    public void Retranslate()
    {
        AddFiles.Content = T("Add Files");
        DeleteAll.Content = T("Delete All");
        DeleteButton.Content = T("Delete Selected");
        Up.Content = T("Up");
        Down.Content = T("Down");
        Files.SetHeaders(Loc.Tr("TextConverterFileList", "Filename"), Loc.Tr("TextConverterFileList", "Path"));
        BookTitle.Text = Loc.Plain(T("📖  Book Info  (TXT → EPUB)"));
        TitleLabel.Text = T("Title");
        TitleField.Tag = T(Loc.BlankTitle);
        AuthorLabel.Text = T("Author");
        AuthorField.Tag = T("Unknown");
        LanguageLabel.Text = T("Language:");
        ChapterLabel.Text = T("Chapter Split:");
        var chapter = Math.Max(0, ChapterBox.SelectedIndex);
        ChapterBox.ItemsSource = new[] { T("By separator (===, ---, ★★★…)"), T("By 3+ blank lines"), T("Entire file as one chapter") };
        ChapterBox.SelectedIndex = chapter;
        TextTitle.Text = Loc.Plain(T("⚙  Options  (EPUB → TXT)"));
        Separator.Content = T("Add Chapter Separator");
        Titles.Content = T("Include Chapter Titles");
        Trim.Content = T("Trim Consecutive Blank Lines");
        EncodingLabel.Text = T("Save Encoding:");
        FolderTitle.Text = T("// Output Folder");
        FolderField.Tag = T("Blank = save next to source file");
        Browse.Content = T("Select Folder");
        OpenFolder.ToolTip = T("Open Folder");
        Convert.Content = T("Start Conversion");
        Undo.Content = T("Undo");
        foreach (var (box, name) in new (Control, string)[]
        {
            (TitleField, TitleLabel.Text), (AuthorField, AuthorLabel.Text), (LanguageBox, LanguageLabel.Text), (ChapterBox, ChapterLabel.Text),
            (EncodingBox, EncodingLabel.Text), (FolderField, FolderTitle.Text), (OpenFolder, T("Open Folder")),
        }) AutomationProperties.SetName(box, name);
        ShowMode();
        ShowCount();
        Status.Text = _status();
    }

    private void SetStatus(Func<string> text)
    {
        _status = () => Loc.Plain(text());
        Status.Text = _status();
    }

    private void ShowCount() => Count.Text = T("%1 files", Files.Rows.Count);

    private void ShowMode()
    {
        static string Z(string source) => Loc.Tr("TextConverterDropZone", source).Replace("  ", " ");
        Icon.SetKind(Zone, _toText ? "book_line" : "document_line");
        Zone.Content = Z(_toText ? "Drag EPUB files here or use the Add Files button" : "Drag TXT files here or use the Add Files button");
        Zone.Tag = Z(_toText ? "EPUB (*.epub) format supported" : "TXT (*.txt) format supported");
        BookOptions.Visibility = _toText ? Visibility.Collapsed : Visibility.Visible;
        TextOptions.Visibility = _toText ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Each direction keeps its own files.</summary>
    private void ModeChecked(object sender, RoutedEventArgs e)
    {
        if (!IsInitialized || _toText == (sender == ToText)) return;
        _toText = !_toText;
        var shown = Files.Rows;
        Files.Clear();
        Files.Append(_otherFiles);
        _otherFiles = shown;
        ShowMode();
    }

    // ── Settings (same keys as v1.x) ─────────────────────────────

    public void LoadSettings(JsonObject s)
    {
        FolderField.Text = AppConfig.Get(s, "output_dir", AppConfig.OutputDir);
        Separator.IsChecked = AppConfig.Get(s, "chk_sep", true);
        Titles.IsChecked = AppConfig.Get(s, "chk_ttl", true);
        Trim.IsChecked = AppConfig.Get(s, "chk_trim", true);
        EncodingBox.SelectedIndex = Math.Max(0, Array.IndexOf(Encodings, AppConfig.Get(s, "combo_enc", "utf-8")));
        TitleField.Text = AppConfig.Get(s, "title", "");
        AuthorField.Text = AppConfig.Get(s, "author", "");
        var language = AppConfig.Get(s, "lang", "ko");
        LanguageBox.SelectedIndex = Math.Max(0, Array.FindIndex(BookLanguages, l => l.Code == language));
        ChapterBox.SelectedIndex = AppConfig.Get(s, "combo_ch", 0) is >= 0 and < 3 and var i ? i : 0;
        (AppConfig.Get(s, "mode", "txt2epub") == "epub2txt" ? ToText : ToEpub).IsChecked = true;
    }

    public void SaveSettings(JsonObject s)
    {
        s["mode"] = _toText ? "epub2txt" : "txt2epub";
        s["output_dir"] = FolderField.Text;
        s["chk_sep"] = Separator.IsChecked == true;
        s["chk_ttl"] = Titles.IsChecked == true;
        s["chk_trim"] = Trim.IsChecked == true;
        s["combo_enc"] = Encodings[EncodingBox.SelectedIndex];
        s["title"] = TitleField.Text;
        s["author"] = AuthorField.Text;
        s["lang"] = BookLanguages[LanguageBox.SelectedIndex].Code;
        s["combo_ch"] = ChapterBox.SelectedIndex;
    }

    // ── List ─────────────────────────────────────────────────────

    private void Warn(string message) => MessageDialog.Show(Owner, "warn", T("Warning"), message);

    private void AddFilesClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = T("Add Files"), Multiselect = true, Filter = $"{SourceExtension[1..].ToUpperInvariant()}|*{SourceExtension}" };
        if (dialog.ShowDialog(Owner) == true) Add(dialog.FileNames);
    }

    private void Add(string[] paths)
    {
        if (IsBusy) return;
        var known = Files.Rows.Select(r => r.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var fresh = paths.Where(p => Matches(p) && known.Add(p)).ToList();
        if (fresh.Count > 0) Files.Append(fresh.Select(p => new FileRow(p)));
        var rejected = paths.Where(p => !Matches(p)).Select(p => Path.GetFileName(p)).ToList();
        if (rejected.Count > 0) Warn(T("Unsupported file format") + ":\n" + Shorten(rejected));
    }

    /// <summary>The first lines of a long list.</summary>
    private static string Shorten(IReadOnlyCollection<string> lines) =>
        string.Join('\n', lines.Take(10)) + (lines.Count > 10 ? $"\n… +{lines.Count - 10}" : "");

    private void DeleteSelected(object? sender, RoutedEventArgs? e)
    {
        if (!IsBusy) Files.RemoveSelected();
    }

    private void DeleteAllClick(object sender, RoutedEventArgs e) => Files.Clear();
    private void UpClick(object sender, RoutedEventArgs e) => Files.Step(-1);
    private void DownClick(object sender, RoutedEventArgs e) => Files.Step(1);

    // ── Output folder ────────────────────────────────────────────

    private void BrowseClick(object sender, RoutedEventArgs e)
    {
        var start = FolderField.Text.Trim() is { Length: > 0 } typed ? typed : AppConfig.OutputDir;
        var dialog = new OpenFolderDialog { Title = T("Select Folder"), InitialDirectory = Directory.Exists(start) ? start : "" };
        if (dialog.ShowDialog(Owner) == true) FolderField.Text = dialog.FolderName;
    }

    private void OpenFolderClick(object sender, RoutedEventArgs e)
    {
        var folder = FolderField.Text.Trim();
        if (!Directory.Exists(folder)) folder = Files.Rows.FirstOrDefault()?.Folder ?? "";
        if (Directory.Exists(folder)) ShownFolder.Open(folder);
        else Warn(T("Please specify an output folder first."));
    }

    // ── Convert and undo ─────────────────────────────────────────

    private void SetEnabled(bool on)
    {
        foreach (var c in new UIElement[] { ToEpub, ToText, Zone, AddFiles, DeleteAll, DeleteButton, Up, Down, Convert, FolderField, Browse, BookOptions, TextOptions }) c.IsEnabled = on;
        Files.Locked = !on;
        Undo.IsEnabled = on && _created.Count > 0;
    }

    private async void ConvertClick(object sender, RoutedEventArgs e)
    {
        if (IsBusy) return;
        var files = Files.Rows.Select(r => r.Path).ToList();
        var folder = FolderField.Text.Trim();
        if (files.Count == 0) { Warn(T("Please add files first.")); return; }
        if (folder.Length > 0 && !AppConfig.HasFolder(folder)) { Warn(T("Output folder does not exist.")); return; }

        bool overwrite = false;
        if (BatchConverter.CountExisting(files, folder, TargetExtension) is > 0 and var existing)
        {
            var answer = MessageDialog.Show(Owner, "question", T("Warning"), T(Loc.FilesExist, existing), T(Loc.KeepBoth), T(Loc.Overwrite));
            if (answer == null) return;
            overwrite = answer == false;
        }

        var toText = _toText;
        var encoding = Encodings[EncodingBox.SelectedIndex];
        var options = new EpubToTextOptions(Titles.IsChecked == true, Separator.IsChecked == true, Trim.IsChecked == true, Loc.Tr("EpubConverter", "Author: "));
        var author = AuthorField.Text.Trim();
        var meta = new EpubMetadata(TitleField.Text.Trim(), author.Length > 0 ? author : T("Unknown"), BookLanguages[LanguageBox.SelectedIndex].Code,
            Mode: (ChapterMode)ChapterBox.SelectedIndex);

        void ShowProgress(int done)
        {
            Bar.Value = done * 100.0 / files.Count;
            if (done < files.Count) SetStatus(() => $"{Loc.Plain(T("⏳ Converting…"))}  {done + 1} / {files.Count}\n{Path.GetFileName(files[done])}");
        }

        using var work = _work = new CancellationTokenSource();
        SetEnabled(false);
        ShowProgress(0);
        Bar.Visibility = Visibility.Visible;
        Log.Write($"▶ [Text Converter] {Direction} — {files.Count} files");
        ConvertResult? result = null;
        try
        {
            // reports can still arrive after the work is done
            var progress = new Progress<int>(done => { if (IsBusy) ShowProgress(done); });
            result = await Task.Run(() => toText
                ? BatchConverter.ToText(files, folder, options, encoding, overwrite, progress, work.Token)
                : BatchConverter.ToEpub(files, folder, meta, overwrite, progress, work.Token), work.Token);
            if (result.Created.Count > 0) _created = result.Created;
        }
        catch (OperationCanceledException) { }
        finally
        {
            _work = null;
            Bar.Visibility = Visibility.Hidden;
            SetEnabled(true);
        }
        if (result != null) Report(result, encoding);
    }

    private void Report(ConvertResult result, string encoding)
    {
        foreach (var p in result.Created) Log.Write("  → " + p);
        foreach (var f in result.Failures) Log.Write($"  ✗ {f.Name}: {f.Message}");
        var failures = Shorten([.. result.Failures.Select(f => $"  • {f.Name}: {f.Message}")]);
        if (result.Created.Count == 0)
        {
            SetStatus(() => T("❌ Conversion failed"));
            MessageDialog.Show(Owner, "error", T("❌ Conversion failed"), $"{Direction}\n\n{failures}");
            return;
        }

        SetStatus(() => T("✅ Done!"));
        var folder = Path.GetDirectoryName(result.Created[^1])!;
        var message = $"{Direction}\n\n{T("✔  Done — %1 file(s) processed", result.Created.Count)}";
        if (result.Failures.Count > 0) message += $"\n\n{T("Done (with errors)")} ×{result.Failures.Count}\n{failures}";
        if (result.Lossy.Count > 0) message += $"\n\n{T(Loc.LostCharacters, result.Lossy.Count, encoding)}\n{Shorten([.. result.Lossy.Select(p => "  • " + Path.GetFileName(p))])}";
        message += $"\n\n{T("Save Path:")}\n{folder}";
        MessageDialog.Show(Owner, result.Failures.Count + result.Lossy.Count == 0 ? "info" : "warn", T("Done"), message);
        if (Directory.Exists(folder)) ShownFolder.Open(folder);
    }

    private void UndoClick(object sender, RoutedEventArgs e)
    {
        if (IsBusy || _created.Count == 0) return;
        int deleted = 0;
        List<string> left = [], errors = [];
        foreach (var path in _created)
            try
            {
                // recycle bin, so a file edited after converting can still be recovered
                FileSystem.DeleteFile(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
                deleted++;
            }
            catch (Exception x) when (x is IOException or UnauthorizedAccessException or OperationCanceledException)
            {
                if (File.Exists(path)) left.Add(path);
                errors.Add($"  • {Path.GetFileName(path)}: {x.Message}");
            }
        _created = left;
        Undo.IsEnabled = left.Count > 0;
        SetStatus(() => T("Add files and start conversion."));
        Log.Write($"↩ [Text Converter] Undo — {deleted} files deleted, {errors.Count} failed");
        var message = T("%1 file(s) %2 complete.", deleted, T("Undo"));
        if (errors.Count > 0) message += $"\n\n{T("Done (with errors)")} ×{errors.Count}\n{Shorten(errors)}";
        MessageDialog.Show(Owner, errors.Count > 0 ? "warn" : "info", T("Undo"), message);
    }
}
