using System.Runtime.InteropServices;

namespace FileNexus.Core;

internal static class SafeFile
{
    /// <summary>Lets <paramref name="write"/> fill a temporary file. The target is replaced only after that succeeded.</summary>
    public static void Write(string path, Action<string> write)
    {
        var temp = path + "." + Guid.NewGuid().ToString("N")[..8] + ".tmp";
        try
        {
            write(temp);
            if (File.Exists(path)) File.Replace(temp, path, null, ignoreMetadataErrors: true);
            else File.Move(temp, path);
        }
        finally { File.Delete(temp); }
    }
}

/// <summary>Stops the PC from going to sleep while the current thread works.</summary>
internal sealed partial class KeepAwake : IDisposable
{
    private const uint Continuous = 0x80000000, SystemRequired = 1;
    [LibraryImport("kernel32.dll")] private static partial uint SetThreadExecutionState(uint flags);
    public KeepAwake() { if (OperatingSystem.IsWindows()) _ = SetThreadExecutionState(Continuous | SystemRequired); }
    public void Dispose() { if (OperatingSystem.IsWindows()) _ = SetThreadExecutionState(Continuous); }
}
