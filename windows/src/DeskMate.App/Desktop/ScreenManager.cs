using System.Runtime.InteropServices;
using DeskMate.Core;
using static DeskMate.App.Desktop.Native;

namespace DeskMate.App.Desktop;

/// <summary>
/// Describes the desktop to the character: screens, and windows it can sit on.
///
/// Windows counts pixels from the top left of the main screen, downwards. The engine counts units upwards. One unit is
/// one pixel at 100 % scaling, so the character has the same size to the eye on every screen.
/// </summary>
internal sealed unsafe class ScreenManager
{
    private readonly record struct Monitor(nint Handle, RECT Frame, RECT Work, double Scale);
    private List<Monitor> monitors = [];
    private double windowsAt = double.NegativeInfinity, screensAt = double.NegativeInfinity;

    public DesktopWorld World { get; private set; } = new([], []);
    /// <summary>Pixels per unit on the screen where the character is.</summary>
    public double Scale { get; private set; } = 1;

    public Point ToUnits(int x, int y) => new(x / Scale, -y / Scale);
    public (int X, int Y) ToPixels(Point p) => ((int)Math.Round(p.X * Scale), (int)Math.Round(-p.Y * Scale));
    private Rect ToUnits(RECT r) => new(r.Left / Scale, -r.Bottom / Scale, r.Width / Scale, r.Height / Scale);

    public void Invalidate() => windowsAt = screensAt = double.NegativeInfinity;

    /// <summary>
    /// Reading the window list costs a little, so it happens four times a second while the character uses a window and
    /// every few seconds otherwise.
    /// </summary>
    public void Update(double now, bool windowsNeeded, bool usingWindow)
    {
        if (now - screensAt > 2) { screensAt = now; ReadScreens(); }
        if (!windowsNeeded) { if (World.Ledges.Count > 0) World = World with { Ledges = [] }; return; }
        if (now - windowsAt > (usingWindow ? 0.25 : 4)) { windowsAt = now; World = World with { Ledges = DesktopWorld.FindLedges(ReadWindows(), World.Screens) }; }
    }

    /// <summary>Follows the character to a screen with another scaling. Returns the factor for its coordinates.</summary>
    public double? FollowTo(Point p)
    {
        if (World.ScreenAt(p.X, p.Y) is not { } s) return null;
        var next = monitors.Find(m => m.Handle == (nint)s.Id).Scale;
        if (next <= 0 || Math.Abs(next - Scale) < 0.001) return null;
        var factor = Scale / next;
        UseScale(next);
        return factor;
    }

    private void UseScale(double s)
    {
        Scale = s;
        World = new([.. monitors.Select(m => new Screen(m.Handle, ToUnits(m.Frame), ToUnits(m.Work)))], []);
        windowsAt = double.NegativeInfinity;
    }

    /// <summary>The scaling of the main screen, where the character starts.</summary>
    public void StartOnMainScreen() { ReadScreens(); if (monitors.Count > 0) UseScale(Main.Scale); }
    public Rect MainWorkArea => ToUnits(Main.Work);
    private Monitor Main => monitors.Find(m => m.Frame is { Left: 0, Top: 0 }) is { Scale: > 0 } m ? m : monitors[0];

    private void ReadScreens()
    {
        var found = new List<Monitor>();
        var h = GCHandle.Alloc(found);
        try { EnumDisplayMonitors(0, 0, &AddMonitor, GCHandle.ToIntPtr(h)); } finally { h.Free(); }
        // While displays change there can be none for a moment. The old ones are better than nothing.
        if (found.Count == 0 || found.SequenceEqual(monitors)) return;
        monitors = found;
        UseScale(Scale);
    }

    [UnmanagedCallersOnly]
    private static int AddMonitor(nint m, nint dc, nint clip, nint list)
    {
        var i = new MONITORINFO { Size = sizeof(MONITORINFO) };
        if (GetMonitorInfo(m, ref i) && i.Monitor.Width > 0)
            ((List<Monitor>)GCHandle.FromIntPtr(list).Target!).Add(new(m, i.Monitor, i.Work, GetDpiForMonitor(m, 0, out var dpi, out _) == 0 ? dpi / 96.0 : 1));
        return 1;
    }

    // ---- Windows. Only their position is read, never a title or content. ----

    private List<WindowInfo> ReadWindows()
    {
        var handles = AllWindows();
        var windows = new List<WindowInfo>();
        foreach (var w in handles) if (Bounds(w) is { } r) windows.Add(new(w, ToUnits(r)));
        return windows;
    }

    private static List<nint> AllWindows()
    {
        var found = new List<nint>();
        var h = GCHandle.Alloc(found);
        try { EnumWindows(&AddWindow, GCHandle.ToIntPtr(h)); } finally { h.Free(); }
        return found;
    }

    [UnmanagedCallersOnly]
    private static int AddWindow(nint w, nint list) { ((List<nint>)GCHandle.FromIntPtr(list).Target!).Add(w); return 1; }

    /// <summary>The visible bounds of an ordinary application window, or null for everything else.</summary>
    private static RECT? Bounds(nint w)
    {
        if (!IsWindowVisible(w) || IsIconic(w) || IsShell(w)) return null;
        var style = GetWindowLongPtr(w, GWL_EXSTYLE);
        if ((style & (nint)(WS_EX_TOOLWINDOW | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE)) != 0) return null;
        // Store apps in the background and windows on other desktops are "cloaked": they exist but cannot be seen.
        int cloaked = 0;
        if (DwmGetWindowAttribute(w, 14, &cloaked, 4) == 0 && cloaked != 0) return null;
        // The plain window rectangle includes an invisible border on Windows 10 and 11.
        RECT r;
        if (DwmGetWindowAttribute(w, 9, &r, sizeof(RECT)) != 0 && !GetWindowRect(w, out r)) return null;
        return r.Width > 0 && r.Height > 0 ? r : null;
    }

    private static bool IsShell(nint w)
    {
        if (w == GetShellWindow()) return true;
        var name = stackalloc char[64];
        return new string(name, 0, GetClassName(w, name, 64)) is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd";
    }

    /// <summary>Whether a window fills the screen the character is on, taskbar included: a film, a game, a presentation.</summary>
    public bool IsCoveredByFullScreen(Point p)
    {
        var w = GetForegroundWindow();
        if (w == 0 || World.ScreenAt(p.X, p.Y) is not { } s || MonitorFromWindow(w, 0) != (nint)s.Id || Bounds(w) is not { } r) return false;
        GetWindowThreadProcessId(w, out var pid);
        if (pid == Environment.ProcessId) return false;
        var m = monitors.Find(m => m.Handle == (nint)s.Id);
        if (m.Scale <= 0 || r.Left > m.Frame.Left || r.Top > m.Frame.Top || r.Right < m.Frame.Right || r.Bottom < m.Frame.Bottom) return false;
        // A maximised window also covers everything when the taskbar hides itself, but it still has a title bar.
        const int GWL_STYLE = -16; const nint WS_CAPTION = 0xC00000;
        return (GetWindowLongPtr(w, GWL_STYLE) & WS_CAPTION) != WS_CAPTION;
    }
}
