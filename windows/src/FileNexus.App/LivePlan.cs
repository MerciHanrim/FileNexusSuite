using System.Windows.Threading;
using FileNexus.Core;

namespace FileNexus.App;

/// <summary>Keeps the new names on screen in step with the files and options, without a preview button.</summary>
/// <param name="names">Reads the options and returns the calculation, which then runs in the background.</param>
/// <param name="show">Gets the new name of every item, and what renaming them would do.</param>
public sealed class LivePlan
{
    private readonly DispatcherTimer _wait = new(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(120) };
    private readonly Func<Func<List<RenamePair>>> _names;
    private readonly Action<List<RenamePair>, RenamePlan> _show;
    private int _version;

    public LivePlan(Func<Func<List<RenamePair>>> names, Action<List<RenamePair>, RenamePlan> show)
    {
        (_names, _show) = (names, show);
        _wait.Tick += (_, _) => _ = Now();
    }

    /// <summary>A file or an option has changed. Waits a moment, as more letters may follow.</summary>
    public void Changed()
    {
        Hold();
        _wait.Start();
    }

    /// <summary>Leaves the screen as it is until the next change.</summary>
    public void Hold()
    {
        _version++;
        _wait.Stop();
    }

    /// <returns>The plan that is on screen now, or null when something has changed in the meantime.</returns>
    public async Task<RenamePlan?> Now()
    {
        Hold();
        int version = _version;
        var names = _names();
        var (list, plan) = await Task.Run(() =>
        {
            var all = names();
            return (all, RenameBatch.Plan(all));
        });
        if (version != _version) return null;
        _show(list, plan);
        return plan;
    }
}
