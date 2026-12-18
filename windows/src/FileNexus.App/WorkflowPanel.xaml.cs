using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using FileNexus.Core;
using Microsoft.VisualBasic.FileIO;
using Microsoft.Win32;

namespace FileNexus.App;

/// <summary>
/// Several functions in a row, each on the results of the one before. A step has no options of its own:
/// it works with those set in its function, so what is tried out there is what happens here.
/// </summary>
public partial class WorkflowPanel : UserControl, ITabPanel
{
    private static readonly WorkflowStep[] All = [WorkflowStep.Fix, WorkflowStep.Merge, WorkflowStep.Epub, WorkflowStep.Tag];
    private static readonly string[] Keys = ["fix", "merge", "epub", "tag"];

    private readonly StepCard[] _cards = new StepCard[All.Length];
    /// <summary>How each step ended, and what it says about that; forgotten when the list or the steps change.</summary>
    private readonly string[] _states = ["", "", "", ""];
    private readonly string?[] _notes = new string?[All.Length];

    private CancellationTokenSource? _work;
    /// <summary>Title and detail of the last result; null until there is one, and after the list has changed.</summary>
    private Func<(string, string)>? _result;
    private IReadOnlyList<string> _saved = [];

    /// <summary>The rows while the first step goes through them one by one, and how many of them it has done.</summary>
    private List<FlowRow>? _first;
    private int _marked;
    private string _firstTitle = "";

    public WorkflowPanel()
    {
        InitializeComponent();
        for (int i = 0; i < All.Length; i++)
        {
            var step = All[i];
            var card = _cards[i] = new StepCard();
            card.Switch.Click += (_, _) => OptionChanged();
            card.Opened += () => Open(step);
            if (i > 0)
            {
                var line = new System.Windows.Shapes.Rectangle { Width = 2, Height = 8, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(24, 0, 0, 0) };
                line.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "Border");
                Cards.Children.Add(line);
            }
            Cards.Children.Add(card);
        }
        AppConfig.OutputDirChanged += (old, now) => { if (Folder.Text == old) Folder.Text = now; };
        FileDrop.Attach(this, Files.Zone, paths => !IsBusy && paths.Any(p => BulkFixer.IsText(p) || Directory.Exists(p)), Add);
        Run.Looked += Looked;
        // the options of the other functions may have changed since this screen was last looked at
        IsVisibleChanged += (_, _) => { if (IsVisible && !IsBusy) { ShowSteps(); ShowState(); } };
    }

    public bool IsBusy => _work != null;
    public void Stop() => _work?.Cancel();
    public RunBar Bar => Run;
    public bool Wants(string[] paths) => paths.Length > 0 && paths.All(BulkFixer.IsText);
    public void Take(string[] paths) => Add(paths);

    private static string T(string source, params object[] args) => Loc.Tr("WorkflowPanel", source, args);
    private Window Owner => Window.GetWindow(this);
    private MainWindow? Main => Window.GetWindow(this) as MainWindow ?? Application.Current?.MainWindow as MainWindow;
    private IEnumerable<FlowRow> Rows => Files.Table.Rows.Cast<FlowRow>();

    // ── Text ─────────────────────────────────────────────────────

    public void Retranslate()
    {
        Files.Retranslate();
        Files.Table.SetHeaders(Loc.Tr("BulkFixerFileList", "Filename"), Loc.Tr("BulkFixerFileList", "Path"), T(Loc.Status));
        Files.Table.SetEmptyNote(Loc.Tr("BulkFixerDropZone", "Drag files or folders here"), Loc.Tr("BulkFixerDropZone", "TXT (*.txt) supported"));
        StepsTitle.Text = T(Loc.FlowSteps);
        StepsNote.Text = T(Loc.FlowOrder);
        NameTitle.Text = T(Loc.ResultName);
        System.Windows.Automation.AutomationProperties.SetName(NameField, NameTitle.Text);
        FolderTitle.Text = T(Loc.SaveFolder);
        Folder.SetLabels(FolderTitle.Text, Loc.Tr("TextConverterPanel", "Blank = save next to source file"));
        LastOnly.Content = T(Loc.LastOnly);
        LastOnlyNote.Text = T(Loc.LastOnlyNote);
        Run.SetLabels(T(Loc.RunAll), T(Loc.Stop), "flow_line", Loc.Tr("TextMergerPanel", "Undo"));
        ShowSteps();
        ShowState();
    }

    private static string Title(WorkflowStep step) => T(step switch
    {
        WorkflowStep.Fix => Loc.StepFix, WorkflowStep.Merge => Loc.StepMerge, WorkflowStep.Epub => Loc.StepEpub, _ => Loc.StepTag,
    });

    /// <summary>The function a step belongs to, and the options it takes from there, in a few words.</summary>
    private static (string Function, string Options) Source(WorkflowStep step, MainWindow? main) => step switch
    {
        WorkflowStep.Fix => ("Bulk Fixer", main?.Bulk.FixChoice.Preset ?? ""),
        WorkflowStep.Merge => ("Text Merger", T(main?.Merger.WithSeparator == true ? Loc.WithSeparator : Loc.NoSeparator)),
        WorkflowStep.Epub => ("Text Converter", T(main?.Converter.BookInfo.Cover != null ? Loc.WithCover : Loc.WithoutCover)),
        _ => ("Tag Editor", main?.Tags.AddingTags?.Shown ?? T(Loc.NoTag)),
    };

    /// <summary>A step without anything to do cannot be on.</summary>
    private bool Possible(WorkflowStep step) => step != WorkflowStep.Tag || Main?.Tags.AddingTags != null;
    private bool On(WorkflowStep step) => _cards[(int)step].Switch.IsChecked == true && Possible(step);
    private List<WorkflowStep> Chosen => [.. All.Where(On)];

    private void ShowSteps()
    {
        var main = Main;
        int number = 0;
        foreach (var step in All)
        {
            var card = _cards[(int)step];
            bool on = On(step);
            if (on) number++;
            card.Title = Title(step);
            card.Switch.IsEnabled = !IsBusy && Possible(step);
            var (function, options) = Source(step, main);
            card.Describe(_notes[(int)step] ?? (!Possible(step) ? options : options.Length > 0 ? $"{function}  ·  {options}" : function), IsBusy || _states[(int)step] == "bad" ? null : T(Loc.ChangeOptions));
            card.Show(on ? _states[(int)step] : "off", number);
        }
        NameArea.Visibility = On(WorkflowStep.Merge) ? Visibility.Visible : Visibility.Collapsed;
        NameField.Tag = Files.Table.Rows.FirstOrDefault() is { } first ? T(Loc.BlankName, Workflow.MergedName("", first.Path)) : T(Loc.BlankNameFolder);
    }

    /// <summary>What the run bar says.</summary>
    private void ShowState()
    {
        int n = Files.Table.Rows.Count;
        var steps = Chosen;
        var (title, detail) = _result?.Invoke() ?? (n == 0 ? (T(Loc.FlowEmpty), "") : steps.Count == 0 ? (T(Loc.FlowNoStep), "")
            : (T(Loc.FlowReady, $"{n:N0}", steps.Count), string.Join("  →  ", steps.Select(Title))));
        Run.SetText(title, detail);
        if (_result == null) (Run.Mark, Run.Results) = ("", []);
        Run.CanStart = n > 0 && steps.Count > 0;
        Run.CanUndo = _saved.Count > 0;
    }

    /// <summary>What the last run has left on the screen no longer fits.</summary>
    private void Forget()
    {
        _result = null;
        for (int i = 0; i < All.Length; i++) (_states[i], _notes[i]) = ("", null);
        foreach (var row in Rows) row.Set("");
    }

    private void ListChanged()
    {
        Forget();
        ShowSteps();
        ShowState();
    }

    private void OptionChanged() => ListChanged();

    private void Open(WorkflowStep step)
    {
        if (Main is not { } main) return;
        Forget();   // the options may change there: what the last run says would no longer be true
        ShowState();
        main.Open(step switch { WorkflowStep.Fix => main.Bulk, WorkflowStep.Merge => main.Merger, WorkflowStep.Epub => main.Converter, _ => main.Tags }, fromFlow: true);
        if (step == WorkflowStep.Tag) main.Tags.ShowAdding();
    }

    // ── Settings ─────────────────────────────────────────────────

    public void LoadSettings(JsonObject s)
    {
        Folder.Text = AppConfig.Get(s, "out_dir", AppConfig.TabFolder);
        for (int i = 0; i < All.Length; i++) _cards[i].Switch.IsChecked = AppConfig.Get(s, Keys[i], All[i] != WorkflowStep.Tag);
        LastOnly.IsChecked = AppConfig.Get(s, "last_only", true);
        ShowSteps();
        ShowState();
    }

    public void SaveSettings(JsonObject s)
    {
        AppConfig.KeepFolder(s, "out_dir", Folder.Text);
        for (int i = 0; i < All.Length; i++) s[Keys[i]] = _cards[i].Switch.IsChecked == true;
        s["last_only"] = LastOnly.IsChecked == true;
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
        ShowSteps();
        ShowState();
    }

    private void SetEnabled(bool on)
    {
        foreach (var c in new UIElement[] { NameField, Folder, LastOnly }) c.IsEnabled = on;
        foreach (var card in _cards) card.Switch.IsEnabled = on;
        Files.Locked = !on;
        Run.Busy = !on;
    }

    private void Warn(string message) => MessageDialog.Show(Owner, "warn", Loc.Tr("TextConverterPanel", "Warning"), message);

    private void PickFiles()
    {
        var dialog = new OpenFileDialog { Title = Loc.Tr("BulkFixerPanel", "Add Files"), Multiselect = true, Filter = "TXT|*.txt" };
        if (dialog.ShowDialog(Owner) == true) Add(dialog.FileNames);
    }

    private void PickFolder()
    {
        var dialog = new OpenFolderDialog { Title = Loc.Tr("BulkFixerPanel", "Add Folder") };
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
            var count = new Progress<int>(n => { if (IsBusy) Run.SetText(Loc.Tr("BulkFixerPanel", "Scanning... %1 found", $"{n:N0}")); });
            found = await Task.Run(() => FileScanner.Scan(paths, p => BulkFixer.IsText(p) && (!BulkPanel.Earlier(p) || paths.Contains(p)), found: count, cancel: work.Token), work.Token);
        }
        catch (OperationCanceledException) { }
        finally { End(); }
        if (found == null) return;
        var fresh = found.Where(known.Add).ToList();
        if (fresh.Count > 0)
        {
            Files.Table.Append(fresh.Select(p => new FlowRow(p)));
            Log.Write($"[Workflow] Added {fresh.Count} files (total {Files.Table.Rows.Count})");
        }
        else if (found.Count == 0) Warn(Loc.Tr("BulkFixerPanel", "No TXT files found in the folder."));
    }

    // ── Run ──────────────────────────────────────────────────────

    /// <summary>The steps that are on, with the options their functions have right now.</summary>
    private WorkflowPlan? Plan()
    {
        if (Main is not { } main) return null;
        return new(
            Fix: On(WorkflowStep.Fix) ? main.Bulk.FixChoice.Options : null,
            Merge: On(WorkflowStep.Merge),
            Separator: main.Merger.WithSeparator,
            Epub: On(WorkflowStep.Epub) ? main.Converter.BookInfo : null,
            Tag: On(WorkflowStep.Tag) ? main.Tags.AddingTags?.Rule : null,
            Name: NameField.Text.Trim(), Folder: Folder.Text, LastOnly: LastOnly.IsChecked == true);
    }

    /// <summary>Names the step in front of the file that is being worked on.</summary>
    private sealed class Named(IProgress<FileProgress> bar, Func<string> step) : IProgress<FileProgress>
    {
        public void Report(FileProgress p) => bar.Report(p.Name.Length > 0 ? p with { Name = $"{step()}  ·  {p.Name}" } : p);
    }

    private async void Start()
    {
        if (IsBusy) return;
        var files = Files.Table.Rows.Select(r => r.Path).ToList();
        if (files.Count == 0 || Plan() is not { Steps.Count: > 0 } plan) return;
        if (!Folder.Ready()) return;
        plan = plan with { Folder = Folder.Text };

        var titles = plan.Steps.ToDictionary(s => s, Title);
        var current = titles[plan.Steps[0]];
        using var work = Begin();
        Forget();
        (_first, _marked, _firstTitle) = ([.. Rows], 0, current);
        Run.StartProgress(files.Count, Path.GetFileName(files[0]));
        Log.Write($"▶ [Workflow] {files.Count} files — {string.Join(" → ", plan.Steps)}");
        WorkflowResult result;
        try
        {
            result = await Task.Run(() => Workflow.Run(files, plan, s => Loc.Tr("FileNexusSuite", s),
                (step, n) => { current = titles[step]; Dispatcher.BeginInvoke(() => Began(step, n, step == plan.Steps[0])); },
                (step, n) => Dispatcher.BeginInvoke(() => Ended(step, n)),
                new Named(Run, () => current), work.Token));
        }
        finally
        {
            Run.EndProgress();
            _first = null;
            End();
        }
        Report(result, plan);
    }

    private void Began(WorkflowStep step, int files, bool first)
    {
        if (!IsBusy) return;
        if (!first)
        {
            FirstDone();
            Run.StartProgress(files, "");
        }
        (_states[(int)step], _notes[(int)step]) = ("run", T(Loc.StepWorking));
        ShowSteps();
    }

    private void Ended(WorkflowStep step, int made)
    {
        if (!IsBusy) return;
        (_states[(int)step], _notes[(int)step]) = ("good", T(Loc.FilesDone, $"{made:N0}"));
        ShowSteps();
    }

    /// <summary>The first step goes through the files of the list, so the list can show how far it is.</summary>
    private void Looked(FileProgress now)
    {
        if (_first is not { } rows) return;
        for (; _marked < Math.Min(now.Done, rows.Count); _marked++) rows[_marked].Set("good", _firstTitle);
        if (now.Name.Length == 0 || now.Done >= rows.Count) return;
        if (rows[now.Done].Percent == null) Files.Table.Follow(rows[now.Done]);
        rows[now.Done].Percent = now.FilePercent;
    }

    private void FirstDone()
    {
        if (_first is not { } rows) return;
        _first = null;
        foreach (var row in rows) row.Set("good", _firstTitle);
    }

    private void Report(WorkflowResult r, WorkflowPlan plan)
    {
        foreach (var p in r.Saved) Log.Write("  → " + p);
        foreach (var f in r.Failures) Log.Write($"  ✗ {f.Name}: {f.Message}");
        _saved = r.Saved;
        string kept = r.Saved.Count == 0 ? T(Loc.FlowNothingSaved) : T(Loc.FlowKept, $"{r.Saved.Count:N0}");
        // a step that was interrupted has neither succeeded nor failed
        for (int i = 0; i < All.Length; i++) if (_states[i] == "run") (_states[i], _notes[i]) = ("", null);

        if (r.FailedAt is { } failed)
        {
            (_states[(int)failed], _notes[(int)failed]) = ("bad", r.Failures.Count > 0 ? T(Loc.StepFailed, r.Failures[0].Name) + (r.Failures.Count > 1 ? $" (+{r.Failures.Count - 1})" : "") : null);
            var broken = r.Failures.Select(f => f.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var row in Rows)
                if (broken.Contains(row.Name)) row.Set("bad", tip: r.Failures.First(f => f.Name.Equals(row.Name, StringComparison.OrdinalIgnoreCase)).Message);
                else row.Set("");
            var title = Title(failed);
            _result = () => (T(Loc.FlowFailed, title), kept);
            (Run.Mark, Run.Results) = ("bad", []);
        }
        else if (r.Cancelled)
        {
            foreach (var row in Rows) row.Set("");
            _result = () => (T(Loc.FlowCancelled), kept);
            (Run.Mark, Run.Results) = ("caution", []);
        }
        else
        {
            foreach (var row in Rows) row.Set("good");
            var steps = string.Join("  →  ", plan.Steps.Select(Title));
            _result = () => (T(Loc.FlowDone, $"{r.Saved.Count:N0}"), r.Damaged > 0 ? T(Loc.FlowDamaged, $"{r.Damaged:N0}") : steps);
            (Run.Mark, Run.Results) = (r.Damaged > 0 ? "caution" : "good", r.Final);
            if (r.Final.Count > 0) Run.Shown = r.Final.Count == 1 ? r.Final[0] : Path.GetDirectoryName(r.Final[0])!;
        }
        ShowSteps();
        ShowState();
        Log.Write(r.FailedAt != null ? $"❌ [Workflow] Stopped at {r.FailedAt}" : r.Cancelled ? "■ [Workflow] Stopped" : $"✅ [Workflow] Done — {r.Final.Count} files");

        if (r.FailedAt is { } step)
            MessageDialog.Show(Owner, "error", T(Loc.FlowFailed, Title(step)),
                string.Join('\n', r.Failures.Take(10).Select(f => $"  • {f.Name}: {f.Message}")) + (r.Failures.Count > 10 ? $"\n… +{r.Failures.Count - 10}" : "") + "\n\n" + kept);
    }

    private void Undo()
    {
        if (IsBusy || _saved.Count == 0) return;
        int deleted = 0;
        List<string> left = [], errors = [];
        foreach (var path in _saved)
            try
            {
                // recycle bin, so a file edited since then can still be recovered
                if (File.Exists(path)) FileSystem.DeleteFile(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
                deleted++;
            }
            catch (Exception x) when (x is IOException or UnauthorizedAccessException or OperationCanceledException)
            {
                if (File.Exists(path)) left.Add(path);
                errors.Add($"  • {Path.GetFileName(path)}: {x.Message}");
            }
        _saved = left;
        Forget();
        _result = () => (T(Loc.FlowUndone, $"{deleted:N0}"), "");
        (Run.Mark, Run.Results) = (errors.Count > 0 ? "caution" : "good", []);
        ShowSteps();
        ShowState();
        Log.Write($"↩ [Workflow] Undo — {deleted} files, {errors.Count} failed");
        if (errors.Count > 0) Warn(string.Join('\n', errors.Take(10)));
    }
}
