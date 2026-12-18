using System.ComponentModel;
using System.Globalization;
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
    /// <summary>Whether the left text is still the one that was corrected.</summary>
    private bool _current;
    private int _stop = -1;
    /// <summary>The options the result was made with.</summary>
    private LineFixOptions? _used;
    private string _encoding = "";
    private int _damaged;
    /// <summary>What has just been done, until something changes.</summary>
    private Func<(string Title, string Detail)>? _note;

    public FixerPanel()
    {
        InitializeComponent();
        JoinedColor.Background = TextPane.BrushOf(FixChangeKind.Joined);
        RemovedColor.Background = TextPane.BrushOf(FixChangeKind.BlanksRemoved);
        AddedColor.Background = TextPane.BrushOf(FixChangeKind.BlanksAdded);
        _searchDelay = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(200) };
        _searchDelay.Tick += (_, _) => { if (SearchBar.IsVisible) Search(jump: false); else _searchDelay.Stop(); };
        _lookDelay = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(200) };
        _lookDelay.Tick += (_, _) => ShowFigures();
        Run.AddTools(CopyButton, Save, SaveMore);
        Options.MoveChoicesTo(Tools);
        SetEnabled(true);
        Options.Settings.Changed += () => { _note = null; ShowState(); };
        FileDrop.Attach(this, Zone, paths => !IsBusy && paths.Any(IsText), paths => Load(paths.First(IsText)));
        Loaded += (_, _) =>
        {
            Owner.PreviewKeyDown -= WindowKeyDown;
            Owner.PreviewKeyDown += WindowKeyDown;
        };
    }

    public bool IsBusy => _work != null;
    public void Stop() => _work?.Cancel();
    public RunBar Bar => Run;
    public bool Wants(string[] paths) => paths is [var one] && IsText(one);
    public void Take(string[] paths) => Load(paths[0]);

    private static string T(string source, params object[] args) => Loc.Tr("TextFixerPanel", source, args);
    private Window Owner => Window.GetWindow(this);
    private static bool IsText(string path) => path.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) && File.Exists(path);

    // ── Text ─────────────────────────────────────────────────────

    public void Retranslate()
    {
        Open.Content = T("Open File");
        Run.SetLabels(T("Fix"), T(Loc.Stop), "fix_line", T("Undo"), undoMeans: Loc.UndoFix);
        CopyButton.Content = T("Copy");
        Save.Content = T("Save");
        SaveBeside.Header = T("Save as [Fixed] beside original");
        SaveAs.Header = T("Save As…");
        Clear.ToolTip = T("Clear");
        Options.Retranslate(s => T(s));
        OriginalTitle.Text = Original.Caption = Loc.Title(T("// Original Text"));
        Original.Hint = T(Loc.PasteOrDrop);
        ResultTitle.Text = Result.Caption = Loc.Title(T("// Fixed Text"));
        Result.Hint = T("Fixed result will appear here...");
        SearchField.Tag = T("Enter keyword  (Enter: next,  Shift+Enter: prev)");
        PreviousMatch.ToolTip = PreviousChange.ToolTip = T("◀ Prev").Trim('◀', ' ');
        NextMatch.ToolTip = NextChange.ToolTip = T("Next ▶").Trim('▶', ' ');
        JoinedLegend.Text = T(Loc.MarkJoined);
        RemovedLegend.Text = T(Loc.MarkRemoved);
        AddedLegend.Text = T(Loc.MarkAdded);
        foreach (var (control, name) in new (UIElement, string)[]
        {
            (SaveMore, $"{Save.Content}…"), (FindButton, "Ctrl+F"), (Clear, (string)Clear.ToolTip), (SearchField, (string)SearchField.Tag), (CloseSearch, "Esc"),
            (PreviousMatch, (string)PreviousMatch.ToolTip), (NextMatch, (string)NextMatch.ToolTip), (PreviousChange, (string)PreviousChange.ToolTip), (NextChange, (string)NextChange.ToolTip),
        }) AutomationProperties.SetName(control, name);
        ShowFigures();
        ShowChangePosition();
        ShowMatchCount();
        ShowState();
    }

    private void Say(Func<string> title, Func<string>? detail = null)
    {
        _note = () => (title(), detail?.Invoke() ?? "");
        ShowState();
    }

    /// <summary>What can be done next, or how the correction ended.</summary>
    private void ShowState()
    {
        if (!IsInitialized) return;
        var (title, detail) = State();
        bool done = _note != null || (_result != null && _current && _used == Options.Settings.Value);
        Run.Mark = done ? "good" : "";
        if (!done) Run.Results = [];
        Run.SetText(Loc.Plain(title), detail);
    }

    private (string, string) State()
    {
        if (_note != null) return _note();
        if (Original.IsBlank) return (T(Loc.NothingToFix), "");
        if (_result is not { } r) return (T(Loc.TextReady), "");
        if (!_current || _used != Options.Settings.Value) return (T(Loc.Outdated), T(Loc.FixAgain));
        if (_changes.Count == 0) return (T(Loc.NothingWrong), "");
        return (T("🌿  Done — %1 merges, %2 blanks fixed", Number(r.JoinedLines), Number(r.RemovedBlanks)), T(Loc.LinesBecame, Number(Original.LineCount), Number(Result.LineCount)));
    }

    private static string Number(int n) => n.ToString("N0", CultureInfo.CurrentCulture);

    private readonly DispatcherTimer _lookDelay;

    private void ShowFigures()
    {
        _lookDelay.Stop();
        static string Lines(TextPane pane) => pane.TextLength == 0 ? "" : T(Loc.LineCount, Number(pane.LineCount));
        OriginalCount.Text = Lines(Original);
        ResultCount.Text = Lines(Result);
        FileName.Text = _path == null ? "" : $"{Path.GetFileName(_path)} · {_encoding}{(_damaged > 0 ? $" · � × {Number(_damaged)}" : "")}";
        FileName.ToolTip = _path;
        Clear.Visibility = Original.TextLength + Result.TextLength > 0 ? Visibility.Visible : Visibility.Hidden;
    }

    // ── Settings (same keys as v1.x) ─────────────────────────────

    private static readonly (string, string) SplitKeys = ("do_auto_split", "max_split_chars");

    public void LoadSettings(JsonObject s) => Options.Settings.Load(s, novel: true, SplitKeys);
    public void SaveSettings(JsonObject s) => Options.Settings.Save(s, SplitKeys);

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
        SetEnabled(true);
    }

    private void SetEnabled(bool on)
    {
        foreach (var c in new UIElement[] { Open, Clear, Options, Options.Choices }) c.IsEnabled = on;
        Original.IsReadOnly = !on;
        Run.CanStart = on && !Original.IsBlank;
        Run.CanUndo = on && _corrected != null;
        CopyButton.Visibility = Save.Visibility = SaveMore.Visibility = Result.TextLength > 0 ? Visibility.Visible : Visibility.Collapsed;
        CopyButton.IsEnabled = Save.IsEnabled = SaveMore.IsEnabled = on;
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

        var name = Path.GetFileName(path);
        var encoding = read.Encoding.ToUpperInvariant();
        ForgetResult();
        Original.Text = read.Text;
        (_path, _encoding, _damaged) = (path, encoding, read.Lossy ? read.TotalFailures : 0);
        Refresh();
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
        _used = null;
        _note = null;
        _changes = [];
        Result.Text = "";
        ShowChanges();
    }

    private void Refresh()
    {
        SetEnabled(true);
        ShowFigures();
        ShowState();
    }

    private void OriginalEdited()
    {
        if (!IsInitialized || IsBusy) return;
        if (Original.TextLength == 0) _path = null;   // what comes next is a new text
        _note = null;
        SetEnabled(true);
        ShowChanges();
        ShowState();
        _lookDelay.Stop();
        _lookDelay.Start();
        if (SearchBar.Visibility != Visibility.Visible) return;
        _searchDelay.Stop();
        _searchDelay.Start();
    }

    private void ClearClick(object sender, RoutedEventArgs e)
    {
        ForgetResult();
        Original.Text = "";
        _path = null;
        Refresh();
    }

    // ── Fix and undo ─────────────────────────────────────────────

    private async void Fix()
    {
        if (IsBusy || Original.IsBlank) return;
        var original = Original.Text;
        var options = Options.Settings.Value;
        _note = null;
        using var work = Begin();
        Run.Busy = true;
        try
        {
            IProgress<int>? shown = null;
            int percent = 0;
            var job = Task.Run(() =>
            {
                var r = LineFixer.Fix(original, options, new Steps(p => { percent = p; shown?.Report(p); }), work.Token);
                // an end without blank lines is not worth a mark
                return (r, r.Text.TrimEnd() == original.TrimEnd() ? [] : FixChanges.Find(original, r.Text));
            }, work.Token);
            // most texts are done before a bar could be read
            if (await Task.WhenAny(job, Task.Delay(250)) != job)
            {
                var bar = Run.StartPercent(Loc.Plain(T("✨  Fixing...")));
                bar.Report(percent);
                shown = bar;
            }
            var (result, changes) = await job;
            (_corrected, _correctedLength, _result, _changes, _used) = (original, Original.TextLength, result, changes, options);
            Result.Text = result.Text;
            Log.Write($"✅ [Text Fixer] Done — {result.JoinedLines} merges, {result.RemovedBlanks} blank lines");
        }
        catch (OperationCanceledException) { }
        finally
        {
            Run.EndProgress();
            Run.Busy = false;
            End();
        }
        ShowChanges();
        Refresh();
        if (SearchBar.Visibility == Visibility.Visible) Search(jump: false);
    }

    private sealed class Steps(Action<int> report) : IProgress<int> { public void Report(int value) => report(value); }

    private void UndoFix()
    {
        if (IsBusy || _corrected is not { } before) return;
        var path = _path;
        ForgetResult();
        Original.Text = before;
        _path = path;
        Refresh();
        Say(() => T("Undone — original text restored"));
    }

    // ── Changes ──────────────────────────────────────────────────

    /// <summary>The marks belong to the corrected text. They are hidden while it differs, and return when an edit is undone.</summary>
    private void ShowChanges()
    {
        _current = _corrected != null && _correctedLength == Original.TextLength && _corrected == Original.Text;
        bool valid = _current && _changes.Count > 0;
        _stops = valid ? [.. Enumerable.Range(0, _changes.Count).Where(i => !BelongsToPrevious(i))] : [];
        _stop = -1;
        ChangeBar.Visibility = Legend.Visibility = valid ? Visibility.Visible : Visibility.Collapsed;
        foreach (var (key, has) in new (UIElement, Func<FixChangeKind, bool>)[]
        {
            (JoinedKey, k => k == FixChangeKind.Joined), (RemovedKey, k => k == FixChangeKind.BlanksRemoved), (AddedKey, k => k is not (FixChangeKind.Joined or FixChangeKind.BlanksRemoved)),
        }) key.Visibility = _changes.Any(c => has(c.Kind)) ? Visibility.Visible : Visibility.Collapsed;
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
        ChangePosition.Text = _stop < 0 ? T(Loc.MarkedChanges, Number(_stops.Count)) : T(Loc.ChangeAt, Number(_stop + 1), Number(_stops.Count));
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
        MatchCount.SetResourceReference(TextBlock.ForegroundProperty, none ? "Warn" : "Muted");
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
        if (_current && _changes.Count > 0) other.ShowLine(FixChanges.Counterpart(_changes, here.LineAt(offset), inResult));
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
        Say(() => T("📋  Copied to clipboard"));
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
        var dialog = new SaveFileDialog
        {
            Title = T("Save As…"), Filter = FileTypes, DefaultExt = ".txt", InitialDirectory = AppConfig.Nearest(AppConfig.DialogFolder(_path)),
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
        Run.Results = [target];
        Run.Shown = target;
        Say(() => T("💾  Saved: %1", Path.GetFileName(target)), () => Path.GetDirectoryName(target)!);
        Log.Write($"✅ [Text Fixer] Saved: {target}");
    }
}
