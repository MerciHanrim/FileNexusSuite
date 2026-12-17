using System.ComponentModel;
using System.Runtime.InteropServices;

namespace FileNexus.App;

/// <summary>
/// Puts text on the clipboard at once. WPF only announces it and then waits without answering, so a program that
/// watches the clipboard (such as its history) and asks for the text right away makes both fail.
/// </summary>
public static partial class ClipboardText
{
    private const uint UnicodeText = 13, Movable = 2;

    /// <exception cref="Win32Exception">Another program keeps the clipboard open.</exception>
    public static void Set(string text)
    {
        text = text.ReplaceLineEndings("\r\n");
        for (int tries = 1; !OpenClipboard(0); tries++)
        {
            if (tries == 20) throw new Win32Exception();
            Thread.Sleep(25);
        }
        nint memory = 0;
        try
        {
            memory = GlobalAlloc(Movable, (nuint)(text.Length + 1) * 2);
            nint target = memory == 0 ? 0 : GlobalLock(memory);
            if (target == 0) throw new Win32Exception();
            Marshal.Copy(text.ToCharArray(), 0, target, text.Length);
            Marshal.WriteInt16(target, text.Length * 2, 0);
            GlobalUnlock(memory);
            if (!EmptyClipboard() || SetClipboardData(UnicodeText, memory) == 0) throw new Win32Exception();
            memory = 0;   // now belongs to Windows
        }
        finally
        {
            CloseClipboard();
            if (memory != 0) GlobalFree(memory);
        }
    }

    [LibraryImport("user32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool OpenClipboard(nint window);
    [LibraryImport("user32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool EmptyClipboard();
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool CloseClipboard();
    [LibraryImport("user32.dll", SetLastError = true)] private static partial nint SetClipboardData(uint format, nint memory);
    [LibraryImport("kernel32.dll", SetLastError = true)] private static partial nint GlobalAlloc(uint flags, nuint bytes);
    [LibraryImport("kernel32.dll", SetLastError = true)] private static partial nint GlobalLock(nint memory);
    [LibraryImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool GlobalUnlock(nint memory);
    [LibraryImport("kernel32.dll")] private static partial nint GlobalFree(nint memory);
}
