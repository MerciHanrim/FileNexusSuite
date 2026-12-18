using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Runtime.InteropServices;
using FileNexus.Core;
using Microsoft.VisualBasic.FileIO;
using Microsoft.Win32;

namespace FileNexus.App;

public partial class ConvertPanel : UserControl, ITabPanel
{
    private static readonly (string Code, string Name)[] BookLanguages =
        [("ko", "한국어 (ko)"), ("en", "English (en)"), ("ja", "日本語 (ja)"), ("zh-CN", "中文 简体 (zh-CN)"), ("zh-TW", "中文 繁體 (zh-TW)")];
    private static readonly string[] Encodings = ["utf-8", "utf-8-sig", "cp949", "euc-kr"];

    private static readonly string[] EncodingNames = ["UTF-8", "UTF-8 BOM", "CP949", "EUC-KR"];

    /// <summary>Files of the direction that is not shown.</summary>
    private List<FileRow> _otherFiles = [];
    private bool _toText;
    private CancellationTokenSource? _work;
    private IReadOnlyList<string> _created = [], _imageFolders = [];
    private EpubCover? _cover;
    /// <summary>Title and detail of the last result; null until there is one, and after the list has changed.</summary>
    private Func<(string, string)>? _result;
    private readonly RowProgress<ConvertedFile> _progress;

    public ConvertPanel()
    {
        InitializeComponent();
        AppConfig.OutputDirChanged += (old, now) => { if (Folder.Text == old) Folder.Text = now; };
        (Mode.ItemsSource, Mode.SelectedIndex) = (new[] { "TXT → EPUB", "EPUB → TXT" }, 0);
        LanguageBox.ItemsSource = BookLanguages.Select(l => l.Name).ToList();
        EncodingBox.ItemsSource = EncodingNames;
        FileDrop.Attach(this, Files.Zone, paths => !IsBusy && paths.Any(p => Matches(p) || IsCover(p)), Add);
        _progress = new(Files.Table);
        Run.Looked += _progress.Show;
    }

    public bool IsBusy => _work != null;
    public void Stop() => _work?.Cancel();
    public RunBar Bar => Run;
    public bool Wants(string[] paths) => paths.Length > 0 && (paths.All(p => Is(p, ".txt")) || paths.All(p => Is(p, ".epub")));
    public void Take(string[] paths) => Receive(paths);

    private static bool Is(string path, string extension) => path.EndsWith(extension, StringComparison.OrdinalIgnoreCase);
    private void Receive(string[] paths)
    {
        Mode.SelectedIndex = Is(paths[0], ".epub") ? 1 : 0;
        Add(paths);
    }

    /// <summary>For a workflow: author, language, chapters and cover as they are set here. The title is left to the workflow.</summary>
    public EpubMetadata BookInfo => new("", AuthorField.Text.Trim() is { Length: > 0 } author ? author : T("Unknown"), BookLanguages[Math.Max(0, LanguageBox.SelectedIndex)].Code,
        Mode: (ChapterMode)Math.Max(0, ChapterBox.SelectedIndex), Cover: _cover);

    private static string T(string source, params object[] args) => Loc.Tr("TextConverterPanel", source, args);
    private Window Owner => Window.GetWindow(this);
    private string SourceExtension => _toText ? ".epub" : ".txt";
    private string TargetExtension => _toText ? ".txt" : ".epub";
    private string Direction => _toText ? "EPUB→TXT" : "TXT→EPUB";
    private bool Matches(string path) => path.EndsWith(SourceExtension, StringComparison.OrdinalIgnoreCase) && File.Exists(path);

    /// <summary>An image dropped among the texts becomes the cover.</summary>
    private bool IsCover(string path) => !_toText && EpubCover.Extensions.Contains(Path.GetExtension(path).ToLowerInvariant()) && File.Exists(path);

    // ── Text ─────────────────────────────────────────────────────

    public void Retranslate()
    {
        Files.Retranslate();
        Files.Table.SetHeaders(Loc.Tr("TextConverterFileList", "Filename"), Loc.Tr("TextConverterFileList", "Path"), T(Loc.Status));
        ModeTitle.Text = T(Loc.Direction);
        AutomationProperties.SetName(Mode, ModeTitle.Text);
        BookTitle.Text = Loc.Short(Loc.Plain(T("📖  Book Info  (TXT → EPUB)")));
        TitleLabel.Text = T("Title");
        TitleField.Tag = T(Loc.BlankTitle);
        AuthorLabel.Text = T("Author");
        AuthorField.Tag = T("Unknown");
        LanguageLabel.Text = T("Language:").TrimEnd(':', '：');
        ChapterLabel.Text = T("Chapter Split:").TrimEnd(':', '：');
        var chapter = Math.Max(0, ChapterBox.SelectedIndex);
        ChapterBox.ItemsSource = new[] { T("By separator (===, ---, ★★★…)"), T("By 3+ blank lines"), T("Entire file as one chapter") };
        ChapterBox.SelectedIndex = chapter;
        CoverLabel.Text = T(Loc.Cover);
        Cover.SetLabels(CoverLabel.Text, T(Loc.NoCover));
        CoverError.Text = T(Loc.BadCover);
        TextTitle.Text = T(Loc.Options);
        Separator.Content = T("Add Chapter Separator");
        Titles.Content = T("Include Chapter Titles");
        Trim.Content = T("Trim Consecutive Blank Lines");
        Images.Content = T(Loc.ImagesToo);
        Images.ToolTip = T(Loc.ImagesWhere);
        EncodingTitle.Text = T(Loc.Encoding);
        FolderTitle.Text = T(Loc.SaveFolder);
        Folder.SetLabels(FolderTitle.Text, T("Blank = save next to source file"));
        OpenFolder.Content = T("Open Folder");
        Run.SetLabels(T("Start Conversion"), T(Loc.Stop), "convert_line", T("Undo"));
        foreach (var (box, name) in new (Control, string)[]
        {
            (TitleField, TitleLabel.Text), (AuthorField, AuthorLabel.Text), (LanguageBox, LanguageLabel.Text), (ChapterBox, ChapterLabel.Text), (EncodingBox, T("Save Encoding:")),
        }) AutomationProperties.SetName(box, name);
        ShowMode();
        ShowState();
    }

    private void ShowState()
    {
        int n = Files.Table.Rows.Count;
        var (title, detail) = _result?.Invoke() ?? (n == 0 ? T("Add files and start conversion.") : T(Loc.ReadyToConvert, $"{n:N0}"), "");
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

    private void ShowMode()
    {
        static string Z(string source) => Loc.Tr("TextConverterDropZone", source).Replace("  ", " ");
        Files.Table.SetEmptyNote(Z(_toText ? "Drag EPUB files here or use the Add Files button" : "Drag TXT files here or use the Add Files button"),
            Z(_toText ? "EPUB (*.epub) format supported" : "TXT (*.txt) format supported"));
        BookOptions.Visibility = _toText ? Visibility.Collapsed : Visibility.Visible;
        TextOptions.Visibility = _toText ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Each direction keeps its own files.</summary>
    private void ModeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Mode.SelectedIndex < 0 || _toText == (Mode.SelectedIndex == 1)) return;
        _toText = !_toText;
        var shown = Files.Table.Rows;
        Files.Table.Clear();
        Files.Table.Append(_otherFiles);
        _otherFiles = shown;
        ShowMode();
    }

    // ── Settings (same keys as v1.x) ─────────────────────────────

    public void LoadSettings(JsonObject s)
    {
        Folder.Text = AppConfig.Get(s, "output_dir", AppConfig.TabFolder);
        Separator.IsChecked = AppConfig.Get(s, "chk_sep", true);
        Titles.IsChecked = AppConfig.Get(s, "chk_ttl", true);
        Trim.IsChecked = AppConfig.Get(s, "chk_trim", true);
        Images.IsChecked = AppConfig.Get(s, "chk_images", false);
        EncodingBox.SelectedIndex = Math.Max(0, Array.IndexOf(Encodings, AppConfig.Get(s, "combo_enc", "utf-8")));
        TitleField.Text = AppConfig.Get(s, "title", "");
        AuthorField.Text = AppConfig.Get(s, "author", "");
        var language = AppConfig.Get(s, "lang", "ko");
        LanguageBox.SelectedIndex = Math.Max(0, Array.FindIndex(BookLanguages, l => l.Code == language));
        ChapterBox.SelectedIndex = AppConfig.Get(s, "combo_ch", 0) is >= 0 and < 3 and var i ? i : 0;
        Mode.SelectedIndex = AppConfig.Get(s, "mode", "txt2epub") == "epub2txt" ? 1 : 0;
    }

    public void SaveSettings(JsonObject s)
    {
        s["mode"] = _toText ? "epub2txt" : "txt2epub";
        AppConfig.KeepFolder(s, "output_dir", Folder.Text);
        s["chk_sep"] = Separator.IsChecked == true;
        s["chk_ttl"] = Titles.IsChecked == true;
        s["chk_trim"] = Trim.IsChecked == true;
        s["chk_images"] = Images.IsChecked == true;
        s["combo_enc"] = Encodings[EncodingBox.SelectedIndex];
        s["title"] = TitleField.Text;
        s["author"] = AuthorField.Text;
        s["lang"] = BookLanguages[LanguageBox.SelectedIndex].Code;
        s["combo_ch"] = ChapterBox.SelectedIndex;
    }

    // ── List ─────────────────────────────────────────────────────

    private void Warn(string message) => MessageDialog.Show(Owner, "warn", T("Warning"), message);

    private void PickFiles()
    {
        var dialog = new OpenFileDialog { Title = T("Add Files"), Multiselect = true, Filter = $"{SourceExtension[1..].ToUpperInvariant()}|*{SourceExtension}" };
        if (dialog.ShowDialog(Owner) == true) Add(dialog.FileNames);
    }

    private void Add(string[] paths)
    {
        if (IsBusy) return;
        if (paths.LastOrDefault(IsCover) is { } image)
        {
            Cover.Text = image;
            paths = [.. paths.Where(p => !IsCover(p))];
        }
        var known = Files.Table.Rows.Select(r => r.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var fresh = paths.Where(p => Matches(p) && known.Add(p)).ToList();
        if (fresh.Count > 0) Files.Table.Append(fresh.Select(p => new ConvertRow(p)));
        var rejected = paths.Where(p => !Matches(p)).Select(p => Path.GetFileName(p)).ToList();
        if (rejected.Count > 0) Warn(T("Unsupported file format") + ":\n" + Shorten(rejected));
    }

    /// <summary>The first lines of a long list.</summary>
    private static string Shorten(IReadOnlyCollection<string> lines) =>
        string.Join('\n', lines.Take(10)) + (lines.Count > 10 ? $"\n… +{lines.Count - 10}" : "");

    // ── Cover ────────────────────────────────────────────────────

    /// <summary>Shows the image right away, and whether it can be used.</summary>
    private void ShowCover()
    {
        _cover = null;
        CoverPicture.Source = null;
        var path = Cover.Text.Trim('"');
        bool complete = File.Exists(path);   // not while a path is still being typed
        if (complete)
            try
            {
                var cover = EpubCover.Load(path);
                var picture = new BitmapImage();
                picture.BeginInit();
                picture.CacheOption = BitmapCacheOption.OnLoad;
                picture.DecodePixelHeight = 260;
                picture.StreamSource = new MemoryStream(cover.Data);
                picture.EndInit();
                (CoverPicture.Source, _cover) = (picture, cover);
            }
            catch (Exception x) when (x is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException or FileFormatException or ArgumentException or OverflowException or ExternalException) { }
        CoverFrame.Visibility = _cover != null ? Visibility.Visible : Visibility.Collapsed;
        CoverError.Visibility = complete && _cover == null ? Visibility.Visible : Visibility.Collapsed;
    }

    // ── Output folder ────────────────────────────────────────────

    private void OpenFolderClick(object sender, RoutedEventArgs e)
    {
        if (!Folder.Ready()) return;
        var folder = Folder.Text;
        if (folder.Length == 0) folder = Files.Table.Rows.FirstOrDefault()?.Folder ?? "";
        if (Directory.Exists(folder)) ShownFolder.Open(folder);
        else Warn(T("Please specify an output folder first."));
    }

    // ── Convert and undo ─────────────────────────────────────────

    private void SetEnabled(bool on)
    {
        foreach (var c in new UIElement[] { Mode, BookOptions, TextOptions, Folder }) c.IsEnabled = on;
        Files.Locked = !on;
        Run.Busy = !on;
    }

    private async void Start()
    {
        if (IsBusy) return;
        var files = Files.Table.Rows.Select(r => r.Path).ToList();
        if (files.Count == 0) { Warn(T("Please add files first.")); return; }

        if (!_toText && Cover.Text.Length > 0 && _cover == null) { Warn(T(Loc.BadCover)); return; }
        if (!Folder.Ready()) return;
        var folder = Folder.Text;

        bool overwrite = false;
        if (BatchConverter.CountExisting(files, folder, TargetExtension) is > 0 and var existing)
        {
            var answer = MessageDialog.Show(Owner, "question", T("Warning"), T(Loc.FilesExist, existing), T(Loc.KeepBoth), T(Loc.Overwrite));
            if (answer == null) return;
            overwrite = answer == false;
        }

        var toText = _toText;
        var encoding = Encodings[EncodingBox.SelectedIndex];
        var options = new EpubToTextOptions(Titles.IsChecked == true, Separator.IsChecked == true, Trim.IsChecked == true, Loc.Tr("EpubConverter", "Author: "), Images.IsChecked == true);
        var author = AuthorField.Text.Trim();
        var meta = new EpubMetadata(TitleField.Text.Trim(), author.Length > 0 ? author : T("Unknown"), BookLanguages[LanguageBox.SelectedIndex].Code,
            Mode: (ChapterMode)ChapterBox.SelectedIndex, Cover: _cover);

        using var work = _work = new CancellationTokenSource();
        SetEnabled(false);
        _result = null;
        _progress.Start();
        Run.StartProgress(files.Count, Path.GetFileName(files[0]));
        Log.Write($"▶ [Text Converter] {Direction} — {files.Count} files");
        ConvertResult result;
        try
        {
            result = await Task.Run(() => toText
                ? BatchConverter.ToText(files, folder, options, encoding, overwrite, Run, work.Token, _progress.Finished)
                : BatchConverter.ToEpub(files, folder, meta, overwrite, Run, work.Token, _progress.Finished));
            if (result.Created.Count > 0) (_created, _imageFolders) = (result.Created, result.ImageFolders);
        }
        finally
        {
            Run.EndProgress();
            _progress.End();
            _work = null;
            SetEnabled(true);
            ShowState();
        }
        Report(result, files.Count, encoding);
    }

    private void Report(ConvertResult result, int total, string encoding)
    {
        foreach (var p in result.Created) Log.Write("  → " + p);
        foreach (var f in result.Failures) Log.Write($"  ✗ {f.Name}: {f.Message}");
        int created = result.Created.Count, failed = result.Failures.Count, lossy = result.Lossy.Count;
        _result = () => (created + failed < total ? T(Loc.Stopped, $"{created + failed:N0}", $"{total:N0}")
                : created == 0 ? Loc.Plain(T("❌ Conversion failed")) : Loc.Plain(T("✔  Done — %1 file(s) processed", $"{created:N0}")),
            string.Join("  ·  ", new[] { (result.Images, Loc.ImagesSaved), (failed, Loc.NotDone), (lossy, Loc.WithReplaced) }.Where(x => x.Item1 > 0).Select(x => $"{T(x.Item2)} {x.Item1:N0}")));
        (Run.Mark, Run.Results) = (created == 0 ? "bad" : created < total || lossy > 0 ? "caution" : "good", result.Created);
        if (created > 0) Run.Shown = created == 1 ? result.Created[0] : Path.GetDirectoryName(result.Created[^1])!;
        ShowState();

        var parts = new List<string>();
        if (failed > 0) parts.Add($"{T(Loc.NotDone)}: {failed:N0}\n{Shorten([.. result.Failures.Select(f => $"  • {f.Name}: {f.Message}")])}");
        if (lossy > 0) parts.Add($"{T(Loc.LostCharacters, lossy, encoding)}\n{Shorten([.. result.Lossy.Select(p => "  • " + Path.GetFileName(p))])}");
        if (parts.Count > 0)
            MessageDialog.Show(Owner, created == 0 ? "error" : "warn", Loc.Plain(T(created == 0 ? "❌ Conversion failed" : failed > 0 ? "Done (with errors)" : "Done")), string.Join("\n\n", parts));
    }

    private void Undo()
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
        var folders = _imageFolders;
        _imageFolders = [];
        foreach (var folder in folders.Where(Directory.Exists))
            try { FileSystem.DeleteDirectory(folder, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin); }
            catch (Exception x) when (x is IOException or UnauthorizedAccessException or OperationCanceledException) { errors.Add($"  • {Path.GetFileName(folder)}: {x.Message}"); }
        _created = left;
        foreach (var row in Files.Table.Rows.Cast<ConvertRow>()) row.Result = null;
        _result = () => (T("%1 file(s) %2 complete.", deleted, T("Undo")), "");
        (Run.Mark, Run.Results) = (errors.Count > 0 ? "caution" : "good", []);
        ShowState();
        Log.Write($"↩ [Text Converter] Undo — {deleted} files deleted, {errors.Count} failed");
        if (errors.Count > 0) MessageDialog.Show(Owner, "warn", T("Undo"), $"{T("Done (with errors)")} ×{errors.Count}\n{Shorten(errors)}");
    }
}
