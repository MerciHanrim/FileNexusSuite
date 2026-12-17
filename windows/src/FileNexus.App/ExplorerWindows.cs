using System.IO;
using System.Runtime.InteropServices;

namespace FileNexus.App;

/// <summary>
/// A folder cannot be renamed while an Explorer window shows something inside it.
/// Such windows go to a folder further up and come back to the renamed folder afterwards.
/// </summary>
public sealed class ExplorerWindows
{
    private readonly List<(dynamic Window, string Folder)> _windows = [];
    private readonly HashSet<string> _renamed;

    public int Count => _windows.Count;

    /// <summary>Finds the windows that show one of the folders or something inside it.</summary>
    public ExplorerWindows(IEnumerable<string> renamed)
    {
        _renamed = renamed.ToHashSet(StringComparer.OrdinalIgnoreCase);
        Guard(() =>
        {
            if (Type.GetTypeFromProgID("Shell.Application") is not { } type || Activator.CreateInstance(type) is not { } shell) return;
            foreach (var window in ((dynamic)shell).Windows())
                if (Shown(window) is string folder && Outside(folder) != folder) _windows.Add((window, folder));
        });
    }

    public async Task MoveAway()
    {
        foreach (var (window, folder) in _windows) Guard(() => window.Navigate2(Outside(folder)));
        // navigating takes a moment; the rename itself waits a little longer if this was not enough
        for (int i = 0; i < 20 && _windows.Exists(w => Shown(w.Window) is string now && Outside(now) != now); i++) await Task.Delay(100);
    }

    /// <param name="moved">Where a folder is now.</param>
    public void Return(Func<string, string> moved)
    {
        foreach (var (window, folder) in _windows)
            if (moved(folder) is var target && Directory.Exists(target)) Guard(() => window.Navigate2(target));
    }

    /// <summary>The closest folder that is neither renamed nor inside a renamed one.</summary>
    private string Outside(string folder)
    {
        var result = folder;
        for (var f = folder; f != null; f = Path.GetDirectoryName(f))
            if (_renamed.Contains(f)) result = Path.GetDirectoryName(f) ?? f;
        return result;
    }

    private static string? Shown(dynamic window)
    {
        string? path = null;
        Guard(() => path = window.Document.Folder.Self.Path as string);
        return path != null && Path.IsPathFullyQualified(path) ? path : null;
    }

    /// <summary>Windows may be closed at any time, and special views have no folder. Neither must stop the rename.</summary>
    private static void Guard(Action action)
    {
        try { action(); }
        catch (Exception e) when (e is COMException or InvalidCastException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException or UnauthorizedAccessException or ArgumentException) { }
    }
}
