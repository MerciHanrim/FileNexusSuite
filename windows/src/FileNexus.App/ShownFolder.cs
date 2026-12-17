using System.Diagnostics;
using System.IO;

namespace FileNexus.App;

/// <summary>Shows a folder in Explorer, or a file in its folder.</summary>
public static class ShownFolder
{
    /// <summary>Replaced in tests, so that no window opens.</summary>
    public static Action<string> Open { get; set; } = path =>
    {
        if (Directory.Exists(path)) Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        else Process.Start("explorer.exe", $"/select,\"{path}\"");
    };
}
