using DeskMate.Core;
using static DeskMate.Core.Tests.Fixtures;

namespace DeskMate.Core.Tests;

public class AnimationTests
{
    private static List<string> Clips(AnimationController a, double seconds)
    {
        var played = new List<string>();
        for (var i = 0; i < (int)(seconds * 60); i++) { a.Advance(1 / 60.0); if (played.Count == 0 || played[^1] != a.Frame.Clip) played.Add(a.Frame.Clip); }
        return played;
    }

    [Fact]
    public void WalkGoesThroughTurnAndBack()
    {
        var a = new AnimationController(Kai);
        a.Play(AnimationState.Walk, Facing.Right); Assert.Equal(["turn", "walk"], Clips(a, 1));
        a.Play(AnimationState.Idle); Assert.Equal(["turn", "idle"], Clips(a, 1));
    }

    [Fact]
    public void SleepAndWakeUpPassThroughSitting()
    {
        var a = new AnimationController(Kai);
        a.Play(AnimationState.Sleep); Assert.Equal(["sit_down", "lie_down", "sleep"], Clips(a, 3));
        a.Play(AnimationState.Idle); Assert.Equal(["lie_down", "sit_down", "idle"], Clips(a, 3));
    }

    [Fact]
    public void DraggingInterruptsAtOnce()
    {
        var a = new AnimationController(Kai);
        a.Play(AnimationState.Sleep); a.Advance(0.1); a.Play(AnimationState.Dragged);
        Assert.Equal("dragged", a.Frame.Clip);
    }

    [Fact]
    public void FramesStayInsideEveryClipFromEveryStateToEveryOther()
    {
        foreach (var c in Characters)
            foreach (var from in Enum.GetValues<AnimationState>())
                foreach (var to in Enum.GetValues<AnimationState>())
                {
                    var a = new AnimationController(c); a.Play(from); Clips(a, 0.4); a.Play(to, Facing.Left);
                    for (var i = 0; i < 90; i++) { a.Advance(1 / 60.0); Assert.InRange(a.Frame.Index, 0, c.Clips[a.Frame.Clip].Frames - 1); }
                }
    }

    [Fact]
    public void GazeGrid() => Assert.Equal((13, 0, 26), (LookGrid.Index(0, 0), LookGrid.Index(-1, -1), LookGrid.Index(1, 1)));
}

public class MovementTests
{
    private static MovementEngine Grounded(double x, DesktopWorld? w = null)
    {
        var m = new MovementEngine(new(x, 80));
        for (var i = 0; i < 30; i++) m.Update(1 / 60.0, w ?? World);
        Assert.Equal(SupportKind.Floor, m.Support.Kind);
        return m;
    }

    [Theory, InlineData(15), InlineData(30), InlineData(60), InlineData(144)]
    public void LeapLandsExactlyWhateverTheFrameRate(double fps)
    {
        var w = new DesktopWorld([Main], [new(9, 400, 900, 500, 400)]);
        var m = Grounded(300, w); m.Leap(new(600, 500));
        var events = new List<MovementEvent>();
        for (var i = 0; i < fps * 3; i++) events.AddRange(m.Update(1 / fps, w));
        Assert.Equal([new MovementEvent.Landed(false)], events);
        Assert.Equal(new Support(SupportKind.Window, 9), m.Support);
        Assert.InRange(m.Position.X, 575, 625); Assert.Equal(500, m.Position.Y, 2);
    }

    [Fact]
    public void RidesAMovingWindowAndFallsWhenItCloses()
    {
        static DesktopWorld W(double dx, double y) => new([Main], [new(9, 400 + dx, 900 + dx, y, 400 + dx)]);
        var m = Grounded(300, W(0, 500)); m.Leap(new(600, 500));
        for (var i = 0; i < 120; i++) m.Update(1 / 60.0, W(0, 500));
        var x = m.Position.X;
        m.Update(1 / 60.0, W(80, 540));
        Assert.Equal(x + 80, m.Position.X, 2); Assert.Equal(540, m.Position.Y, 2);
        Assert.IsType<MovementEvent.LostSupport>(Assert.Single(m.Update(1 / 60.0, World)));
    }

    [Fact]
    public void ResolutionChangeAndADisconnectedMonitorBringTheCharacterBack()
    {
        var small = new DesktopWorld([new Screen(1, new(0, 0, 1024, 768), new(0, 60, 1024, 680))]);
        var right = new Screen(2, new(1512, 0, 1920, 1080), new(1512, 70, 1920, 980));
        foreach (var (m, w, x, y) in new[] { (Grounded(1450), small, 990.0, 60.0), (Grounded(2500, new([Main, right])), World, 1478.0, 70.0) })
        {
            for (var i = 0; i < 60; i++) m.Update(1 / 60.0, w);
            Assert.Equal(x, m.Position.X, 2); Assert.Equal(y, m.Position.Y, 2);
        }
    }

    [Fact]
    public void WorksLeftOfTheMainScreenWhereCoordinatesAreNegative()
    {
        var left = new Screen(2, new(-1920, 0, 1920, 1080), new(-1920, 70, 1920, 980));
        var w = new DesktopWorld([Main, left]);
        var m = Grounded(200, w); m.Walk(-1000, 400);
        for (var i = 0; i < 300; i++) m.Update(1 / 60.0, w);
        Assert.Equal(-1000, m.Position.X, 2);
    }

    [Fact]
    public void ThrowsStayOnScreen()
    {
        var m = Grounded(200); m.Grab(); m.Drag(new(150, 600)); m.Release(new(-9000, 9000));
        for (var i = 0; i < 300; i++) { m.Update(1 / 60.0, World); Assert.True(m.Position.X >= m.Margin - 0.01); }
        Assert.Equal(SupportKind.Floor, m.Support.Kind);
    }

    [Fact]
    public void ChangingTheScalingKeepsThePlaceAndTheSeat()
    {
        var w = new DesktopWorld([Main], [new(9, 400, 900, 500, 400)]);
        var m = Grounded(300, w); m.Leap(new(600, 500));
        for (var i = 0; i < 120; i++) m.Update(1 / 60.0, w);
        var x = m.Position.X;
        m.Rescale(0.5);
        var half = new DesktopWorld([new(1, Main.Frame.Scaled(0.5), Main.Visible.Scaled(0.5))], [new(9, 200, 450, 250, 200)]);
        Assert.Empty(m.Update(1 / 60.0, half));
        Assert.Equal((x / 2, 250), (m.Position.X, m.Position.Y)); Assert.True(m.IsOnWindow);
    }

    [Fact]
    public void LedgesAreCutByWindowsInFront()
    {
        WindowInfo back = new(1, new(100, 200, 1000, 400)), front = new(2, new(400, 300, 300, 380));
        var l = DesktopWorld.FindLedges([front, back], [Main]);
        Assert.Equal([(100, 400), (700, 1100)], l.Where(x => x.WindowId == 1).Select(x => (x.MinX, x.MaxX)));
        Assert.Equal([680], l.Where(x => x.WindowId == 2).Select(x => x.Y));
    }

    [Fact]
    public void NoLedgeOnMaximisedOrTinyWindows() =>
        Assert.Empty(DesktopWorld.FindLedges([new(1, new(0, 70, 1512, 874)), new(2, new(10, 200, 90, 100))], [Main]));
}

public class CompanionTests
{
    private static readonly AppSettings Quiet = new() { RandomActivities = false };

    [Fact]
    public void EveryCharacterStaysOnScreenForAnHour()
    {
        var right = new Screen(2, new(1512, 0, 1920, 1080), new(1512, 0, 1920, 1050));
        Parallel.ForEach(Characters, c =>
        {
            var k = Companion(c, seed: 5); var states = new HashSet<AnimationState>();
            for (var i = 0; i < 3600 * 30; i++)
            {
                var open = i / 30 % 90 < 60;
                var w = new DesktopWorld([Main, right], open ? [new(3, 300, 900, 420, 300)] : []);
                var o = k.Tick(1 / 30.0, w); states.Add(o.State);
                Assert.InRange(o.Position.X, 0, 3432); Assert.InRange(o.Position.Y, 0, 1200);
                Assert.True(c.Clips.ContainsKey(o.Frame.Clip));
            }
            Assert.True(states.Count >= 12, $"{c.Id}: {string.Join(' ', states)}");
        });
    }

    [Theory]
    [InlineData(Activity.Sit), InlineData(Activity.Stroll), InlineData(Activity.Dance), InlineData(Activity.Sleep), InlineData(Activity.Work), InlineData(Activity.Eat), InlineData(Activity.Wave), InlineData(Activity.Jump)]
    public void EveryPanelActionWorksFromEveryPosture(Activity a)
    {
        foreach (var c in Characters)
            foreach (var before in new[] { Activity.Sit, Activity.Sleep, Activity.Stroll, Activity.Dance })
            {
                var k = Companion(c, settings: Quiet); k.Run(4);
                k.Perform(before, World); k.Run(3); k.Perform(a, World);
                var seen = false; k.Run(3, each: o => seen |= o.State == a.State());
                Assert.True(seen, $"{c.Id}: {before} then {a}");
            }
    }

    [Fact]
    public void ClosingTheWindowMakesItFallLandAndComplain()
    {
        var w = new DesktopWorld([Main], [new(5, 500, 1000, 560, 500)]);
        var c = Companion(); c.Run(4, w); c.Perform(Activity.Perch, w);
        Assert.Equal((AnimationState.Perch, 560), (c.Run(9, w).State, c.Movement.Position.Y));
        var states = new List<AnimationState>(); var flush = 0.0;
        c.Run(7, each: o => { if (states.Count == 0 || states[^1] != o.State) states.Add(o.State); flush = Math.Max(flush, o.Flush); });
        Assert.Equal([AnimationState.Fall, AnimationState.Land, AnimationState.Annoyed], states.Take(3)); Assert.True(flush > 0.9);
    }

    [Fact]
    public void PokeReactsAndFollowingReachesTheCursor()
    {
        var c = Companion(settings: Quiet); c.Run(5); c.Poke();
        var o = c.Run(0.3); Assert.Equal(AnimationState.Interact, o.State); Assert.NotNull(o.Bubble);
        c.Run(5); c.SetFollowsCursor(true);
        for (var i = 0; i < 900; i++) { c.CursorMoved(new(1300, 300), 1 / 60.0); c.Tick(1 / 60.0, World); }
        Assert.InRange(c.Movement.Position.X, 1170, 1290); Assert.Equal(AnimationState.LookAtCursor, c.Animation.State);
    }

    [Fact]
    public void RandomActivitiesAndBubblesCanBeTurnedOff()
    {
        var c = Companion(settings: Quiet with { SpeechBubbles = false, CursorInteraction = false }); c.Run(6);
        c.Run(200, each: o => { Assert.Equal(AnimationState.Idle, o.State); Assert.Null(o.Bubble); });
    }

    [Fact]
    public void FrequencySettingsChangeWhatACharacterDoes()
    {
        double Share(double movement, double animation, Func<Activity, bool> which)
        {
            var b = new BehaviourEngine(Characters[1].Personality, 11); var n = 0;
            for (var i = 0; i < 2000; i++) if (which(b.Choose(new(14, true, Activities.All.ToHashSet(), movement, animation))!.Value.Activity)) n++;
            return n / 2000.0;
        }
        Assert.Equal(0, Share(0, 1, a => a.Travels()));
        Assert.True(Share(3, 1, a => a.Travels()) > Share(1, 1, a => a.Travels()) * 1.3);
        Assert.True(Share(1, 3, a => a is Activity.Dance or Activity.Wave) > Share(1, 0.5, a => a is Activity.Dance or Activity.Wave) * 1.5);
    }

    [Fact]
    public void SensitivityDecidesHowEasilyTheCursorIsNoticed()
    {
        int Noticed(double s)
        {
            var c = Companion(settings: Quiet with { InteractionSensitivity = s }); var n = 0;
            for (var i = 0; i < 6000; i++) { c.CursorMoved(new(1100 + 20 * Math.Sin(i / 20.0), 160), 1 / 60.0); if (c.Tick(1 / 60.0, World).State == AnimationState.LookAtCursor) n++; }
            return n;
        }
        Assert.Equal(0, Noticed(1)); Assert.True(Noticed(3) > 0);
    }

    [Fact]
    public void SixDistinctCharacters()
    {
        Assert.Equal(["kai", "mika", "ren", "luna", "bolt", "nyx"], Characters.Select(c => c.Id));
        Assert.Equal(6, Characters.Select(c => string.Join(',', c.Personality.Likes.OrderByDescending(p => p.Value).Take(3).Select(p => p.Key))).Distinct().Count());
    }
}
