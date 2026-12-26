namespace DeskMate.Core;

/// <summary>Units per second.</summary>
public readonly record struct Velocity(double Dx, double Dy);

public enum SupportKind { Floor, Window, Air, Held }

public readonly record struct Support(SupportKind Kind, long WindowId = 0);

public abstract record MovementEvent
{
    public sealed record Arrived : MovementEvent;
    public sealed record LostSupport : MovementEvent;
    public sealed record Landed(bool Hard) : MovementEvent;
}

/// <summary>Moves the character's feet around the desktop. Knows nothing about sprites.</summary>
public sealed class MovementEngine(Point position)
{
    private const double Gravity = -2400, Terminal = -1900;

    private double x = position.X, y = position.Y, dx, dy;
    private double? target;
    private double topSpeed, fallStart = position.Y;
    private bool leaping;
    private Ledge? ledge;

    public Point Position => new(x, y);
    public Velocity Velocity => new(dx, dy);
    public Support Support { get; private set; } = new(SupportKind.Air);
    /// <summary>Half the body width, kept inside the screen.</summary>
    public double Margin { get; set; } = 34;

    public bool IsMoving => target is not null;
    public bool IsAirborne => Support.Kind == SupportKind.Air;
    public bool IsHeld => Support.Kind == SupportKind.Held;
    public bool IsOnWindow => Support.Kind == SupportKind.Window;
    public double Speed => Math.Abs(dx);

    // ---- Commands ----

    public void Walk(double to, double speed)
    {
        if (IsAirborne || IsHeld) return;
        target = to; topSpeed = Math.Max(speed, 1);
    }

    public void Stop() { target = null; dx = 0; }

    /// <summary>Jumps along an arc that ends exactly at p.</summary>
    public void Leap(Point p, double clearance = 46)
    {
        const double g = -Gravity;
        double apex = Math.Max(y, p.Y) + clearance, vy = Math.Sqrt(2 * g * (apex - y)), t = vy / g + Math.Sqrt(2 * (apex - p.Y) / g);
        dx = (p.X - x) / t; dy = vy;
        Support = new(SupportKind.Air); leaping = true; target = null; fallStart = apex; ledge = null;
    }

    public void Grab() { Support = new(SupportKind.Held); target = null; dx = dy = 0; ledge = null; leaping = false; }
    public void Drag(Point p) { if (IsHeld) (x, y) = (p.X, p.Y); }

    /// <summary>Lets go, with the hand's velocity.</summary>
    public void Release(Velocity v)
    {
        if (!IsHeld) return;
        dx = Math.Clamp(v.Dx, -1100, 1100); dy = Math.Clamp(v.Dy, -900, 1100);
        Support = new(SupportKind.Air); fallStart = y; leaping = false;
    }

    /// <summary>
    /// Changes the unit of all coordinates. Windows gives every screen its own scaling, so the same place has other
    /// numbers after the character has moved to a screen with a different one.
    /// </summary>
    public void Rescale(double k)
    {
        x *= k; y *= k; fallStart *= k; target *= k;
        if (ledge is { } l) ledge = l with { MinX = l.MinX * k, MaxX = l.MaxX * k, Y = l.Y * k, WindowMinX = l.WindowMinX * k };
    }

    // ---- Time ----

    public IReadOnlyList<MovementEvent> Update(double dt, DesktopWorld world) =>
        world.Screens.Count == 0 || dt <= 0 || IsHeld ? [] : IsAirborne ? Fly(dt, world) : Ground(dt, world);

    /// <summary>The range that can be walked right now.</summary>
    public (double Min, double Max) WalkRange(DesktopWorld world)
    {
        if (IsOnWindow && ledge is { } l) return Inset((l.MinX, Math.Max(l.MaxX, l.MinX)), 22);
        return world.ScreenAt(x, y) is { } s ? Inset(world.FloorRange(s), Margin) : (x, x);
    }

    private static (double, double) Inset((double Min, double Max) r, double m)
    {
        double lo = r.Min + m, hi = r.Max - m;
        return lo <= hi ? (lo, hi) : ((lo + hi) / 2, (lo + hi) / 2);
    }

    private IReadOnlyList<MovementEvent> Ground(double dt, DesktopWorld world)
    {
        // Follow whatever we stand on.
        if (IsOnWindow)
        {
            var mine = world.Ledges.Where(l => l.WindowId == Support.WindowId).ToList();
            if (ledge is not { } old || mine.Count == 0) return LoseSupport();
            double shift = mine[0].WindowMinX - old.WindowMinX, nx = x + shift;
            if (mine.Find(l => l.MinX - 4 <= nx && nx <= l.MaxX + 4) is not { } now) return LoseSupport();
            x = nx; y = now.Y; ledge = now; target += shift;
        }
        else if (world.ScreenAt(x, y) is { } s)
        {
            var floor = s.Visible.MinY;
            // The taskbar grew or the resolution changed: step up. It shrank: drop.
            if (y < floor) y = floor;
            if (y > floor + 1) { if (y - floor < 90) y = floor; else return LoseSupport(); }
        }
        var (min, max) = WalkRange(world);
        x = Math.Min(Math.Max(x, min), max);
        if (target is not { } want) return [];
        double goal = Math.Min(Math.Max(want, min), max), d = goal - x, dir = d < 0 ? -1 : 1;
        // Speed up over about a third of a second, slow down before the goal.
        double accel = topSpeed * 3.2, braking = Math.Sqrt(2 * accel * Math.Abs(d));
        var v = Math.Min(Math.Min(Math.Abs(dx) + accel * dt, topSpeed), Math.Max(braking, topSpeed * 0.25));
        dx = dir * v;
        if (Math.Abs(d) <= Math.Max(v * dt, 0.5))
        {
            x = goal; Stop();
            return [new MovementEvent.Arrived()];
        }
        x += dx * dt;
        return [];
    }

    private IReadOnlyList<MovementEvent> LoseSupport()
    {
        Support = new(SupportKind.Air); fallStart = y; dx = dy = 0; target = null; ledge = null; leaping = false;
        return [new MovementEvent.LostSupport()];
    }

    private IReadOnlyList<MovementEvent> Fly(double dt, DesktopWorld world)
    {
        var y0 = y;
        // Exact for constant acceleration, so a leap lands where it aimed whatever the frame rate.
        double vy = dy + Gravity * dt, y1 = y0 + dy * dt + 0.5 * Gravity * dt * dt;
        if (vy < Terminal) { vy = Terminal; y1 = y0 + vy * dt; }
        dy = vy;
        var nx = x + dx * dt;
        fallStart = Math.Max(fallStart, y1);

        double lo = world.Screens.Min(s => s.Visible.MinX) + Margin, hi = world.Screens.Max(s => s.Visible.MaxX) - Margin;
        if (nx < lo || nx > hi) { nx = Math.Min(Math.Max(nx, lo), Math.Max(lo, hi)); dx *= -0.45; }
        if (!leaping) dx *= Math.Exp(-dt * 0.8);

        if (vy < 0)
        {
            // Window edges first, they are higher up.
            var hit = world.Ledges.Where(l => l.MinX + 8 <= nx && nx <= l.MaxX - 8 && y0 >= l.Y - 0.5 && y1 <= l.Y).MaxBy(l => l.Y);
            if (hit is not null) return Land(nx, hit.Y, new(SupportKind.Window, hit.WindowId), hit);
            if (world.ScreenAt(nx, Math.Max(y1, y0)) is { } s && y1 <= s.Visible.MinY) return Land(nx, s.Visible.MinY, new(SupportKind.Floor), null);
        }
        (x, y) = (nx, y1);
        return [];
    }

    private IReadOnlyList<MovementEvent> Land(double nx, double ny, Support s, Ledge? l)
    {
        var hard = !leaping && fallStart - ny > 150;
        (x, y) = (nx, ny); dx = dy = 0; Support = s; ledge = l; leaping = false;
        return [new MovementEvent.Landed(hard)];
    }
}
