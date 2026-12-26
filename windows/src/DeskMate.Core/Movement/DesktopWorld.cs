namespace DeskMate.Core;

/// <param name="Visible">The part not covered by the taskbar.</param>
public sealed record Screen(long Id, Rect Frame, Rect Visible);

/// <summary>An ordinary application window. Front most first when in a list.</summary>
public readonly record struct WindowInfo(long Id, Rect Frame);

/// <summary>The visible part of a window's top edge.</summary>
public sealed record Ledge(long WindowId, double MinX, double MaxX, double Y, double WindowMinX);

public sealed record DesktopWorld(IReadOnlyList<Screen> Screens, IReadOnlyList<Ledge> Ledges)
{
    public DesktopWorld(IReadOnlyList<Screen> screens) : this(screens, []) { }

    public Screen? ScreenAt(double x, double y)
    {
        Screen? best = null;
        var least = double.PositiveInfinity;
        foreach (var s in Screens)
        {
            if (s.Frame.Contains(x, y)) return s;
            var d = Distance(s.Frame, x, y);
            if (d < least) { least = d; best = s; }
        }
        return best;
    }

    private static double Distance(Rect r, double x, double y)
    {
        double dx = Math.Max(Math.Max(r.MinX - x, 0), x - r.MaxX), dy = Math.Max(Math.Max(r.MinY - y, 0), y - r.MaxY);
        return dx * dx + dy * dy;
    }

    /// <summary>Range that can be walked from a screen's floor without a step: neighbours whose floors line up are joined.</summary>
    public (double Min, double Max) FloorRange(Screen s)
    {
        double lo = s.Visible.MinX, hi = s.Visible.MaxX;
        for (var grew = true; grew;)
        {
            grew = false;
            foreach (var o in Screens.Where(o => Math.Abs(o.Visible.MinY - s.Visible.MinY) < 2))
            {
                if (Math.Abs(o.Visible.MinX - hi) < 2 && o.Visible.MaxX > hi) { hi = o.Visible.MaxX; grew = true; }
                if (Math.Abs(o.Visible.MaxX - lo) < 2 && o.Visible.MinX < lo) { lo = o.Visible.MinX; grew = true; }
            }
        }
        return (lo, Math.Max(hi, lo));
    }

    /// <summary>Finds the visible top edges of a front to back window list.</summary>
    public static IReadOnlyList<Ledge> FindLedges(IReadOnlyList<WindowInfo> windows, IReadOnlyList<Screen> screens, double minWidth = 120, double headroom = 130)
    {
        var found = new List<Ledge>();
        for (var i = 0; i < windows.Count; i++)
        {
            var w = windows[i];
            var y = w.Frame.MaxY;
            var s = screens.FirstOrDefault(s => s.Frame.Contains(w.Frame.MidX, y - 1));
            if (s is null || y + headroom >= s.Visible.MaxY + 1 || y <= s.Visible.MinY + 60) continue;
            var free = new List<(double A, double B)> { (Math.Max(w.Frame.MinX, s.Visible.MinX), Math.Min(w.Frame.MaxX, s.Visible.MaxX)) };
            // Windows in front hide the edge, or hide a body that would sit on it.
            foreach (var f in windows.Take(i).Where(f => f.Frame.MinY < y + 40 && f.Frame.MaxY > y - 4))
            {
                double a = f.Frame.MinX, b = f.Frame.MaxX;
                free = [.. free.SelectMany(r => b <= r.A || a >= r.B ? [r] : new[] { (r.A, a), (b, r.B) }.Where(p => p.Item2 > p.Item1))];
            }
            found.AddRange(free.Where(r => r.B - r.A >= minWidth).Select(r => new Ledge(w.Id, r.A, r.B, y, w.Frame.MinX)));
        }
        return found;
    }
}
