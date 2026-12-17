using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;

namespace FileNexus.App;

/// <summary>The icon in the notification area of the taskbar. Works through the window that owns it, also while that one is hidden.</summary>
public sealed partial class Tray : IDisposable
{
    private const int Message = 0x8000 + 1;   // WM_APP + 1
    private const uint Add = 0, Modify = 1, Delete = 2;
    /// <summary>Explorer sends this after a restart, when all icons are gone.</summary>
    private static readonly int TaskbarCreated = RegisterWindowMessage("TaskbarCreated");

    private readonly HwndSource _source;
    private readonly nint _icon;
    private bool _visible;

    public event Action? Opened;
    public ContextMenu Menu { get; } = new() { Placement = PlacementMode.MousePoint };

    public Tray(Window window)
    {
        _source = HwndSource.FromHwnd(new WindowInteropHelper(window).EnsureHandle())!;
        _source.AddHook(Receive);
        // the icon of the program itself, in the size for the notification area
        _icon = LoadImage(GetModuleHandle(null), 32512, 1, GetSystemMetrics(49), GetSystemMetrics(50), 0);
        if (_icon == 0) _icon = LoadImage(0, 32512, 1, 0, 0, 0x8040);   // the standard icon of Windows
    }

    public bool Visible
    {
        get => _visible;
        set { if (value != _visible) _visible = Send(value ? Add : Delete) && value; }
    }

    /// <summary>A short notice from Windows. A click on it opens the window.</summary>
    public void Tell(string title, string text) => Send(Modify, title, text);

    private unsafe bool Send(uint action, string? title = null, string? text = null)
    {
        var data = new Data { Size = sizeof(Data), Window = _source.Handle, Id = 1, Flags = 1 | 2 | 4, Callback = Message, Icon = _icon };
        Put("File Nexus Suite", data.Tip, 128);
        if (title != null)
        {
            data.Flags |= 0x10;
            data.InfoFlags = 0x10;   // no sound. Windows refuses the notice if it is given an icon of another size than it expects
            Put(title, data.InfoTitle, 64);
            Put(text!, data.Info, 256);
        }
        return ShellNotifyIcon(action, data);
    }

    private static unsafe void Put(string text, char* to, int size) => text.AsSpan(0, Math.Min(text.Length, size - 1)).CopyTo(new Span<char>(to, size));

    private nint Receive(nint window, int message, nint w, nint l, ref bool handled)
    {
        if (message == TaskbarCreated && _visible) _visible = Send(Add);
        if (message != Message) return 0;
        handled = true;
        switch ((int)l & 0xFFFF)
        {
            case 0x202 or 0x405: Opened?.Invoke(); break;   // left button, or a click on the notice
            case 0x205: ShowMenu(); break;                  // right button
        }
        return 0;
    }

    private void ShowMenu()
    {
        Menu.IsOpen = true;
        // without the focus, the menu would stay open after a click somewhere else
        if (PresentationSource.FromVisual(Menu) is HwndSource menu) SetForegroundWindow(menu.Handle);
    }

    public void Dispose()
    {
        Visible = false;
        _source.RemoveHook(Receive);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private unsafe struct Data   // NOTIFYICONDATAW
    {
        public int Size; public nint Window; public uint Id, Flags; public int Callback; public nint Icon;
        public fixed char Tip[128];
        public uint State, StateMask;
        public fixed char Info[256];
        public uint Version;
        public fixed char InfoTitle[64];
        public uint InfoFlags; public Guid Guid; public nint BalloonIcon;
    }

    [LibraryImport("shell32.dll", EntryPoint = "Shell_NotifyIconW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShellNotifyIcon(uint action, in Data data);
    [LibraryImport("user32.dll", EntryPoint = "RegisterWindowMessageW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int RegisterWindowMessage(string name);
    [LibraryImport("user32.dll", EntryPoint = "LoadImageW")]
    private static partial nint LoadImage(nint module, nint name, uint type, int width, int height, uint flags);
    [LibraryImport("kernel32.dll", EntryPoint = "GetModuleHandleW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint GetModuleHandle(string? name);
    [LibraryImport("user32.dll")]
    private static partial int GetSystemMetrics(int index);
    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetForegroundWindow(nint window);
}
