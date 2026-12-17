using System.Diagnostics;

namespace FileNexus.App;

/// <summary>Shows a folder in Explorer after saving.</summary>
public static class ShownFolder
{
    /// <summary>Replaced in tests, so that no window opens.</summary>
    public static Action<string> Open { get; set; } = folder => Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
}
