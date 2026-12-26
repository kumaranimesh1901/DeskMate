namespace DeskMate.Core;

/// <summary>Decides what to do next. Each character has its own seed, energy and memory, so no two act alike.</summary>
public sealed class BehaviourEngine(Personality personality, ulong seed)
{
    public readonly record struct Context(int Hour, bool CanPerch, IReadOnlySet<Activity> Available, double Movement = 1, double Animation = 1);
    public readonly record struct Choice(Activity Activity, double Duration);

    private static readonly double[] Repetition = [0.08, 0.35, 0.6, 0.8];
    private readonly SeededGenerator rng = new(seed);
    private readonly List<Activity> recent = [];

    public double Energy { get; private set; } = 0.8;

    public double Random(double min, double max) => rng.Next(min, max);
    public bool Chance(double p) => Random(0, 1) < p;
    public T? Pick<T>(IReadOnlyList<T> a) where T : class => a.Count == 0 ? null : a[(int)rng.Next((ulong)a.Count)];

    /// <summary>Pause before the next activity. Skewed: mostly short pauses, now and then a long one.</summary>
    public double Pause(AppSettings settings)
    {
        var skew = -Math.Log(1 - Random(0, 0.95));          // exponential, mean about 0.85
        return settings.IdleDuration * personality.Patience * (0.35 + 0.75 * skew) / Math.Max(settings.ActivityFrequency, 0.1);
    }

    public void Spend(Activity? a, double dt) => Energy = Math.Min(Math.Max(Energy - (a?.Effort() ?? -0.002) * dt, 0), 1);

    /// <summary>Current likelihoods.</summary>
    public IReadOnlyDictionary<Activity, double> Weights(Context c)
    {
        var result = new Dictionary<Activity, double>();
        foreach (var (a, like) in personality.Likes)
        {
            if (like <= 0 || !c.Available.Contains(a) || (a == Activity.Perch && !c.CanPerch)) continue;
            double w = like, effort = a.Effort();
            // Tired characters rest, rested characters move.
            if (effort > 0.003) w *= 0.15 + 1.35 * Energy;
            if (effort < -0.002) w *= 0.5 + 1.2 * (1 - Energy);
            if (a == Activity.Sleep)
            {
                w *= Energy < 0.3 ? 2.5 : Energy > 0.75 ? 0.25 : 1;
                if (c.Hour is >= 23 or < 6) w *= 2;
            }
            // Avoid loops: the last few activities are less attractive.
            for (var i = 0; i < Math.Min(recent.Count, 4); i++) if (recent[^(i + 1)] == a) w *= Repetition[i];
            if (recent.Count > 0) w *= FollowUp(recent[^1], a);
            // What the person asked for in the settings.
            if (a.Travels()) w *= c.Movement;
            else if (a is Activity.Dance or Activity.Jump or Activity.Wave or Activity.Sing or Activity.Play or Activity.Float) w *= c.Animation;
            result[a] = w;
        }
        return result;
    }

    /// <summary>What tends to come after what: walk, stop, look around, sit, rest, get up, dance.</summary>
    private static double FollowUp(Activity last, Activity next) => (last, next) switch
    {
        (Activity.Stroll or Activity.Run, Activity.LookAround) => 2.5,
        (Activity.Stroll or Activity.Run or Activity.LookAround, Activity.Sit) or (Activity.LookAround, Activity.Stroll) => 1.7,
        (Activity.Sit or Activity.Read or Activity.Eat, Activity.Sleep) => 1.8,
        (Activity.Sleep, Activity.Stroll or Activity.Eat) or (Activity.Sit, Activity.Stroll or Activity.Dance) or (Activity.Work, Activity.Eat or Activity.Dance) => 1.8,
        (Activity.Dance, Activity.Sit or Activity.Eat) or (Activity.Play, Activity.Sleep) or (Activity.Jump, Activity.Dance) => 1.6,
        (Activity.Sleep, Activity.Sit or Activity.Work) => 0.4,
        _ => 1,
    };

    public Choice? Choose(Context c)
    {
        var w = Weights(c).OrderBy(p => p.Key.Key(), StringComparer.Ordinal).ToList();
        double total = 0;
        foreach (var p in w) total += p.Value;
        if (total <= 0) return null;
        var t = Random(0, total);
        foreach (var (a, v) in w) { t -= v; if (t <= 0) return Note(a); }
        return Note(w[^1].Key);
    }

    /// <summary>Records an activity, whoever asked for it, and draws its duration.</summary>
    public Choice Note(Activity a)
    {
        recent.Add(a);
        if (recent.Count > 8) recent.RemoveAt(0);
        var (min, max) = a.Duration();
        return new(a, Random(min, max));
    }
}

/// <summary>Rations speech so that bubbles stay occasional.</summary>
public sealed class SpeechEngine
{
    private double readyAt = 12;
    private string? lastLine;

    /// <summary>Lines for urgent moments (being poked, falling) skip the long wait but never overlap.</summary>
    public string? Line(Moment m, Personality p, double now, bool urgent, BehaviourEngine brain)
    {
        if (!p.Lines.TryGetValue(m, out var pool) || pool.Count == 0 || (!urgent && now < readyAt)) return null;
        var fresh = pool.Where(l => l != lastLine).ToList();
        if (brain.Pick(fresh.Count == 0 ? pool : fresh) is not { } s) return null;
        lastLine = s;
        readyAt = now + brain.Random(50, 140) / Math.Max(p.Talkativeness, 0.1);
        return s;
    }

    public static double ReadingTime(string s) => Math.Min(1.8 + s.Length * 0.065, 6);
}
