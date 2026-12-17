using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace FileNexus.App;

/// <summary>The frame of the window: the menu at the left and the title bar, which is part of the window itself.</summary>
public partial class MainWindow
{
    private const double MenuWidth = 212, NarrowWidth = 63;
    private static readonly Geometry Restore = Geometry.Parse("M2.5,2.5 V0.5 H9.5 V7.5 H7.5 M0.5,2.5 H7.5 V9.5 H0.5 Z"), Maximize = Geometry.Parse("M0.5,0.5 H9.5 V9.5 H0.5 Z");

    private void StartFrame()
    {
        MinButton.Tag = Geometry.Parse("M0,5.5 H10");
        CloseButton.Tag = Geometry.Parse("M0.5,0.5 L9.5,9.5 M9.5,0.5 L0.5,9.5");
        SourceInitialized += (_, _) =>
        {
            Themes.PaintTitleBar(this);
            HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)!.AddHook(MaximizeArea);
        };
        StateChanged += (_, _) => FitState();
    }

    private void FitState()
    {
        bool max = WindowState == WindowState.Maximized;
        Root.Margin = new Thickness(max ? 8 : 0);   // a maximized window reaches beyond the screen by its resize border
        MaxButton.Tag = max ? Restore : Maximize;
        AutomationProperties.SetName(MaxButton, Loc.Tr("Window", max ? Loc.RestoreWindow : Loc.MaximizeWindow));
    }

    private void MinClick(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void MaxClick(object sender, RoutedEventArgs e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void CloseClick(object sender, RoutedEventArgs e) => Close();

    // ── Menu ─────────────────────────────────────────────────────

    private void ToggleMenu(object sender, RoutedEventArgs e)
    {
        double from = Side.ActualWidth;
        SetNarrow(!Nav.GetNarrow(this));
        Side.BeginAnimation(WidthProperty, new DoubleAnimation(from, Side.Width, TimeSpan.FromMilliseconds(160))
            { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }, FillBehavior = FillBehavior.Stop });
    }

    private void SetNarrow(bool narrow)
    {
        Nav.SetNarrow(this, narrow);
        Side.Width = narrow ? NarrowWidth : MenuWidth;
        Brand.Visibility = VersionText.Visibility = narrow ? Visibility.Hidden : Visibility.Visible;
        // the names are out of sight then
        foreach (var button in new[] { LogToggle, HelpButton, SettingsButton }) button.ToolTip = narrow ? button.Content : null;
        foreach (TabItem tab in Tabs.Items) tab.ToolTip = narrow ? tab.Header : null;
    }

    // ── Maximize button: Windows 11 offers its window layouts only over an area that reports itself as that button ──

    private const int HitMaximize = 9;

    private nint MaximizeArea(nint window, int message, nint w, nint l, ref bool handled)
    {
        switch (message)
        {
            case 0x84:   // WM_NCHITTEST
                var at = MaxButton.PointFromScreen(new Point((short)l, (short)(l >> 16)));
                // the upper edge stays an edge for resizing
                if (!new Rect(0, WindowState == WindowState.Maximized ? 0 : 6, MaxButton.ActualWidth, MaxButton.ActualHeight).Contains(at)) break;
                handled = true;
                return HitMaximize;
            case 0xA0:   // WM_NCMOUSEMOVE
                if (w == HitMaximize && !Nav.GetHot(MaxButton)) TrackMouseEvent(new() { Size = Marshal.SizeOf<MouseTrack>(), Flags = 0x12, Window = window });
                Nav.SetHot(MaxButton, w == HitMaximize);
                break;
            case 0x2A2 or 0x200:   // WM_NCMOUSELEAVE, WM_MOUSEMOVE
                Nav.SetHot(MaxButton, false);
                break;
            case 0xA1 when w == HitMaximize:   // WM_NCLBUTTONDOWN
                handled = true;
                break;
            case 0xA2 when w == HitMaximize:   // WM_NCLBUTTONUP
                handled = true;
                MaxClick(this, new());
                break;
        }
        return 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseTrack { public int Size, Flags; public nint Window; public int HoverTime; }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool TrackMouseEvent(in MouseTrack track);
}
