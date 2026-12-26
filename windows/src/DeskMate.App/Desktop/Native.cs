using System.Runtime.InteropServices;

namespace DeskMate.App.Desktop;

/// <summary>The parts of the Windows API that DeskMate uses. No keyboard or mouse hooks, no input injection.</summary>
internal static unsafe partial class Native
{
    // ---- Types ----

    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int Cx, Cy; }
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; public readonly int Width => Right - Left; public readonly int Height => Bottom - Top; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }
    [StructLayout(LayoutKind.Sequential)] public struct MONITORINFO { public int Size; public RECT Monitor, Work; public uint Flags; }

    [StructLayout(LayoutKind.Sequential)]
    public struct BITMAPINFOHEADER
    {
        public uint Size; public int Width, Height; public ushort Planes, BitCount; public uint Compression, SizeImage; public int XPelsPerMeter, YPelsPerMeter; public uint ClrUsed, ClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct WNDCLASSEX
    {
        public int Size; public uint Style; public delegate* unmanaged<nint, uint, nint, nint, nint> WndProc; public int ClsExtra, WndExtra;
        public nint Instance, Icon, Cursor, Background; public char* MenuName, ClassName; public nint IconSm;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct NOTIFYICONDATA
    {
        public int Size; public nint Hwnd; public uint Id, Flags, CallbackMessage; public nint Icon;
        public fixed char Tip[128]; public uint State, StateMask; public fixed char Info[256]; public uint Version; public fixed char InfoTitle[64]; public uint InfoFlags;
        public Guid GuidItem; public nint BalloonIcon;
    }

    // ---- Constants ----

    public const uint WS_POPUP = 0x80000000, WS_EX_TOPMOST = 0x8, WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_LAYERED = 0x80000, WS_EX_NOACTIVATE = 0x08000000;
    public const int GWL_EXSTYLE = -20;
    public const uint SWP_NOSIZE = 1, SWP_NOMOVE = 2, SWP_NOZORDER = 4, SWP_NOACTIVATE = 0x10, SWP_NOOWNERZORDER = 0x200;
    public const nint HWND_TOPMOST = -1, HWND_NOTOPMOST = -2;
    public const int SW_HIDE = 0, SW_SHOWNOACTIVATE = 4;
    public const uint ULW_ALPHA = 2;

    public const uint WM_NULL = 0, WM_DESTROY = 0x2, WM_CLOSE = 0x10, WM_ENDSESSION = 0x16, WM_SETTINGCHANGE = 0x1A, WM_SETCURSOR = 0x20, WM_MOUSEACTIVATE = 0x21, WM_DISPLAYCHANGE = 0x7E,
        WM_CONTEXTMENU = 0x7B, WM_MOUSEMOVE = 0x200, WM_LBUTTONDOWN = 0x201, WM_LBUTTONUP = 0x202, WM_RBUTTONUP = 0x205, WM_CAPTURECHANGED = 0x215, WM_POWERBROADCAST = 0x218,
        WM_WTSSESSION_CHANGE = 0x2B1, WM_DPICHANGED = 0x2E0, WM_USER = 0x400, WM_APP = 0x8000;
    public const int MA_NOACTIVATE = 3;

    // ---- user32 ----

    [LibraryImport("user32", EntryPoint = "RegisterClassExW", SetLastError = true)] public static partial ushort RegisterClassEx(in WNDCLASSEX c);
    [LibraryImport("user32", EntryPoint = "CreateWindowExW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    public static partial nint CreateWindowEx(uint exStyle, string cls, string title, uint style, int x, int y, int w, int h, nint parent, nint menu, nint instance, nint param);
    [LibraryImport("user32")] [return: MarshalAs(UnmanagedType.Bool)] public static partial bool DestroyWindow(nint h);
    [LibraryImport("user32", EntryPoint = "DefWindowProcW")] public static partial nint DefWindowProc(nint h, uint m, nint w, nint l);
    [LibraryImport("user32", EntryPoint = "PostMessageW")] [return: MarshalAs(UnmanagedType.Bool)] public static partial bool PostMessage(nint h, uint m, nint w, nint l);
    [LibraryImport("user32", EntryPoint = "RegisterWindowMessageW", StringMarshalling = StringMarshalling.Utf16)] public static partial uint RegisterWindowMessage(string s);
    [LibraryImport("user32")] [return: MarshalAs(UnmanagedType.Bool)] public static partial bool ShowWindow(nint h, int cmd);
    [LibraryImport("user32")] [return: MarshalAs(UnmanagedType.Bool)] public static partial bool SetWindowPos(nint h, nint after, int x, int y, int w, int hh, uint flags);
    [LibraryImport("user32", EntryPoint = "GetWindowLongPtrW")] public static partial nint GetWindowLongPtr(nint h, int i);
    [LibraryImport("user32", EntryPoint = "SetWindowLongPtrW")] public static partial nint SetWindowLongPtr(nint h, int i, nint v);
    [LibraryImport("user32", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool UpdateLayeredWindow(nint h, nint screen, in POINT at, in SIZE size, nint source, in POINT from, uint key, in BLENDFUNCTION blend, uint flags);
    [LibraryImport("user32")] [return: MarshalAs(UnmanagedType.Bool)] public static partial bool GetCursorPos(out POINT p);
    [LibraryImport("user32", EntryPoint = "LoadCursorW")] public static partial nint LoadCursor(nint instance, nint name);
    [LibraryImport("user32")] public static partial nint SetCursor(nint c);
    [LibraryImport("user32")] public static partial nint SetCapture(nint h);
    [LibraryImport("user32")] [return: MarshalAs(UnmanagedType.Bool)] public static partial bool ReleaseCapture();
    [LibraryImport("user32")] public static partial nint GetForegroundWindow();
    [LibraryImport("user32")] [return: MarshalAs(UnmanagedType.Bool)] public static partial bool SetForegroundWindow(nint h);
    [LibraryImport("user32")] public static partial nint GetDC(nint h);
    [LibraryImport("user32")] public static partial int ReleaseDC(nint h, nint dc);
    [LibraryImport("user32")] [return: MarshalAs(UnmanagedType.Bool)] public static partial bool EnumWindows(delegate* unmanaged<nint, nint, int> f, nint p);
    [LibraryImport("user32")] [return: MarshalAs(UnmanagedType.Bool)] public static partial bool EnumDisplayMonitors(nint dc, nint clip, delegate* unmanaged<nint, nint, nint, nint, int> f, nint p);
    [LibraryImport("user32", EntryPoint = "GetMonitorInfoW")] [return: MarshalAs(UnmanagedType.Bool)] public static partial bool GetMonitorInfo(nint m, ref MONITORINFO i);
    [LibraryImport("user32")] public static partial nint MonitorFromWindow(nint h, uint flags);
    [LibraryImport("user32")] [return: MarshalAs(UnmanagedType.Bool)] public static partial bool IsWindowVisible(nint h);
    [LibraryImport("user32")] [return: MarshalAs(UnmanagedType.Bool)] public static partial bool IsIconic(nint h);
    [LibraryImport("user32")] [return: MarshalAs(UnmanagedType.Bool)] public static partial bool GetWindowRect(nint h, out RECT r);
    [LibraryImport("user32")] public static partial uint GetWindowThreadProcessId(nint h, out uint pid);
    [LibraryImport("user32", EntryPoint = "GetClassNameW")] public static partial int GetClassName(nint h, char* s, int n);
    [LibraryImport("user32")] public static partial nint GetShellWindow();
    [LibraryImport("user32", EntryPoint = "LoadImageW")] public static partial nint LoadImage(nint instance, nint name, uint type, int cx, int cy, uint flags);
    [LibraryImport("user32")] public static partial int GetSystemMetricsForDpi(int i, uint dpi);
    [LibraryImport("user32")] public static partial uint GetDpiForWindow(nint h);
    [LibraryImport("user32")] public static partial nint RegisterPowerSettingNotification(nint h, in Guid setting, uint flags);
    [LibraryImport("user32")] [return: MarshalAs(UnmanagedType.Bool)] public static partial bool UnregisterPowerSettingNotification(nint h);

    [LibraryImport("user32", EntryPoint = "FindWindowW", StringMarshalling = StringMarshalling.Utf16)] public static partial nint FindWindow(string cls, nint title);
    [LibraryImport("user32", EntryPoint = "MessageBoxW", StringMarshalling = StringMarshalling.Utf16)] public static partial int MessageBox(nint h, string text, string title, uint type);

    [LibraryImport("user32")] public static partial nint CreatePopupMenu();
    [LibraryImport("user32")] [return: MarshalAs(UnmanagedType.Bool)] public static partial bool DestroyMenu(nint m);
    [LibraryImport("user32", EntryPoint = "AppendMenuW", StringMarshalling = StringMarshalling.Utf16)] [return: MarshalAs(UnmanagedType.Bool)] public static partial bool AppendMenu(nint m, uint flags, nint id, string? text);
    [LibraryImport("user32")] public static partial int TrackPopupMenuEx(nint m, uint flags, int x, int y, nint h, nint p);

    // ---- Others ----

    [LibraryImport("gdi32")] public static partial nint CreateCompatibleDC(nint dc);
    [LibraryImport("gdi32")] [return: MarshalAs(UnmanagedType.Bool)] public static partial bool DeleteDC(nint dc);
    [LibraryImport("gdi32")] public static partial nint CreateDIBSection(nint dc, in BITMAPINFOHEADER info, uint usage, out nint bits, nint section, uint offset);
    [LibraryImport("gdi32")] public static partial nint SelectObject(nint dc, nint o);
    [LibraryImport("gdi32")] [return: MarshalAs(UnmanagedType.Bool)] public static partial bool DeleteObject(nint o);

    [LibraryImport("kernel32", EntryPoint = "GetModuleHandleW")] public static partial nint GetModuleHandle(nint name);
    [LibraryImport("kernel32", EntryPoint = "CreateWaitableTimerExW")] public static partial nint CreateWaitableTimerEx(nint security, nint name, uint flags, uint access);
    [LibraryImport("kernel32")] [return: MarshalAs(UnmanagedType.Bool)] public static partial bool SetWaitableTimer(nint t, in long due, int period, nint f, nint arg, [MarshalAs(UnmanagedType.Bool)] bool resume);
    [LibraryImport("kernel32")] public static partial uint WaitForSingleObject(nint h, uint ms);
    [LibraryImport("kernel32")] [return: MarshalAs(UnmanagedType.Bool)] public static partial bool CloseHandle(nint h);
    [LibraryImport("kernel32")] [return: MarshalAs(UnmanagedType.Bool)] public static partial bool SetDefaultDllDirectories(uint flags);

    [LibraryImport("dwmapi")] public static partial int DwmGetWindowAttribute(nint h, int a, void* v, int size);
    [LibraryImport("shcore")] public static partial int GetDpiForMonitor(nint m, int type, out uint x, out uint y);
    [LibraryImport("shell32", EntryPoint = "Shell_NotifyIconW")] [return: MarshalAs(UnmanagedType.Bool)] public static partial bool Shell_NotifyIcon(uint message, in NOTIFYICONDATA d);
    [LibraryImport("wtsapi32")] [return: MarshalAs(UnmanagedType.Bool)] public static partial bool WTSRegisterSessionNotification(nint h, uint flags);
    [LibraryImport("wtsapi32")] [return: MarshalAs(UnmanagedType.Bool)] public static partial bool WTSUnRegisterSessionNotification(nint h);
}
