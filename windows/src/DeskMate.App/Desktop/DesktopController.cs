using System.Diagnostics;
using DeskMate.App.Services;
using DeskMate.Core;
using DeskMate.Rendering;
using Activity = DeskMate.Core.Activity;

namespace DeskMate.App.Desktop;

/// <summary>Runs the character: feeds input to the Companion once per frame and shows the result.</summary>
internal sealed class DesktopController : IDisposable
{
    private readonly AppModel model;
    private readonly CharacterWindow window = new();
    private readonly CharacterScene scene = new();
    private readonly ScreenManager screens = new();
    private readonly SoundPlayer sounds = new(AppPaths.Sounds);
    private readonly FrameClock clock;
    private Companion? companion;
    private Companion.Output last;
    private long lastTick;
    private double lastFullScreenCheck;
    private bool canBeSeen = true, covered, redraw;

    public CharacterWindow Window => window;
    public ScreenManager Screens => screens;
    public Companion? Companion => companion;
    /// <summary>Pictures handed to Windows, for the performance test.</summary>
    public long Drawn { get; private set; }
    public bool IsRunning => clock.IsRunning;

    public DesktopController(AppModel model)
    {
        this.model = model;
        clock = new(window.RequestFrame);
        window.Frame += Tick;
        window.Poked += () => companion?.Poke();
        window.Grabbed += p => companion?.Grab(screens.ToUnits(p.X, p.Y));
        window.Dragged += p => companion?.Drag(screens.ToUnits(p.X, p.Y));
        window.Released += () => companion?.Release(screens.World);
        window.MenuWanted += p => PopupMenu.Show(window.Handle, CharacterMenu.Items(model), p.X, p.Y);
        window.ScreensChanged += screens.Invalidate;
        // No drawing while nobody can see it.
        window.CanBeSeen += on => { canBeSeen = on; ApplyRunning(); };
    }

    public void Start()
    {
        screens.StartOnMainScreen();
        Load();
        ApplyRunning();
    }

    // ---- Changes in the model ----

    public void Perform(Activity a) => companion?.Perform(a, screens.World);
    public void SetFollowsCursor(bool on) => companion?.SetFollowsCursor(on);

    public void SettingsChanged(AppSettings old)
    {
        var s = model.Settings;
        if (companion is not null) companion.Settings = s;
        if (s.ActiveCharacterID != old.ActiveCharacterID) Load();
        if (s.CharacterSize != old.CharacterSize) Layout();
        if (s.CharacterOpacity != old.CharacterOpacity) window.SetOpacity(s.CharacterOpacity);
        if (s.AlwaysOnTop != old.AlwaysOnTop) window.SetAlwaysOnTop(s.AlwaysOnTop);
        if (s.HideInFullScreen != old.HideInFullScreen) { covered = false; lastFullScreenCheck = 0; }
        if (s.Hidden != old.Hidden || s.Paused != old.Paused || s.HideInFullScreen != old.HideInFullScreen) ApplyRunning();
    }

    private void Load()
    {
        if (model.Active is not { } c) return;
        scene.Sheets?.Dispose();
        scene.Sheets = new(model.FolderOf(c), c);
        var seed = (ulong)Random.Shared.NextInt64(1, long.MaxValue);
        if (companion is not null) companion.SetCharacter(c, seed);
        else
        {
            // The first time, drop in from above the middle of the main screen.
            var v = screens.MainWorkArea;
            companion = new(c, model.Settings, new(v.MidX, v.MinY + 90), seed);
        }
        Layout();
        window.SetOpacity(model.Settings.CharacterOpacity);
        window.SetAlwaysOnTop(model.Settings.AlwaysOnTop);
    }

    private void Layout()
    {
        if (model.Active is not { } c) return;
        scene.Configure(c, model.Settings.CharacterSize, screens.Scale);
        redraw = true;
        // A paused character has no frames of its own, but should still show its new size.
        if (!clock.IsRunning && lastTick != 0) Show(0);
    }

    private void ApplyRunning()
    {
        var s = model.Settings;
        window.Show(!s.Hidden && !covered);
        clock.IsRunning = !s.Hidden && !s.Paused && canBeSeen && companion is not null;
        // Without frames nobody follows the cursor. Windows itself still lets clicks through where the picture is empty.
        if (s.Paused) window.SetClickThrough(false);
        lastTick = 0;
    }

    // ---- The frame loop ----

    private void Tick()
    {
        if (companion is null || !clock.IsRunning) return;
        var time = Stopwatch.GetTimestamp();
        var dt = lastTick == 0 ? 0 : Math.Min(Stopwatch.GetElapsedTime(lastTick, time).TotalSeconds, 0.1);
        lastTick = time;
        var now = (double)time / Stopwatch.Frequency;
        var s = model.Settings;

        if (s.HideInFullScreen && now - lastFullScreenCheck > 1)
        {
            lastFullScreenCheck = now;
            var c = screens.IsCoveredByFullScreen(companion.Movement.Position);
            if (c != covered) { covered = c; window.Show(!c); }
        }
        if (covered) { clock.Rate = 2; return; }            // waits behind the film or game

        if (screens.FollowTo(companion.Movement.Position) is { } k) { companion.Rescale(k); Layout(); }
        var onWindow = companion.Movement.IsAirborne || companion.CurrentActivity == Activity.Perch || companion.Movement.Support.Kind == SupportKind.Window;
        screens.Update(now, s.SitOnWindows, onWindow);
        Native.GetCursorPos(out var cursor);
        companion.CursorMoved(screens.ToUnits(cursor.X, cursor.Y), dt);
        last = companion.Tick(dt, screens.World);
        var feet = Show(dt);

        // Clicks beside the body go to whatever is behind it.
        window.SetClickThrough(!window.IsDragging && !scene.IsBody((cursor.X - feet.X) / screens.Scale, (feet.Y - cursor.Y) / screens.Scale));

        // Sprites change 6 to 22 times a second, so only real movement needs 60.
        clock.Rate = companion.NeedsSmoothMotion ? 60 : companion.IsAsleep ? 10 : 24;
        foreach (var x in companion.TakeSounds()) if (s.SoundEnabled) sounds.Play(x);
    }

    /// <summary>Puts the window in place and draws when something changed. Returns the feet in pixels.</summary>
    private (int X, int Y) Show(double dt)
    {
        var feet = screens.ToPixels(last.Position);
        var (w, h) = scene.PixelSize;
        var screen = screens.World.ScreenAt(last.Position.X, last.Position.Y)?.Visible;
        var changed = scene.Update(last, dt, screen is { } v ? (v.MinX, v.MaxX) : null, companion!.IsAsleep);
        window.Resize(w, h);
        window.MoveTo(feet.X - w / 2, feet.Y - (h - (int)Math.Round(scene.Feet.Y * screens.Scale)));
        if (changed || redraw) { redraw = false; window.Draw(scene.Draw); Drawn++; }
        return feet;
    }

    public void Dispose() { clock.Dispose(); window.Dispose(); scene.Dispose(); }
}
