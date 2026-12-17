using System.Collections.Concurrent;
using System.ComponentModel;
using FileNexus.Core;

namespace FileNexus.App;

/// <summary>A file in a list that shows how far each file is and what has become of it.</summary>
public abstract class WorkRow(string path) : FileRow(path), INotifyPropertyChanged
{
    private int? _percent;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>How far this file is, or null while it is not being worked on.</summary>
    public int? Percent { get => _percent; set { if (_percent != value) { _percent = value; Refresh(); } } }
    public void Refresh() => PropertyChanged?.Invoke(this, new(null));

    public override bool Working => _percent != null;
    /// <summary>Colour of the status: good, caution, bad or nothing.</summary>
    public abstract string State { get; }
    public abstract string Status { get; }
    public abstract string? Tip { get; }
    public override string Caption => Working ? $"{Name}, {_percent}%" : $"{Name}, {Status}";
}

/// <typeparam name="T">What is known about a file once it is finished.</typeparam>
public abstract class WorkRow<T>(string path) : WorkRow(path) where T : class
{
    private T? _result;

    public T? Result
    {
        get => _result;
        set
        {
            _result = value;
            if (Percent != null) Percent = null; else Refresh();
        }
    }
}

/// <summary>Puts the progress of a running job into the rows of its files.</summary>
public sealed class RowProgress<T>(FileTable table) where T : class
{
    private readonly ConcurrentQueue<T> _finished = new();
    private List<WorkRow<T>> _rows = [];
    private int _done;

    public void Start()
    {
        (_rows, _done) = ([.. table.Rows.Cast<WorkRow<T>>()], 0);
        foreach (var row in _rows) row.Result = null;
    }

    /// <summary>The next file is finished. Can be called from any thread.</summary>
    public void Finished(T result) => _finished.Enqueue(result);

    /// <summary>Shows what has happened since the last look.</summary>
    public void Show(FileProgress now)
    {
        while (_finished.TryDequeue(out var result)) _rows[_done++].Result = result;
        if (now.Name is not { Length: > 0 } || now.Done != _done) return;
        var row = _rows[_done];
        if (row.Percent == null) table.Follow(row);
        row.Percent = now.FilePercent;
    }

    public void End()
    {
        Show(default);
        foreach (var row in _rows) row.Percent = null;   // the one that was interrupted
    }
}
