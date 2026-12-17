using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using FileNexus.Core;

namespace FileNexus.App;

/// <summary>
/// Progress of a list of files: all together, and below it the file being worked on.
/// The second bar appears only for files that take a moment; with many small files it would just flicker.
/// </summary>
public partial class ProgressView : UserControl, IProgress<FileProgress>
{
    private static readonly TimeSpan Moment = TimeSpan.FromMilliseconds(300);

    private readonly DispatcherTimer _look = new() { Interval = TimeSpan.FromMilliseconds(50) }, _longFile = new() { Interval = Moment };
    private readonly Lock _lock = new();
    private FileProgress _latest;
    private Func<string> _activity = () => "";
    private int _total, _file;
    private bool _fileShown;

    public ProgressView()
    {
        InitializeComponent();
        _look.Tick += (_, _) => Show();
        _longFile.Tick += (_, _) => { _longFile.Stop(); ShowFileBar(true); };
    }

    /// <param name="activity">What is being done, in the current language.</param>
    public void Start(Func<string> activity, int total, string first)
    {
        (_activity, _total, _file) = (activity, total, -1);
        Jump(AllBar, 0);
        Report(new(0, first, 0, 0));
        Show();
        _look.Start();
        Visibility = Visibility.Visible;
    }

    /// <summary>Can be called from any thread and as often as wanted; the window looks at the latest state a few times a second.</summary>
    public void Report(FileProgress p)
    {
        lock (_lock) _latest = p;
    }

    private void Show()
    {
        FileProgress p;
        lock (_lock) p = _latest;
        if (p.Done >= _total) return;
        if (p.Done != _file)
        {
            // still waiting for the last file to become a long one: it was short
            if (_longFile.IsEnabled) ShowFileBar(false);
            _file = p.Done;
            Jump(FileBar, 0);
            _longFile.Stop();
            _longFile.Start();
        }
        AllText.Text = $"{_activity()}  {p.Done + 1:N0} / {_total:N0}";
        AllPercent.Text = $"{(int)p.Percent}%";
        FileText.Text = p.Name;
        FilePercent.Text = $"{p.FilePercent}%";
        AutomationProperties.SetName(AllBar, AllText.Text);
        AutomationProperties.SetName(FileBar, p.Name);
        Glide(AllBar, p.Percent);
        Glide(FileBar, p.FilePercent);
    }

    public void Stop()
    {
        _look.Stop();
        _longFile.Stop();
        ShowFileBar(false);
        Visibility = Visibility.Hidden;
    }

    private void ShowFileBar(bool show)
    {
        if (show == _fileShown) return;
        _fileShown = show;
        FileBar.BeginAnimation(OpacityProperty, new DoubleAnimation(show ? 0.7 : 0, TimeSpan.FromMilliseconds(200)));
        FilePercent.BeginAnimation(OpacityProperty, new DoubleAnimation(show ? 1 : 0, TimeSpan.FromMilliseconds(200)));
    }

    private static void Jump(ProgressBar bar, double value)
    {
        bar.BeginAnimation(RangeBase.ValueProperty, null);
        bar.Value = value;
    }

    private static void Glide(ProgressBar bar, double value) =>
        bar.BeginAnimation(RangeBase.ValueProperty, new DoubleAnimation(value, TimeSpan.FromMilliseconds(250)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } });
}
