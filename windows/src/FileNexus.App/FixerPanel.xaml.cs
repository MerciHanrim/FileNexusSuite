using System.ComponentModel;
using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using FileNexus.Core;
using Microsoft.Win32;

namespace FileNexus.App;

public partial class FixerPanel : UserControl, ITabPanel
{
    private const string FileTypes = "Text Files|*.txt|All Files|*.*";

    private CancellationTokenSource? _work;
    private string? _path;
    /// <summary>The text as it was in the left pane when it was corrected, and what came out.</summary>
    private string? _corrected;
    private int _correctedLength;
    private LineFixResult? _result;
    private List<FixChange> _changes = [];
    /// <summary>Indexes of the changes to stop at.</summary>
    private List<int> _stops = [];
    private int _stop = -1;
    private Func<string> _status = () => T("Welcome to Text Fixer");

    public FixerPanel()
    {
        InitializeComponent();
        JoinedColor.Background = TextPane.BrushOf(FixChangeKind.Joined);
        RemovedColor.Background = TextPane.BrushOf(FixChangeKind.BlanksRemoved);
        AddedColor.Background = TextPane.BrushOf(FixChangeKind.BlanksAdded);
        _searchDelay = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(200) };
        _searchDelay.Tick += (_, _) => Search(jump: false);
        FileDrop.Attach(this, Zone, paths => !IsBusy && paths.Any(IsText), paths => Load(paths.First(IsText)));
        Loaded += (_, _) =>
        {
            Owner.PreviewKeyDown -= WindowKeyDown;
            Owner.PreviewKeyDown += WindowKeyDown;
        };
    }

    public bool IsBusy => _work != null;
    public void Stop() => _work?.Cancel();

    private static string T(string source, params object[] args) => Loc.Tr("TextFixerPanel", source, args);
    private Window Owner => Window.GetWindow(this);
    private static bool IsText(string path) => path.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) && File.Exists(path);

    // ── Text ─────────────────────────────────────────────────────

    public void Retranslate()
    {
        Zone.Content = Loc.Tr("TextFixerDropZone", "Drag a TXT file here or use the Open File button").Replace("  ", " ");
        Zone.Tag = Loc.Tr("TextFixerDropZone", "TXT (*.txt) supported");
        Open.Content = T("Open File");
        Fix.Content = T("Fix");
        Undo.Content = T("Undo");
        CopyButton.Content = T("Copy");
        Save.Content = T("Save");
        SaveBeside.Header = T("Save as [Fixed] beside original");
        SaveAs.Header = T("Save As…");
        Clear.Content = T("Clear");
        Options.Retranslate(s => T(s));
        OriginalTitle.Text = Original.Caption = T("// Original Text");
        Original.Hint = T("Paste your text here directly...");
        ResultTitle.Text = Result.Caption = T("// Fixed Text");
        Result.Hint = T("Fixed result will appear here...");
        SearchField.Tag = T("Enter keyword  (Enter: next,  Shift+Enter: prev)");
        PreviousMatch.Content = PreviousChange.Content = T("◀ Prev");
        NextMatch.Content = NextChange.Content = T("Next ▶");
        JoinedLegend.Text = T(Loc.MarkJoined);
        RemovedLegend.Text = T(Loc.MarkRemoved);
        AddedLegend.Text = T(Loc.MarkAdded);
        foreach (var (control, name) in new (UIElement, string)[]
        {
            (SaveMore, $"{Save.Content}…"), (FindButton, "Ctrl+F"),
            (SearchField, (string)SearchField.Tag), (CloseSearch, "Esc"),
        }) AutomationProperties.SetName(control, name);
        ShowFigures();
        ShowMatchCount();
        Status.Text = _status();
    }

    private void SetStatus(Func<string> text)
    {
        _status = () => Loc.Plain(text());
        Status.Text = _status();
    }

    private void ShowFigures()
    {
        var r = _result;
        JoinedCount.Text = r == null ? T("Merged lines: -") : T("Merged: %1 lines", r.JoinedLines);
        BlanksCount.Text = r == null ? T("Blanks reduced: -") : T("Blanks reduced: %1", r.RemovedBlanks);
        OriginalCount.Text = r == null ? T("Original lines: -") : T("Original: %1 lines", r.OriginalLines);
        ResultCount.Text = r == null ? T("Fixed lines: -") : T("Fixed: %1 lines", r.ResultLines);
    }

    // ── Settings (same keys as v1.x) ─────────────────────────────

    private static readonly (string, string) SplitKeys = ("do_auto_split", "max_split_chars");

    public void LoadSettings(JsonObject s) => Options.Load(s, novel: true, SplitKeys);
    public void SaveSettings(JsonObject s) => Options.Save(s, SplitKeys);

    // ── Open and clear ───────────────────────────────────────────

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
        foreach (var c in new UIElement[] { Zone, Open, Clear, Options }) c.IsEnabled = on;
        Original.IsReadOnly = !on;
        Fix.IsEnabled = on && !Original.IsBlank;
        Undo.IsEnabled = on && _corrected != null;
        CopyButton.IsEnabled = Save.IsEnabled = SaveMore.IsEnabled = on && Result.TextLength > 0;
    }

    private void OpenClick(object sender, RoutedEventArgs e)
    {
        if (IsBusy) return;
        var dialog = new OpenFileDialog { Title = T("Open File"), Filter = FileTypes };
        if (dialog.ShowDialog(Owner) == true) Load(dialog.FileName);
    }

    private async void Load(string path)
    {
        if (IsBusy) return;
        TextReadResult read;
        using var work = Begin();
        try
        {
            read = await Task.Run(() =>
            {
                using (File.OpenRead(path)) { }   // says why a file cannot be opened
                return TextEncodings.ReadSafe(path);
            });
        }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException)
        {
            Log.Write($"❌ [Text Fixer] {path}: {x.Message}");
            MessageDialog.Show(Owner, "error", T("File Error"), x.Message);
            return;
        }
        finally { End(); }
        if (read.Text == null)
        {
            MessageDialog.Show(Owner, "error", T("File Error"), $"{T("Cannot read file with supported encodings")}:\n{path}");
            return;
        }

        ForgetResult();
        Original.Text = read.Text;
        _path = path;
        SetEnabled(true);
        var name = Path.GetFileName(path);
        var encoding = read.Encoding.ToUpperInvariant();
        SetStatus(() => $"{name}  ({encoding}{(read.Lossy ? $", � × {read.TotalFailures}" : "")})");
        Log.Write($"[Text Fixer] File loaded: {path} ({encoding})");
        if (!read.Lossy) return;
        Log.Write($"⚠ [Text Fixer] {name}: {read.TotalFailures} damaged characters replaced");
        MessageDialog.Show(Owner, "warn", T("Encoding Error"), T("⚠ Some characters have corrupted encoding.\n\nFile: %1\nUsed encoding: %2\nReplaced characters: %3\n\nThe file was loaded, but replacement characters (�) will appear at corrupted positions.\nPlease check if the original file is intact.",
            name, encoding, read.TotalFailures));
    }

    /// <summary>An old result must not be saved under the name of the next file.</summary>
    private void ForgetResult()
    {
        _corrected = null;
        _result = null;
        _changes = [];
        Result.Text = "";
        ShowChanges();
        ShowFigures();
    }

    private void OriginalEdited()
    {
        if (!IsInitialized || IsBusy) return;
        if (Original.TextLength == 0) _path = null;   // what comes next is a new text
        SetEnabled(true);
        ShowChanges();
        if (SearchBar.Visibility != Visibility.Visible) return;
        _searchDelay.Stop();
        _searchDelay.Start();
    }

    private void ClearClick(object sender, RoutedEventArgs e)
    {
        ForgetResult();
        Original.Text = "";
        _path = null;
        SetEnabled(true);
        SetStatus(() => T("Cleared"));
    }

    // ── Fix and undo ─────────────────────────────────────────────

    private async void FixClick(object sender, RoutedEventArgs e)
    {
        if (IsBusy || Original.IsBlank) return;
        bool done = false;
        var original = Original.Text;
        var options = Options.Value;
        using var work = Begin();
        Bar.Value = 0;
        Bar.Visibility = Visibility.Visible;
        SetStatus(() => T("✨  Fixing..."));
        try
        {
            var progress = new Progress<int>(p => Bar.Value = p);
            var (result, changes) = await Task.Run(() =>
            {
                var r = LineFixer.Fix(original, options, progress, work.Token);
                return (r, FixChanges.Find(original, r.Text));
            }, work.Token);
            (_corrected, _correctedLength, _result, _changes) = (original, Original.TextLength, result, changes);
            Result.Text = result.Text;
            SetStatus(() => T("🌿  Done — %1 merges, %2 blanks fixed", result.JoinedLines, result.RemovedBlanks));
            done = true;
            Log.Write($"✅ [Text Fixer] Done — {result.JoinedLines} merges, {result.RemovedBlanks} blank lines");
        }
        catch (OperationCanceledException) { }
        finally { End(); }
        ShowFigures();
        ShowChanges();
        if (SearchBar.Visibility == Visibility.Visible) Search(jump: false);
        if (!done) return;
        // leave the full bar for a moment, so that short work can be seen to finish
        Bar.Value = 100;
        Bar.Visibility = Visibility.Visible;
        await Task.Delay(600);
        if (!IsBusy) Bar.Visibility = Visibility.Hidden;
    }

    private void UndoClick(object sender, RoutedEventArgs e)
    {
        if (IsBusy || _corrected is not { } before) return;
        var path = _path;
        ForgetResult();
        Original.Text = before;
        _path = path;
        SetEnabled(true);
        SetStatus(() => T("Undone — original text restored"));
    }

    // ── Changes ──────────────────────────────────────────────────

    /// <summary>The marks belong to the corrected text. They are hidden while it differs, and return when an edit is undone.</summary>
    private void ShowChanges()
    {
        bool valid = _changes.Count > 0 && _correctedLength == Original.TextLength && _corrected == Original.Text;
        _stops = valid ? [.. Enumerable.Range(0, _changes.Count).Where(i => !BelongsToPrevious(i))] : [];
        _stop = -1;
        ChangeBar.Visibility = valid ? Visibility.Visible : Visibility.Collapsed;
        Original.Mark(valid ? _changes : [], null);
        Result.Mark(valid ? _changes : [], null);
        ShowChangePosition();
    }

    /// <summary>Blank lines right after another change are no stop of their own.</summary>
    private bool BelongsToPrevious(int i)
    {
        if (i == 0 || _changes[i].Kind is not (FixChangeKind.BlanksAdded or FixChangeKind.BlanksRemoved)) return false;
        var (before, c) = (_changes[i - 1], _changes[i]);
        return before.Line + before.Count == c.Line && before.ResultLine + before.ResultCount == c.ResultLine;
    }

    private void ShowChangePosition()
    {
        ChangePosition.Text = $"{_stop + 1} / {_stops.Count}";
        PreviousChange.IsEnabled = _stop > 0;
        NextChange.IsEnabled = _stop < _stops.Count - 1;
    }

    private void GoToChange(int step)
    {
        _stop = Math.Clamp(_stop + step, 0, _stops.Count - 1);
        var change = _changes[_stops[_stop]];
        Original.Mark(_changes, change);
        Result.Mark(_changes, change);
        Original.ShowLine(change.Line);
        Result.ShowLine(change.ResultLine);
        ShowChangePosition();
    }

    private void PreviousChangeClick(object sender, RoutedEventArgs e) => GoToChange(-1);
    private void NextChangeClick(object sender, RoutedEventArgs e) => GoToChange(1);

    // ── Search ───────────────────────────────────────────────────

    private readonly DispatcherTimer _searchDelay;
    private List<int> _inOriginal = [], _inResult = [];
    private int _match = -1;

    private void WindowKeyDown(object sender, KeyEventArgs e)
    {
        if (!IsVisible) return;
        if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control) OpenSearch();
        else if (e.Key == Key.Escape && SearchBar.Visibility == Visibility.Visible) HideSearch();
        else return;
        e.Handled = true;
    }

    private void FindClick(object sender, RoutedEventArgs e) => OpenSearch();
    private void CloseSearchClick(object sender, RoutedEventArgs e) => HideSearch();
    private void PreviousMatchClick(object sender, RoutedEventArgs e) => GoToMatch(-1);
    private void NextMatchClick(object sender, RoutedEventArgs e) => GoToMatch(1);
    private void SearchChanged(object sender, TextChangedEventArgs e) => Search(jump: true);

    private void OpenSearch()
    {
        if (SearchBar.Visibility != Visibility.Visible)
        {
            SearchBar.Visibility = Visibility.Visible;
            Search(jump: false);
            UpdateLayout();   // a hidden field cannot take the focus
        }
        SearchField.Focus();
        SearchField.SelectAll();
    }

    private void HideSearch()
    {
        SearchBar.Visibility = Visibility.Collapsed;
        _searchDelay.Stop();
        foreach (var pane in new[] { Original, Result })
        {
            pane.MarkMatches([], 0);
            pane.ClearSelection();
        }
    }

    private void SearchKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        GoToMatch(Keyboard.Modifiers == ModifierKeys.Shift ? -1 : 1);
        e.Handled = true;
    }

    private static List<int> FindAll(string text, string word)
    {
        var found = new List<int>();
        for (int i = 0; word.Length > 0 && (i = text.IndexOf(word, i, StringComparison.OrdinalIgnoreCase)) >= 0; i += word.Length) found.Add(i);
        return found;
    }

    private void Search(bool jump)
    {
        _searchDelay.Stop();
        var word = SearchField.Text;
        _inOriginal = FindAll(Original.Text, word);
        _inResult = FindAll(Result.Text, word);
        _match = -1;
        Original.MarkMatches(_inOriginal, word.Length);
        Result.MarkMatches(_inResult, word.Length);
        if (jump) GoToMatch(1);
        ShowMatchCount();
    }

    private void ShowMatchCount()
    {
        int total = _inOriginal.Count + _inResult.Count;
        bool none = total == 0 && SearchField.Text.Length > 0;
        MatchCount.Text = total > 0 ? $"{_match + 1} / {total}" : none ? T("None") : "";
        if (none) MatchCount.Foreground = Brushes.IndianRed;
        else MatchCount.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        PreviousMatch.IsEnabled = NextMatch.IsEnabled = total > 0;
    }

    /// <summary>Goes through the matches of the original, then those of the result, and round again.</summary>
    private void GoToMatch(int step)
    {
        if (_searchDelay.IsEnabled) Search(jump: false);
        int total = _inOriginal.Count + _inResult.Count;
        if (total == 0) return;
        _match = _match < 0 && step < 0 ? total - 1 : (_match + step + total) % total;
        bool inResult = _match >= _inOriginal.Count;
        var (here, other) = inResult ? (Result, Original) : (Original, Result);
        int offset = inResult ? _inResult[_match - _inOriginal.Count] : _inOriginal[_match];
        other.ClearSelection();
        here.Select(offset, SearchField.Text.Length);
        if (ChangeBar.Visibility == Visibility.Visible) other.ShowLine(FixChanges.Counterpart(_changes, here.LineAt(offset), inResult));
        ShowMatchCount();
    }

    // ── Copy and save ────────────────────────────────────────────

    private void CopyClick(object sender, RoutedEventArgs e)
    {
        try { ClipboardText.Set(Result.Text); }
        catch (Win32Exception x)
        {
            MessageDialog.Show(Owner, "error", T("An error occurred"), x.Message);
            return;
        }
        SetStatus(() => T("📋  Copied to clipboard"));
    }

    private void SaveMoreClick(object sender, RoutedEventArgs e)
    {
        SaveBeside.IsEnabled = _path != null;
        SaveMore.ContextMenu.PlacementTarget = Save;
        SaveMore.ContextMenu.IsOpen = true;
    }

    private void SaveClick(object sender, RoutedEventArgs e)
    {
        if (_path != null) SaveNextToOriginal(_path);
        else SaveWithDialog();
    }

    private void SaveBesideClick(object sender, RoutedEventArgs e)
    {
        if (_path != null) SaveNextToOriginal(_path);
    }

    private void SaveAsClick(object sender, RoutedEventArgs e) => SaveWithDialog();

    private void SaveNextToOriginal(string source)
    {
        var target = Path.Combine(Path.GetDirectoryName(source)!, "[Fixed]" + Path.GetFileName(source));
        if (File.Exists(target))
        {
            var answer = MessageDialog.Show(Owner, "question", Loc.Tr("TextConverterPanel", "Warning"),
                $"{T(Loc.FilesExist, 1)}\n\n{Path.GetFileName(target)}", T(Loc.KeepBoth), T(Loc.Overwrite));
            if (answer == null) return;
            if (answer == true) target = BatchConverter.FreeName(target);
        }
        Write(target);
    }

    private void SaveWithDialog()
    {
        var folder = AppConfig.OutputDir;
        try { Directory.CreateDirectory(folder); }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { folder = ""; }
        var dialog = new SaveFileDialog
        {
            Title = T("Save As…"), Filter = FileTypes, DefaultExt = ".txt", InitialDirectory = folder,
            FileName = "[Fixed]" + (_path != null ? Path.GetFileName(_path) : "text.txt"),
        };
        if (dialog.ShowDialog(Owner) == true) Write(dialog.FileName);
    }

    private async void Write(string target)
    {
        if (IsBusy) return;
        var text = Result.Text;
        using var work = Begin();
        try { await Task.Run(() => TextMerger.Save(target, text, "UTF-8")); }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException)
        {
            Log.Write("❌ [Text Fixer] Save failed: " + x.Message);
            MessageDialog.Show(Owner, "error", T("Cannot save"), x.Message);
            return;
        }
        finally { End(); }
        SetStatus(() => T("💾  Saved: %1", Path.GetFileName(target)));
        Log.Write($"✅ [Text Fixer] Saved: {target}");
        ShownFolder.Open(Path.GetDirectoryName(target)!);
    }
}
