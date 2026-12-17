using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace FileNexus.App;

/// <summary>The window opens where it was last, in the same size, and maximized if it was.</summary>
public partial class MainWindow
{
    private void RestorePlace()
    {
        var s = AppConfig.Section("window");
        int left = AppConfig.Get(s, "left", 0), top = AppConfig.Get(s, "top", 0);
        double width = AppConfig.Get(s, "width", 0.0), height = AppConfig.Get(s, "height", 0.0);
        bool maximized = AppConfig.Get(s, "maximized", false);
        if (width is not (> 0 and < 100_000) || height is not (> 0 and < 100_000)) return;   // never saved, or not usable
        WindowStartupLocation = WindowStartupLocation.Manual;
        SourceInitialized += (_, _) =>
        {
            var window = new WindowInteropHelper(this).Handle;
            // the screen may be gone by now: then the nearest one
            var screen = new Screen { Size = Marshal.SizeOf<Screen>() };
            if (!GetMonitorInfo(MonitorFromRect(new Area { Left = left, Top = top, Right = left + (int)width, Bottom = top + (int)height }, 2), ref screen)) return;
            var work = screen.Work;
            // first onto that screen, because the size depends on its scaling
            SetWindowPos(window, 0, work.Left, work.Top, 0, 0, NoSize | NoZOrder | NoActivate);
            double scale = GetDpiForWindow(window) / 96.0;
            int w = Math.Min((int)Math.Round(Math.Max(width, MinWidth) * scale), work.Right - work.Left);
            int h = Math.Min((int)Math.Round(Math.Max(height, MinHeight) * scale), work.Bottom - work.Top);
            SetWindowPos(window, 0, Math.Clamp(left, work.Left, work.Right - w), Math.Clamp(top, work.Top, work.Bottom - h), w, h, NoZOrder | NoActivate);
            if (maximized) WindowState = WindowState.Maximized;
        };
    }

    private void SavePlace()
    {
        var window = new WindowInteropHelper(this).Handle;
        var place = new Placement { Size = Marshal.SizeOf<Placement>() };
        if (window == 0 || !GetWindowPlacement(window, ref place)) return;
        var area = place.Normal;
        if (WindowState == WindowState.Normal) GetWindowRect(window, out area);
        else
        {
            // that position does not count a taskbar at the left or at the top
            var screen = new Screen { Size = Marshal.SizeOf<Screen>() };
            if (GetMonitorInfo(MonitorFromRect(area, 2), ref screen))
            {
                int x = screen.Work.Left - screen.Whole.Left, y = screen.Work.Top - screen.Whole.Top;
                area = new() { Left = area.Left + x, Right = area.Right + x, Top = area.Top + y, Bottom = area.Bottom + y };
            }
        }
        double scale = GetDpiForWindow(window) / 96.0;
        var s = AppConfig.Section("window");
        (s["left"], s["top"]) = (area.Left, area.Top);
        (s["width"], s["height"]) = (Math.Round((area.Right - area.Left) / scale, 1), Math.Round((area.Bottom - area.Top) / scale, 1));
        s["maximized"] = WindowState == WindowState.Maximized || WindowState == WindowState.Minimized && (place.Flags & 2) != 0;   // 2: goes back to maximized
    }

    private const uint NoSize = 1, NoZOrder = 4, NoActivate = 0x10;

    [StructLayout(LayoutKind.Sequential)]
    private struct Area { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    private struct Screen { public int Size; public Area Whole, Work; public int Flags; }   // MONITORINFO
    [StructLayout(LayoutKind.Sequential)]
    private struct Placement { public int Size, Flags, Show, MinX, MinY, MaxX, MaxY; public Area Normal; }   // WINDOWPLACEMENT

    [LibraryImport("user32.dll")]
    private static partial nint MonitorFromRect(in Area area, uint otherwise);
    [LibraryImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetMonitorInfo(nint monitor, ref Screen info);
    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowPlacement(nint window, ref Placement place);
    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowRect(nint window, out Area area);
    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
    [LibraryImport("user32.dll")]
    private static partial uint GetDpiForWindow(nint window);
}
