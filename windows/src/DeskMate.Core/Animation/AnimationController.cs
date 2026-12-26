namespace DeskMate.Core;

/// <summary>One sprite to draw.</summary>
public readonly record struct Frame(string Clip, int Index, bool Mirrored);

/// <summary>
/// The animation state machine.
///
/// A request for a new state becomes a queue of steps: the clips that carry the body from its current posture to the
/// new one, then the state's own clip. A transition that has started always finishes, so nothing pops, and the rest of
/// the queue is planned again from where it ends.
/// </summary>
public sealed class AnimationController
{
    private enum Mode { Once, Loop, Hold, Look }

    /// <param name="To">Inclusive. When From is larger, the clip plays backwards.</param>
    /// <param name="Facing">Applied when the step starts.</param>
    private sealed record Step(AnimationState State, string Clip, int From, int To, Mode Mode, Facing? Facing, Posture Ends, bool IsTransition);

    private static readonly HashSet<string> SidedClips = ["walk", "run", "turn", "fall", "land", "sleep", "lie_down", "eat", "play"];

    private DeskCharacter character;
    private List<Step> steps;
    private double clock;                                   // seconds into the current step
    private double lookX, lookY, lookTargetX, lookTargetY;  // gaze, -1 to 1

    public AnimationState State { get; private set; } = AnimationState.Idle;
    public Facing Facing { get; private set; } = Facing.Right;
    /// <summary>Extra height of the sprite above its feet position, at size 1.</summary>
    public double Hop { get; private set; }
    /// <summary>Playback speed of walk and run, so that the feet match the ground.</summary>
    public double LocomotionRate { get; set; } = 1;

    public AnimationController(DeskCharacter character) { this.character = character; steps = [Main(AnimationState.Idle)]; }

    public void SetCharacter(DeskCharacter c)
    {
        character = c; State = AnimationState.Idle; steps = [Main(AnimationState.Idle)]; clock = 0; Hop = 0; LocomotionRate = 1;
    }

    /// <summary>Where the body is once the current step is done.</summary>
    public Posture Posture => steps[0].Ends;
    public bool IsInTransition => steps[0].IsTransition;

    // ---- Requests ----

    public void Play(AnimationState wantedState, Facing? newFacing = null)
    {
        var goal = character.Supports(wantedState) ? wantedState : AnimationState.Idle;
        var wanted = newFacing ?? Facing;
        if (goal == State && steps[0].State == goal && steps[^1].Mode != Mode.Once
            && (wanted == Facing || character.PostureFor(goal) != Posture.Moving)) return;

        if (goal.Interrupts())
        {
            Facing = wanted; steps = Interrupting(goal); State = goal; clock = 0; Hop = 0;
            return;
        }
        // Keep a running transition, replace everything after it.
        List<Step> kept = steps[0].IsTransition ? [steps[0]] : [];
        Posture start = steps[0].Ends, end = character.PostureFor(goal);
        var plan = new List<Step>();
        if (start == Posture.Moving && end == Posture.Moving && wanted != Facing)
        {
            // Turn around through the front view.
            plan.AddRange(Route(Posture.Moving, Posture.Standing, goal));
            var back = Route(Posture.Standing, Posture.Moving, goal);
            if (back.Count > 0) back[0] = back[0] with { Facing = wanted };
            plan.AddRange(back);
        }
        else
        {
            plan.AddRange(Route(start, end, goal));
            if (end == Posture.Moving && wanted != Facing && plan.Count > 0) plan[0] = plan[0] with { Facing = wanted };
        }
        var last = Main(goal);
        if (end == Posture.Moving || newFacing is not null) last = last with { Facing = wanted };
        steps = [.. kept, .. plan, last];
        State = goal;
        if (kept.Count == 0) { clock = 0; Begin(); }
    }

    /// <summary>The air phase of a leap is over.</summary>
    public void TouchDown()
    {
        if (State != AnimationState.Leap) return;
        var n = Frames("jump");
        steps = [new(AnimationState.Leap, "jump", At(0.70, n), n - 1, Mode.Once, null, Posture.Standing, true)];
        clock = 0; Hop = 0;
    }

    /// <summary>Gaze direction, each axis -1 to 1. x is to the right, y is up.</summary>
    public void LookToward(double x, double y) => (lookTargetX, lookTargetY) = (Math.Clamp(x, -1, 1), Math.Clamp(y, -1, 1));

    // ---- Time ----

    /// <summary>Advances the animation. Returns the state that has just finished, if any.</summary>
    public AnimationState? Advance(double dt)
    {
        var ease = 1 - Math.Exp(-dt * 7);
        lookX += (lookTargetX - lookX) * ease; lookY += (lookTargetY - lookY) * ease;
        clock += dt * Rate;
        AnimationState? finished = null;
        while (steps[0] is { Mode: Mode.Once } s && clock >= Length(s))
        {
            clock -= Length(s);
            steps.RemoveAt(0);
            if (steps.Count == 0)
            {
                finished = s.State;
                State = AnimationState.Idle;
                steps = [Main(AnimationState.Idle)]; clock = 0;
            }
            Begin();
        }
        Hop = JumpHeight();
        return finished;
    }

    public Frame Frame
    {
        get
        {
            var s = steps[0];
            // Front views are never mirrored, or props and partings would switch sides while standing still.
            // Clips that show a side do follow the facing.
            var sided = SidedClips.Contains(s.Clip) || character.Id == "bolt";
            return new(s.Clip, Index(s), sided && s.Clip != "look" && Facing == Facing.Left);
        }
    }

    // ---- Planning ----

    private int Frames(string clip) => Math.Max(character.Clips.TryGetValue(clip, out var c) ? c.Frames : 1, 1);
    private double Fps(string clip) => character.Clips.TryGetValue(clip, out var c) ? c.Fps : 12;
    private static int At(double t, int n) => Math.Min(Math.Max((int)Math.Floor(t * n), 0), n - 1);

    private Step Main(AnimationState s)
    {
        var loops = !character.Clips.TryGetValue(s.Clip(), out var info) || info.Loop;
        var mode = s == AnimationState.LookAtCursor ? Mode.Look : loops ? Mode.Loop : Mode.Once;
        return new(s, s.Clip(), 0, Frames(s.Clip()) - 1, mode, null, character.PostureFor(s), false);
    }

    private List<Step> Interrupting(AnimationState s)
    {
        if (s != AnimationState.Leap) return [s == AnimationState.Land ? Main(s) with { Ends = Posture.Standing } : Main(s)];
        var n = Frames("jump");
        return [new(s, "jump", 0, At(0.33, n), Mode.Once, null, Posture.Airborne, true),
                new(s, "jump", At(0.50, n), At(0.50, n), Mode.Hold, null, Posture.Airborne, false)];
    }

    /// <summary>Clips that carry the body between two postures.</summary>
    private List<Step> Route(Posture a, Posture b, AnimationState s)
    {
        List<Step> Clip(string name, bool reversed, Posture end)
        {
            if (!character.Clips.ContainsKey(name)) return [];
            var last = Frames(name) - 1;
            return [new(s, name, reversed ? last : 0, reversed ? 0 : last, Mode.Once, null, end, true)];
        }
        if (a == b) return [];
        return (a, b) switch
        {
            (Posture.Standing, Posture.Sitting) => Clip("sit_down", false, Posture.Sitting),
            (Posture.Sitting, Posture.Standing) => Clip("sit_down", true, Posture.Standing),
            (Posture.Sitting, Posture.Lying) => Clip("lie_down", false, Posture.Lying),
            (Posture.Lying, Posture.Sitting) => Clip("lie_down", true, Posture.Sitting),
            (Posture.Standing, Posture.Moving) => Clip("turn", false, Posture.Moving),
            (Posture.Moving, Posture.Standing) => Clip("turn", true, Posture.Standing),
            (Posture.Sitting, Posture.Perched) or (Posture.Perched, Posture.Sitting) or (Posture.Airborne, _) => [],
            (Posture.Perched, _) => Route(Posture.Sitting, b, s),
            (_, Posture.Perched) => Route(a, Posture.Sitting, s),
            (Posture.Moving, _) => [.. Route(Posture.Moving, Posture.Standing, s), .. Route(Posture.Standing, b, s)],
            (_, Posture.Moving) => [.. Route(a, Posture.Standing, s), .. Route(Posture.Standing, Posture.Moving, s)],
            (Posture.Standing, Posture.Lying) => [.. Route(Posture.Standing, Posture.Sitting, s), .. Route(Posture.Sitting, Posture.Lying, s)],
            (Posture.Lying, Posture.Standing) => [.. Route(Posture.Lying, Posture.Sitting, s), .. Route(Posture.Sitting, Posture.Standing, s)],
            _ => [],
        };
    }

    // ---- Playback ----

    private void Begin() { if (steps[0].Facing is { } f) Facing = f; }

    private double Rate
    {
        get
        {
            var s = steps[0];
            if (s.Clip is "walk" or "run") return LocomotionRate;
            // Hurry through a transition when something else is waiting behind it.
            return s.IsTransition && steps.Count > 2 ? 1.35 : 1;
        }
    }

    private static int Count(Step s) => Math.Abs(s.To - s.From) + 1;
    private double Length(Step s) => Count(s) / Math.Max(Fps(s.Clip), 1);

    private int Index(Step s)
    {
        int i = (int)(clock * Fps(s.Clip) + 1e-6), n = Count(s);
        return s.Mode switch
        {
            Mode.Hold => s.From,
            Mode.Look => LookGrid.Index(lookX, lookY),
            Mode.Loop => s.From + i % n,
            _ => s.From + Math.Min(i, n - 1) * (s.To >= s.From ? 1 : -1),
        };
    }

    private double JumpHeight()
    {
        if (steps[0] is not { State: AnimationState.Jump, Clip: "jump", Mode: Mode.Once } s) return 0;
        var t = (clock / Length(s) - 0.30) / 0.46;
        return t is > 0 and < 1 ? 36 * 4 * t * (1 - t) : 0;
    }
}

/// <summary>The "look" clip is a grid of head turns: 9 directions by 3 heights (down, level, up).</summary>
public static class LookGrid
{
    public const int Columns = 9, Rows = 3;

    public static int Index(double x, double y)
    {
        static int Pick(double v, int n) => Math.Min(Math.Max((int)Math.Round((v + 1) / 2 * (n - 1), MidpointRounding.AwayFromZero), 0), n - 1);
        return Pick(y, Rows) * Columns + Pick(x, Columns);
    }
}
