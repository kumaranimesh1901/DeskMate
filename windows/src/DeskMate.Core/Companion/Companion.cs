namespace DeskMate.Core;

public enum Sound { Hop, Land, Thud, Pop, Chime }

/// <summary>
/// The living character: joins behaviour, movement, animation and speech.
///
/// The app calls <see cref="Tick"/> once per frame and draws the result. All input arrives through the methods below,
/// so the whole companion runs without a screen in tests.
/// </summary>
public sealed class Companion
{
    /// <param name="Position">Feet position in desktop units.</param>
    /// <param name="Hop">Extra height of the sprite, already scaled.</param>
    /// <param name="Flush">0 to 1, the annoyed orange flush.</param>
    public readonly record struct Output(Frame Frame, Point Position, double Hop, string? Bubble, double Flush, bool IsGrounded, AnimationState State);

    private abstract record Plan
    {
        public sealed record Resting(double Until) : Plan;
        /// <summary>Until is null when it ends by itself.</summary>
        public sealed record Doing(Activity Activity, double? Until) : Plan;
        /// <summary>Walking, then perhaps leaping to a point.</summary>
        public sealed record Travelling(Activity Activity, Point? Then) : Plan;
        public sealed record Manual(double? Until) : Plan;
        public sealed record Airborne(bool Voluntary, Activity? Then) : Plan;
        public sealed record Recovering : Plan;
        public sealed record Held : Plan;
        public sealed record Watching(double Until) : Plan;
    }

    private Plan plan = new Plan.Airborne(true, null);
    private double now, flush, cursorSpeed, nextWatch = 6;
    private readonly SpeechEngine speech = new();
    private (string Text, double Until)? bubble;
    private Point cursor = new(-1e6, -1e6), grabOffset;
    private readonly List<(double T, Point P)> trail = [];
    private List<Sound> sounds = [];
    private bool greeted;
    /// <summary>Whether the last fall came from the user's hand and not from a closed window.</summary>
    private bool wasDropped;

    public DeskCharacter Character { get; private set; }
    public AppSettings Settings { get; set; }
    public AnimationController Animation { get; }
    public MovementEngine Movement { get; }
    public BehaviourEngine Brain { get; private set; }
    public bool FollowsCursor { get; private set; }
    /// <summary>Hour of the day, replaceable in tests.</summary>
    public Func<int> Hour { get; init; } = () => DateTime.Now.Hour;

    public Companion(DeskCharacter character, AppSettings settings, Point position, ulong seed)
    {
        Character = character; Settings = settings;
        Animation = new(character); Movement = new(position); Brain = new(character.Personality, seed);
    }

    public void SetCharacter(DeskCharacter c, ulong seed)
    {
        Character = c; Animation.SetCharacter(c); Brain = new(c.Personality, seed);
        Movement.Stop(); bubble = null; flush = 0; greeted = false; FollowsCursor = false;
        plan = Movement.IsAirborne ? new Plan.Airborne(true, null) : new Plan.Resting(now + 2);
        sounds.Add(Sound.Chime);
    }

    /// <summary>Sounds to play since the last call.</summary>
    public IReadOnlyList<Sound> TakeSounds()
    {
        if (sounds.Count == 0) return [];
        var s = sounds; sounds = []; return s;
    }

    public bool IsAsleep => Animation.State == AnimationState.Sleep && !Animation.IsInTransition;
    /// <summary>True when something moves across the screen and needs a high frame rate.</summary>
    public bool NeedsSmoothMotion => Movement.IsMoving || Movement.IsAirborne || Movement.IsHeld || Animation.State == AnimationState.Jump;

    // ---- Commands from the user ----

    /// <summary>Actions from the panel and the context menu.</summary>
    public void Perform(Activity a, DesktopWorld world)
    {
        if (Movement.IsHeld || Movement.IsAirborne) return;
        FollowsCursor = false;
        Brain.Note(a);
        Start(a, null, world, asked: true);
    }

    public void SetFollowsCursor(bool on)
    {
        FollowsCursor = on;
        if (on) Say(Moment.Cursor, urgent: true); else if (plan is Plan.Travelling) Rest();
    }

    public void Poke()
    {
        if (Movement.IsHeld || Movement.IsAirborne || plan is Plan.Recovering) return;
        Movement.Stop();
        // Perched characters stay seated, the others react with their whole body.
        if (!(Movement.IsOnWindow && Animation.Posture == Posture.Perched))
        {
            plan = new Plan.Manual(null); Animation.Play(AnimationState.Interact);
        }
        Say(Moment.Poked, urgent: true); sounds.Add(Sound.Pop);
    }

    public void Grab(Point p)
    {
        grabOffset = new(Movement.Position.X - p.X, Movement.Position.Y - p.Y);
        Movement.Grab(); trail.Clear(); trail.Add((now, p)); plan = new Plan.Held();
        Animation.Play(AnimationState.Dragged); bubble = null;
        Say(Moment.Dragged, urgent: true, chance: 0.5);
    }

    public void Drag(Point p)
    {
        if (!Movement.IsHeld) return;
        Movement.Drag(new(p.X + grabOffset.X, p.Y + grabOffset.Y));
        trail.Add((now, p)); trail.RemoveAll(t => now - t.T > 0.12);
    }

    public void Release(DesktopWorld world)
    {
        if (!Movement.IsHeld) return;
        var v = new Velocity(0, 0);
        if (trail.Count > 0 && trail[^1].T - trail[0].T is > 0.01 and var time)
            v = new((trail[^1].P.X - trail[0].P.X) / time, (trail[^1].P.Y - trail[0].P.Y) / time);
        var floor = world.ScreenAt(Movement.Position.X, Movement.Position.Y)?.Visible.MinY ?? 0;
        Movement.Release(v); wasDropped = true;
        // Put down gently near the ground, otherwise fall.
        var gentle = Movement.Position.Y - floor < 40;
        plan = new Plan.Airborne(gentle, null);
        Animation.Play(gentle ? AnimationState.Leap : AnimationState.Fall, v.Dx < -40 ? Facing.Left : v.Dx > 40 ? Facing.Right : null);
    }

    public void CursorMoved(Point p, double dt)
    {
        if (dt > 0) cursorSpeed = cursorSpeed * 0.8 + Math.Min(Length(p.X - cursor.X, p.Y - cursor.Y) / dt, 4000) * 0.2;
        cursor = p;
    }

    /// <summary>See <see cref="MovementEngine.Rescale"/>.</summary>
    public void Rescale(double k)
    {
        Movement.Rescale(k);
        cursor = new(cursor.X * k, cursor.Y * k); grabOffset = new(grabOffset.X * k, grabOffset.Y * k);
        trail.Clear();
        if (plan is Plan.Travelling { Then: { } p } t) plan = t with { Then = new(p.X * k, p.Y * k) };
    }

    // ---- Time ----

    public Output Tick(double dt, DesktopWorld world)
    {
        dt = Math.Min(Math.Max(dt, 0), 0.1);          // after a pause or a sleep of the computer, do not jump ahead
        now += dt;
        foreach (var e in Movement.Update(dt, world)) Handle(e);
        UpdateRate();
        Look();
        var finished = Animation.Advance(dt);
        Think(finished, world);
        Brain.Spend(CurrentActivity, dt);
        if (bubble is { } b && now >= b.Until) bubble = null;
        var hot = Animation.State == AnimationState.Annoyed;
        flush += ((hot ? 1 : 0) - flush) * (1 - Math.Exp(-dt * (hot ? 5 : 2)));
        return new(Animation.Frame, Movement.Position, Animation.Hop * Settings.CharacterSize, Settings.SpeechBubbles ? bubble?.Text : null,
            flush < 0.01 ? 0 : flush, !Movement.IsAirborne && !Movement.IsHeld, Animation.State);
    }

    public Activity? CurrentActivity => plan switch { Plan.Doing d => d.Activity, Plan.Travelling t => t.Activity, _ => null };

    // ---- Decisions ----

    private void Think(AnimationState? finished, DesktopWorld world)
    {
        switch (plan)
        {
            case Plan.Recovering when finished == AnimationState.Land:
                plan = new Plan.Manual(now + 3.6); Animation.Play(AnimationState.Annoyed);
                if (!wasDropped) Say(Moment.Annoyed, urgent: true);
                break;
            case Plan.Manual m:
                if (m.Until is { } e ? now >= e : finished is not null) Rest();
                break;
            case Plan.Doing d:
                if (d.Until is { } end ? now >= end : finished == d.Activity.State()) Rest();
                break;
            case Plan.Travelling t:
                if (!Movement.IsMoving && t.Then is null) Rest(); else if (FollowsCursor) Follow(world);
                break;
            case Plan.Watching w:
                if (FollowsCursor) Follow(world); else if (now >= w.Until) Rest();
                break;
            case Plan.Resting r:
                Decide(r.Until, world);
                break;
        }
    }

    private void Decide(double until, DesktopWorld world)
    {
        if (!greeted && now > 1.2) { greeted = true; Greet(); return; }
        if (FollowsCursor) { Follow(world); return; }
        if (Settings.CursorInteraction && now >= nextWatch && CursorDistance < 260 * Settings.CharacterSize * Settings.InteractionSensitivity
            && cursorSpeed > 60 / Settings.InteractionSensitivity && Animation.Posture == Posture.Standing)
        {
            plan = new Plan.Watching(now + Brain.Random(2.5, 6)); nextWatch = now + Brain.Random(14, 40) / Settings.InteractionSensitivity;
            Animation.Play(AnimationState.LookAtCursor); Say(Moment.Cursor, urgent: false);
            return;
        }
        if (now < until) return;
        if (!Settings.RandomActivities) { plan = new Plan.Resting(now + 3); return; }
        var can = Activities.All.Where(a => Character.Supports(a.State())).ToHashSet();
        var c = new BehaviourEngine.Context(Hour(), Settings.SitOnWindows && Reachable(world).Count > 0, can, Settings.MovementFrequency, Settings.AnimationFrequency);
        if (Brain.Choose(c) is { } choice) Start(choice.Activity, choice.Duration, world, asked: false); else Rest();
    }

    private void Start(Activity a, double? duration, DesktopWorld world, bool asked)
    {
        var (min, max) = a.Duration();
        var time = duration ?? Brain.Random(min, max);
        switch (a)
        {
            case Activity.Stroll or Activity.Run:
                Stroll(a, world);
                break;
            case Activity.Perch:
                // Nothing to sit on: the ground will do.
                if (Brain.Pick(Reachable(world)) is not { } l) { Start(Activity.Sit, time, world, asked); return; }
                Climb(l);
                break;
            case Activity.LookAround:
                Movement.Stop(); plan = new Plan.Doing(a, now + time); Animation.Play(AnimationState.LookAtCursor);
                break;
            case Activity.Jump or Activity.Wave:
                Movement.Stop(); plan = new Plan.Doing(a, null); Animation.Play(a.State());
                if (a == Activity.Jump) sounds.Add(Sound.Hop);
                break;
            default:
                Movement.Stop();
                plan = new Plan.Doing(a, now + (asked ? Math.Max(time, 12) : time));
                Animation.Play(a == Activity.Sit && Movement.IsOnWindow && Character.Supports(AnimationState.Perch) ? AnimationState.Perch : a.State());
                break;
        }
        switch (a)
        {
            case Activity.Dance: Say(Moment.Dance, asked, asked ? 0.6 : 1); break;
            case Activity.Sleep: Say(Moment.Sleepy, asked); break;
            case Activity.Work: Say(Moment.Work, false); break;
            case Activity.Eat: Say(Moment.Eat, false); break;
            case Activity.Game or Activity.Read or Activity.Sing or Activity.Play or Activity.Float: Say(Moment.Favourite, false); break;
            case Activity.Sit or Activity.LookAround or Activity.Perch: Say(Moment.Chat, false); break;
        }
    }

    private void Rest()
    {
        Movement.Stop();
        plan = new Plan.Resting(now + Brain.Pause(Settings));
        Animation.Play(Movement.IsOnWindow && Animation.Posture == Posture.Perched ? AnimationState.Perch : AnimationState.Idle);
    }

    private void Greet()
    {
        plan = new Plan.Doing(Activity.Wave, null); Animation.Play(AnimationState.Wave); Say(Moment.Greeting, urgent: true);
    }

    // ---- Going places ----

    private void Stroll(Activity a, DesktopWorld world)
    {
        // From a window, go down first or wander along the edge.
        var (min, max) = Movement.WalkRange(world);
        double x = Movement.Position.X, span = max - min;
        if (Movement.IsOnWindow) { if (span < 160 || Brain.Chance(0.6)) { HopDown(world); return; } }
        else if (Brain.Chance(0.25) && OtherFloor(world) is { } p) { Head(a, p.Edge, p.Landing); return; }
        // Mostly short walks, sometimes all the way. Never a step or two.
        var far = a == Activity.Run || Brain.Chance(0.25);
        var lo = Math.Min(110, span * 0.4);
        var d = far ? Brain.Random(Math.Min(span * 0.45, 400), Math.Max(span, 401)) : Brain.Random(lo, Math.Max(Math.Min(span * 0.4, 460), lo + 1));
        double roomRight = max - x, roomLeft = x - min;
        var right = roomRight >= lo && (roomLeft < lo || Brain.Chance(roomRight / Math.Max(span, 1) * 0.7 + 0.15));
        Head(a, Math.Min(Math.Max(x + (right ? d : -d), min), max), null);
    }

    private void Head(Activity a, double to, Point? then)
    {
        var run = a == Activity.Run && Character.Supports(AnimationState.Run);
        var speed = run ? Character.Locomotion.Run : Character.Locomotion.Walk;
        plan = new Plan.Travelling(a, then);
        if (Math.Abs(to - Movement.Position.X) < 3) { Arrive(); return; }
        Movement.Walk(to, speed * Settings.CharacterSize * Settings.MovementSpeed * Character.Personality.Pace);
        Animation.Play(run ? AnimationState.Run : AnimationState.Walk, to < Movement.Position.X ? Facing.Left : Facing.Right);
    }

    private void Climb(Ledge l)
    {
        // Run up from beside the landing spot, then one big jump.
        var x = Math.Min(Math.Max(Brain.Random(l.MinX + 40, Math.Max(l.MaxX - 40, l.MinX + 41)), l.MinX + 30), l.MaxX - 30);
        var side = Movement.Position.X < x ? -1 : 1;
        Head(Activity.Perch, x + side * Brain.Random(60, 130), new(x, l.Y));
    }

    private void HopDown(DesktopWorld world)
    {
        if (world.ScreenAt(Movement.Position.X, Movement.Position.Y) is not { } s) return;
        var dx = Brain.Random(50, 120) * (Brain.Chance(0.5) ? 1 : -1);
        Launch(new(Math.Min(Math.Max(Movement.Position.X + dx, s.Visible.MinX + Movement.Margin), s.Visible.MaxX - Movement.Margin), s.Visible.MinY), null);
    }

    /// <summary>The nearest screen whose floor is at another height, with the place to jump from and to.</summary>
    private (double Edge, Point Landing)? OtherFloor(DesktopWorld world)
    {
        if (world.ScreenAt(Movement.Position.X, Movement.Position.Y) is not { } s) return null;
        var (min, max) = world.FloorRange(s);
        var m = Movement.Margin;
        foreach (var o in world.Screens)
        {
            if (Math.Abs(o.Visible.MinY - s.Visible.MinY) is < 2 or >= 700) continue;
            if (Math.Abs(o.Visible.MinX - max) < 2) return (max - m, new(o.Visible.MinX + m + 50, o.Visible.MinY));
            if (Math.Abs(o.Visible.MaxX - min) < 2) return (min + m, new(o.Visible.MaxX - m - 50, o.Visible.MinY));
        }
        return null;
    }

    private IReadOnlyList<Ledge> Reachable(DesktopWorld world) =>
        Movement.Support.Kind == SupportKind.Floor && world.ScreenAt(Movement.Position.X, Movement.Position.Y) is { } s
            ? [.. world.Ledges.Where(l => l.MinX >= s.Frame.MinX - 1 && l.MaxX <= s.Frame.MaxX + 1)] : [];

    private void Launch(Point p, Activity? then)
    {
        plan = new Plan.Airborne(true, then);
        Animation.Play(AnimationState.Leap, p.X < Movement.Position.X ? Facing.Left : Facing.Right);
        Movement.Leap(p); sounds.Add(Sound.Hop);
    }

    private void Arrive()
    {
        if (plan is not Plan.Travelling t) return;
        if (t.Then is { } p) Launch(p, t.Activity == Activity.Perch ? Activity.Perch : null); else Rest();
    }

    private void Follow(DesktopWorld world)
    {
        if (Movement.IsOnWindow) { HopDown(world); return; }
        double dx = cursor.X - Movement.Position.X, gap = 70 * Settings.CharacterSize;
        var (min, max) = Movement.WalkRange(world);
        var goal = Math.Min(Math.Max(cursor.X - (dx < 0 ? -1 : 1) * gap, min), max);
        if (Math.Abs(dx) > gap * 1.6 && Math.Abs(goal - Movement.Position.X) > 20) { Head(Math.Abs(dx) > 420 ? Activity.Run : Activity.Stroll, goal, null); return; }
        if (Movement.IsMoving) Movement.Stop();
        if (Animation.State != AnimationState.LookAtCursor) Animation.Play(AnimationState.LookAtCursor);
        plan = new Plan.Watching(now + 1);
    }

    // ---- Reactions ----

    private void Handle(MovementEvent e)
    {
        switch (e)
        {
            case MovementEvent.Arrived: Arrive(); break;
            case MovementEvent.LostSupport:
                // Someone closed the window we sat on.
                wasDropped = false;
                plan = new Plan.Airborne(false, null); bubble = null; Animation.Play(AnimationState.Fall);
                break;
            case MovementEvent.Landed l:
                var (voluntary, next) = plan is Plan.Airborne a ? (a.Voluntary, a.Then) : (true, null);
                if (l.Hard && !voluntary)
                {
                    plan = new Plan.Recovering(); Animation.Play(AnimationState.Land);
                    Say(wasDropped ? Moment.Dropped : Moment.Fell, urgent: true); sounds.Add(Sound.Thud);
                    return;
                }
                sounds.Add(Sound.Land);
                if (Animation.State == AnimationState.Leap) Animation.TouchDown(); else Animation.Play(AnimationState.Idle);
                if (next == Activity.Perch && Character.Supports(AnimationState.Perch))
                {
                    var (min, max) = Activity.Perch.Duration();
                    plan = new Plan.Doing(Activity.Perch, now + Brain.Random(min, max)); Animation.Play(AnimationState.Perch);
                }
                else { plan = new Plan.Resting(now + Brain.Random(0.8, 3)); Animation.Play(AnimationState.Idle); }
                break;
        }
    }

    private void UpdateRate()
    {
        var natural = (Animation.State == AnimationState.Run ? Character.Locomotion.Run : Character.Locomotion.Walk) * Settings.CharacterSize;
        Animation.LocomotionRate = Movement.IsMoving ? Math.Min(Math.Max(Movement.Speed / Math.Max(natural, 1), 0.55), 2) : 1;
    }

    private static double Length(double x, double y) => Math.Sqrt(x * x + y * y);
    private double CursorDistance => Length(cursor.X - Movement.Position.X, cursor.Y - Movement.Position.Y - Character.Height * 0.7 * Settings.CharacterSize);

    private void Look()
    {
        if (Animation.State != AnimationState.LookAtCursor) return;
        if (plan is Plan.Doing { Activity: Activity.LookAround })
        {
            // Looking around by itself: slow sweeps with pauses.
            var t = now * 0.9;
            Animation.LookToward(1.5 * Math.Sin(t), 0.55 * Math.Sin(t * 0.53));
            return;
        }
        double eye = Movement.Position.Y + Character.Height * 0.72 * Settings.CharacterSize, reach = 190 * Settings.CharacterSize;
        Animation.LookToward((cursor.X - Movement.Position.X) / reach, (cursor.Y - eye) / reach);
    }

    private void Say(Moment m, bool urgent, double chance = 1)
    {
        if (!Settings.SpeechBubbles || !Brain.Chance(chance)) return;
        if (speech.Line(m, Character.Personality, now, urgent, Brain) is { } s) bubble = (s, now + SpeechEngine.ReadingTime(s));
    }
}
