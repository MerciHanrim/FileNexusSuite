using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using FileNexus.Core;

namespace FileNexus.App;

/// <summary>The bar at the bottom of a screen: what can be done, how far it is or how it ended, and the button that starts and stops it.</summary>
public partial class RunBar : UserControl, IProgress<FileProgress>
{
    /// <summary>The second click of a double click on the start button must not stop the work again.</summary>
    private static readonly TimeSpan DoubleClick = TimeSpan.FromMilliseconds(600);

    private readonly DispatcherTimer _look = new() { Interval = TimeSpan.FromMilliseconds(50) };
    private readonly Lock _lock = new();
    private FileProgress _latest;
    private string _start = "", _stop = "", _icon = "", _undo = "", _undoMeans = "", _open = "";
    private bool _busy, _canStart, _canUndo;
    private DateTime _since;
    private int _total;

    public RunBar()
    {
        InitializeComponent();
        _look.Tick += (_, _) => Look();
        SizeChanged += (_, e) => { if (e.WidthChanged) FitSoon(); };
    }

    public event Action? Started, Stopped;
    /// <summary>The result is to be taken back.</summary>
    public event Action? Undone;
    /// <summary>The state of the work, a few times a second.</summary>
    public event Action<FileProgress>? Looked;

    public void SetLabels(string start, string stop, string icon, string undo = "", string undoMeans = Loc.UndoMeans)
    {
        (_start, _stop, _icon) = (start, stop, icon);
        (_undo, _undoMeans, _open) = (undo, Loc.Tr("", undoMeans), Loc.Tr("TextMergerPanel", "Open in Explorer"));
        AutomationProperties.SetName(UndoButton, _undo);
        AutomationProperties.SetName(OpenButton, _open);
        (NextButton.Content, NextButton.ToolTip) = (Loc.Tr("", Loc.Next), Loc.Tr("", Loc.NextMeans));
        ShowButtons();
    }

    public void SetText(string title, string detail = "")
    {
        Title.Text = title;
        Detail.Text = detail;
        Detail.Visibility = detail.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private string _mark = "";
    /// <summary>How the work ended: good, caution or bad. Empty while there is nothing to tell.</summary>
    public string Mark
    {
        set
        {
            if (_mark == value) return;
            _mark = value;
            Badge.Visibility = value.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (value.Length == 0) return;
            BadgeIcon.Kind = value switch { "good" => "check_line", "bad" => "close_line", _ => "warn" };
            var color = value switch { "good" => "Good", "bad" => "Warn", _ => "Caution" };
            BadgeIcon.SetResourceReference(Icon.ForegroundProperty, color);
            BadgeGround.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, color);
            var grow = new DoubleAnimation(0.6, 1, TimeSpan.FromMilliseconds(220)) { EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.5 } };
            Pop.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleXProperty, grow);
            Pop.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleYProperty, grow);
        }
    }

    // ── What to do with the result ───────────────────────────────

    private IReadOnlyList<string> _results = [];
    private string _shown = "";
    /// <summary>The files that were just made. Another function can go on with them.</summary>
    public IReadOnlyList<string> Results { set { (_results, _shown) = (value, ""); ShowButtons(); } }
    /// <summary>The file or folder that Explorer can show. To be set after the results.</summary>
    public string Shown { set { _shown = value; ShowButtons(); } }

    private void OpenClick(object sender, RoutedEventArgs e)
    {
        if (System.IO.Path.Exists(_shown)) ShownFolder.Open(_shown);
        else MessageDialog.Show(Window.GetWindow(this), "warn", Loc.Tr("TextMergerPanel", "Warning"), Loc.Tr("TextMergerPanel", "File not found.") + "\n" + _shown);
    }

    private void NextClick(object sender, RoutedEventArgs e)
    {
        var files = _results.Where(System.IO.File.Exists).ToArray();
        if (files.Length == 0)
        {
            MessageDialog.Show(Window.GetWindow(this), "warn", Loc.Tr("TextMergerPanel", "Warning"), Loc.Tr("TextMergerPanel", "File not found."));
            return;
        }
        var menu = new ContextMenu { PlacementTarget = NextButton, Placement = PlacementMode.Top };
        foreach (var (name, icon, enabled, go) in (Window.GetWindow(this) as MainWindow)?.NextSteps(this, files) ?? [])
        {
            var picture = new Icon { Kind = icon, Width = 18, Height = 18, Margin = new Thickness(0, 0, 10, 0) };
            picture.SetResourceReference(Icon.ForegroundProperty, "Accent");
            var item = new MenuItem { Header = new StackPanel { Orientation = Orientation.Horizontal, Children = { picture, new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center } } }, IsEnabled = enabled };
            AutomationProperties.SetName(item, name);
            item.Click += (_, _) => go();
            menu.Items.Add(item);
        }
        if (menu.Items.Count > 0) menu.IsOpen = true;
    }

    /// <summary>The line in bold.</summary>
    public string Text => Title.Text;

    public bool CanStart { set { _canStart = value; ShowButtons(); } }
    public bool CanUndo { set { _canUndo = value; ShowButtons(); } }

    /// <summary>While busy, the button stops the work.</summary>
    public bool Busy { set { (_busy, _since) = (value, DateTime.UtcNow); ShowButtons(); } }

    private void ShowButtons()
    {
        Main.Content = _busy ? _stop : _start;
        Icon.SetKind(Main, _busy ? "" : _icon);
        Main.IsEnabled = _busy || _canStart;
        UndoButton.Visibility = _canUndo && !_busy ? Visibility.Visible : Visibility.Collapsed;
        NextButton.Visibility = _results.Count > 0 && !_busy ? Visibility.Visible : Visibility.Collapsed;
        OpenButton.Visibility = _shown.Length > 0 && !_busy ? Visibility.Visible : Visibility.Collapsed;
        FitSoon();
    }

    private bool _fitting;
    /// <summary>Once after all changes. Not whenever the buttons change their size: that would go round in circles.</summary>
    private void FitSoon()
    {
        if (_fitting) return;
        _fitting = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => { _fitting = false; Fit(); });
    }

    /// <summary>In a small window, two buttons show only their icon, so that there is room to say how the work ended.</summary>
    private void Fit()
    {
        const double text = 250;
        (UndoButton.Content, OpenButton.Content, UndoButton.ToolTip, OpenButton.ToolTip) = (_undo, _open, _undoMeans, null);
        if (ActualWidth == 0) return;
        UpdateLayout();   // the new texts have not been measured yet
        if (Main.ActualWidth + Main.Margin.Left + Buttons.DesiredSize.Width + text + 52 <= ActualWidth) return;
        (UndoButton.Content, OpenButton.Content, UndoButton.ToolTip, OpenButton.ToolTip) = (null, null, $"{_undo}: {_undoMeans}", _open);
    }

    private void MainClick(object sender, RoutedEventArgs e)
    {
        if (!_busy) { Started?.Invoke(); return; }
        if (DateTime.UtcNow - _since < DoubleClick) return;
        Main.IsEnabled = false;   // until the file being worked on has come to an end
        Stopped?.Invoke();
    }

    private void UndoClick(object sender, RoutedEventArgs e) => Undone?.Invoke();

    // ── Progress ─────────────────────────────────────────────────

    public void StartProgress(int total, string first)
    {
        _total = total;
        Bar.BeginAnimation(RangeBase.ValueProperty, null);
        Bar.Value = 0;
        Report(new(0, first, 0, 0));
        Look();
        _look.Start();
        (Idle.Visibility, Working.Visibility) = (Visibility.Collapsed, Visibility.Visible);
    }

    /// <summary>For a job that only tells how many steps are done.</summary>
    public IProgress<int> StartSteps(int total, string label)
    {
        StartProgress(total, label);
        return new Steps(n => Report(new(n, label, 0, n * 100.0 / total)));
    }

    /// <summary>For a job that only tells its percentage.</summary>
    public IProgress<int> StartPercent(string label)
    {
        StartProgress(0, "");
        (Position.Text, Current.Text) = (label, "");
        return new Steps(p => Report(new(0, label, p, p)));
    }

    /// <summary>Buttons for what comes after the work, next to the main one.</summary>
    public void AddTools(params Button[] buttons)
    {
        foreach (var b in buttons)
        {
            (b.Parent as Panel)?.Children.Remove(b);
            Tools.Children.Add(b);
            b.IsVisibleChanged += (_, _) => FitSoon();
        }
    }

    private sealed class Steps(Action<int> report) : IProgress<int> { public void Report(int value) => report(value); }

    public void EndProgress()
    {
        _look.Stop();
        (Idle.Visibility, Working.Visibility) = (Visibility.Visible, Visibility.Collapsed);
        // after the panel has written its result
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () => (Window.GetWindow(this) as MainWindow)?.JobDone(Title.Text, Detail.Text));
    }

    /// <summary>Can be called from any thread and as often as wanted.</summary>
    public void Report(FileProgress p)
    {
        lock (_lock) _latest = p;
    }

    private void Look()
    {
        FileProgress p;
        lock (_lock) p = _latest;
        if (p.Done < _total)
        {
            Position.Text = $"{p.Done + 1:N0} / {_total:N0}";
            Current.Text = p.Name;
        }
        Percent.Text = $"{(int)p.Percent}%";
        AutomationProperties.SetName(Bar, Position.Text);
        Bar.BeginAnimation(RangeBase.ValueProperty, new DoubleAnimation(p.Percent, TimeSpan.FromMilliseconds(250)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } });
        Looked?.Invoke(p);
    }
}
