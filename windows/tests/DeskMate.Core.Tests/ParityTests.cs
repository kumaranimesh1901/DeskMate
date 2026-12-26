using System.Text.Json;
using DeskMate.Core;

namespace DeskMate.Core.Tests;

/// <summary>
/// The Mac engine recorded ten minutes of each character's life in shared/parity. The Windows engine has to live
/// exactly the same ten minutes. ParityTests.swift contains the same script.
/// </summary>
public class ParityTests
{
    private sealed record Sample(double T, double X, double Y, string Clip, int Frame, bool Mirrored, AnimationState State, string? Bubble);

    [Theory, InlineData("kai"), InlineData("mika"), InlineData("ren"), InlineData("luna"), InlineData("bolt"), InlineData("nyx")]
    public void LivesTheSameTenMinutesAsOnTheMac(string id)
    {
        var recorded = JsonSerializer.Deserialize<List<Sample>>(File.ReadAllBytes(Path.Combine(Fixtures.Shared, "parity", id + ".json")), Json.Options)!;
        var live = Live(Fixtures.Character(id));
        Assert.Equal(recorded.Count, live.Count);
        foreach (var (a, b) in live.Zip(recorded))
        {
            Assert.True(Math.Abs(a.X - b.X) <= 0.01 && Math.Abs(a.Y - b.Y) <= 0.01 && a with { X = b.X, Y = b.Y, T = b.T } == b, $"{id} differs from the Mac.\nWindows: {a}\nMac:     {b}");
        }
    }

    private static List<Sample> Live(DeskCharacter c)
    {
        var k = new Companion(c, new() { IdleDuration = 4 }, new(700, 160), 42) { Hour = () => 14 };
        var samples = new List<Sample>();
        for (var i = 0; i < 36_000; i++)
        {
            var t = i / 60.0;
            var w = Desktop(t);
            k.CursorMoved(new(760 + 500 * Math.Sin(t / 7), 300 + 200 * Math.Sin(t / 3)), 1 / 60.0);
            switch (i)
            {
                case 6_000: k.Perform(Activity.Dance, w); break;
                case 7_800: k.Perform(Activity.Perch, w); break;
                case 12_000: k.Poke(); break;
                case 13_000: k.Grab(k.Movement.Position); break;
                case >= 13_001 and <= 13_030: k.Drag(new(600 + (i - 13_000) * 5, 500)); break;
                case 13_031: k.Release(w); break;
                case 18_000: k.SetFollowsCursor(true); break;
                case 20_400: k.SetFollowsCursor(false); break;
                case 24_000: k.Perform(Activity.Sleep, w); break;
                case 27_000: k.Perform(Activity.Jump, w); break;
            }
            var o = k.Tick(1 / 60.0, w);
            if (i % 30 == 0) samples.Add(new(t, o.Position.X, o.Position.Y, o.Frame.Clip, o.Frame.Index, o.Frame.Mirrored, o.State, o.Bubble));
        }
        return samples;
    }

    /// <summary>Two screens with different floors, and windows that open, move, overlap and close.</summary>
    private static DesktopWorld Desktop(double t)
    {
        Screen[] screens = [new(1, new(0, 0, 1512, 982), new(0, 70, 1512, 874)), new(2, new(1512, 0, 1920, 1080), new(1512, 0, 1920, 1050))];
        var windows = new List<WindowInfo>();
        var m = t % 120;
        if (m is >= 60 and < 80) windows.Add(new(6, new(420, 260, 240, 400)));
        if (m is >= 20 and < 95) windows.Add(new(5, new(300 + Math.Min(Math.Max(m - 50, 0), 5) * 20, 200, 700, 360)));
        windows.Add(new(7, new(1900, 100, 800, 500)));
        return new(screens, DesktopWorld.FindLedges(windows, screens));
    }
}
