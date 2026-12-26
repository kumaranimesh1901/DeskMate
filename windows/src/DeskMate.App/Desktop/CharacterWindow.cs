using System.ComponentModel;
using System.Runtime.InteropServices;
using SkiaSharp;
using static DeskMate.App.Desktop.Native;

namespace DeskMate.App.Desktop;

/// <summary>
/// The borderless, transparent window the character lives in. It is only as large as the character and its speech
/// bubble, never takes the keyboard focus, and lets every click beside the body through to what is behind it.
/// </summary>
internal sealed unsafe class CharacterWindow : IDisposable
{
    private const string ClassName = "DeskMateCharacter";
    private const uint FrameMessage = WM_APP + 1;
    public const uint TrayMessage = WM_APP + 2;
    private static readonly uint TaskbarCreated = RegisterWindowMessage("TaskbarCreated");
    private static readonly Guid DisplayState = new("6fe69556-704a-47a0-8f24-c28d936fda47");

    // Windows calls a static function. DeskMate has exactly one character window per thread.
    [ThreadStatic] private static CharacterWindow? current;
    private static bool registered;

    private readonly nint memory, screenDc, powerNotification;
    private nint bitmap, oldBitmap;
    private SKSurface? surface;
    private SIZE size;
    private int x, y, framePending;
    private byte opacity = 255;
    private bool clickThrough = true, pressed;
    private POINT pressedAt;

    public nint Handle { get; }
    public bool IsDragging { get; private set; }
    public bool IsVisible { get; private set; }

    public event Action Frame = () => { };
    public event Action Poked = () => { };
    public event Action<POINT> Grabbed = _ => { }, Dragged = _ => { }, MenuWanted = _ => { };
    public event Action Released = () => { }, ScreensChanged = () => { }, Closing = () => { }, TaskbarRestarted = () => { };
    /// <summary>False while the display is off or the session is locked.</summary>
    public event Action<bool> CanBeSeen = _ => { };
    public event Action<uint> TrayEvent = _ => { };

    public CharacterWindow()
    {
        var instance = GetModuleHandle(0);
        if (!registered)
        {
            fixed (char* name = ClassName)
            {
                var c = new WNDCLASSEX { Size = sizeof(WNDCLASSEX), WndProc = &WndProc, Instance = instance, ClassName = name };
                if (RegisterClassEx(c) == 0) throw new Win32Exception();
            }
            registered = true;
        }
        current = this;
        // A tool window has no taskbar button and is left out of Alt+Tab.
        Handle = CreateWindowEx(WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TOPMOST | WS_EX_TRANSPARENT, ClassName, "DeskMate character", WS_POPUP, 0, 0, 1, 1, 0, 0, instance, 0);
        if (Handle == 0) throw new Win32Exception();
        screenDc = GetDC(0); memory = CreateCompatibleDC(screenDc);
        WTSRegisterSessionNotification(Handle, 0);
        powerNotification = RegisterPowerSettingNotification(Handle, DisplayState, 0);
    }

    /// <summary>Asks a running DeskMate of this user to close, and waits for it.</summary>
    public static void CloseRunning()
    {
        if (FindWindow(ClassName, 0) is not (not 0 and var h)) return;
        GetWindowThreadProcessId(h, out var pid);
        try { using var p = System.Diagnostics.Process.GetProcessById((int)pid); PostMessage(h, WM_CLOSE, 0, 0); p.WaitForExit(8000); }
        catch (ArgumentException) { }                       // it has just closed by itself
    }

    // ---- Appearance ----

    public void Show(bool on)
    {
        if (on == IsVisible) return;
        IsVisible = on;
        ShowWindow(Handle, on ? SW_SHOWNOACTIVATE : SW_HIDE);
    }

    public void SetAlwaysOnTop(bool on) => SetWindowPos(Handle, on ? HWND_TOPMOST : HWND_NOTOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER);

    public void SetOpacity(double o) { opacity = (byte)Math.Round(Math.Clamp(o, 0, 1) * 255); if (surface is not null) Present(); }

    /// <summary>Clicks go to whatever is behind the window.</summary>
    public void SetClickThrough(bool on)
    {
        if (on == clickThrough) return;
        clickThrough = on;
        var style = GetWindowLongPtr(Handle, GWL_EXSTYLE);
        SetWindowLongPtr(Handle, GWL_EXSTYLE, on ? style | (nint)WS_EX_TRANSPARENT : style & ~(nint)WS_EX_TRANSPARENT);
    }

    public void Resize(int width, int height)
    {
        if (size.Cx == width && size.Cy == height) return;
        var header = new BITMAPINFOHEADER { Size = (uint)sizeof(BITMAPINFOHEADER), Width = width, Height = -height, Planes = 1, BitCount = 32 };
        var next = CreateDIBSection(memory, header, 0, out var bits, 0, 0);
        if (next == 0) throw new Win32Exception("The character's picture could not be created.");
        FreeBitmap();
        size = new() { Cx = width, Cy = height };
        bitmap = next; oldBitmap = SelectObject(memory, next);
        surface = SKSurface.Create(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul), bits, width * 4);
    }

    public void Draw(Action<SKCanvas> draw)
    {
        if (surface is null) return;
        draw(surface.Canvas); surface.Flush();
        Present();
    }

    public void MoveTo(int newX, int newY)
    {
        if (newX == x && newY == y) return;
        (x, y) = (newX, newY);
        SetWindowPos(Handle, 0, x, y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
    }

    private void Present()
    {
        var blend = new BLENDFUNCTION { SourceConstantAlpha = opacity, AlphaFormat = 1 };
        UpdateLayeredWindow(Handle, screenDc, new() { X = x, Y = y }, size, memory, default, 0, blend, ULW_ALPHA);
    }

    /// <summary>Asks for the next frame from another thread. Requests never pile up behind a slow frame.</summary>
    public void RequestFrame() { if (Interlocked.Exchange(ref framePending, 1) == 0 && !PostMessage(Handle, FrameMessage, 0, 0)) framePending = 0; }

    // ---- Messages ----

    [UnmanagedCallersOnly]
    private static nint WndProc(nint h, uint m, nint w, nint l)
    {
        // An exception must not travel through Windows' own code.
        try { if (current is { } c && (c.Handle == h || c.Handle == 0) && c.Handle != 0 && c.OnMessage(m, w, l) is { } answer) return answer; }
        catch (Exception e) { Program.Crash(e); }
        return DefWindowProc(h, m, w, l);
    }

    private nint? OnMessage(uint m, nint w, nint l)
    {
        switch (m)
        {
            case FrameMessage: Volatile.Write(ref framePending, 0); Frame(); return 0;
            case WM_MOUSEACTIVATE: return MA_NOACTIVATE;
            case WM_SETCURSOR: SetCursor(LoadCursor(0, IsDragging ? 32646 : 32649)); return 1;      // move, hand
            case WM_LBUTTONDOWN: GetCursorPos(out pressedAt); pressed = true; SetCapture(Handle); return 0;
            case WM_MOUSEMOVE:
                if (!pressed) return 0;
                // The window moves with the drag, so positions come from the screen, not from the window.
                GetCursorPos(out var p);
                if (!IsDragging && Math.Abs(p.X - pressedAt.X) + Math.Abs(p.Y - pressedAt.Y) > 5) { IsDragging = true; Grabbed(pressedAt); }
                if (IsDragging) Dragged(p);
                return 0;
            case WM_LBUTTONUP:
                if (!pressed) return 0;
                var wasClick = !IsDragging;
                EndPress(); ReleaseCapture();
                if (wasClick) Poked();
                return 0;
            case WM_CAPTURECHANGED: EndPress(); return 0;       // another program took the mouse
            case WM_RBUTTONUP: GetCursorPos(out var q); MenuWanted(q); return 0;
            case TrayMessage: TrayEvent((uint)l & 0xFFFF); return 0;
            case WM_DISPLAYCHANGE or WM_SETTINGCHANGE or WM_DPICHANGED: ScreensChanged(); return 0;
            case WM_WTSSESSION_CHANGE: if (w is 7 or 8) CanBeSeen(w == 8); return 0;                 // locked, unlocked
            case WM_POWERBROADCAST:
                if (w == 0x8013 && l != 0 && Marshal.PtrToStructure<Guid>(l) == DisplayState) CanBeSeen(Marshal.ReadInt32(l, 20) != 0);
                return 1;
            case WM_ENDSESSION: if (w != 0) Closing(); return 0;
            case WM_CLOSE: Closing(); return 0;                  // the installer asks this way before an update
        }
        if (m == TaskbarCreated && m != 0) TaskbarRestarted();
        return null;
    }

    private void EndPress()
    {
        pressed = false;
        if (IsDragging) { IsDragging = false; Released(); }
    }

    private void FreeBitmap()
    {
        surface?.Dispose(); surface = null;
        if (bitmap != 0) { SelectObject(memory, oldBitmap); DeleteObject(bitmap); bitmap = 0; }
    }

    public void Dispose()
    {
        if (current != this) return;
        if (powerNotification != 0) UnregisterPowerSettingNotification(powerNotification);
        WTSUnRegisterSessionNotification(Handle);
        DestroyWindow(Handle);
        current = null;
        FreeBitmap(); DeleteDC(memory); ReleaseDC(0, screenDc);
    }
}
