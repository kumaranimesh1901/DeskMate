namespace DeskMate.Core;

/// <summary>Things a character can decide to do on its own.</summary>
public enum Activity { Stroll, Run, LookAround, Sit, Dance, Sleep, Work, Eat, Jump, Wave, Perch, Game, Read, Sing, Play, Float }

public enum Moment
{
    Greeting, Chat, Sleepy, Dance, Work, Eat, Poked, Dragged, Annoyed, Cursor, Favourite,
    /// <summary>The window underneath went away.</summary>
    Fell,
    /// <summary>The user let go high above the ground.</summary>
    Dropped,
}

public static class Activities
{
    public static readonly IReadOnlyList<Activity> All = Enum.GetValues<Activity>();

    /// <summary>The name both apps use. Choices are made in this order, so it must not depend on the language.</summary>
    public static string Key(this Activity a) => Json.CamelCase(a.ToString());

    public static AnimationState State(this Activity a) => a switch
    {
        Activity.Stroll => AnimationState.Walk,
        Activity.LookAround => AnimationState.LookAtCursor,
        _ => Enum.Parse<AnimationState>(a.ToString()),
    };

    /// <summary>Energy used (positive) or recovered (negative) per second.</summary>
    internal static double Effort(this Activity a) => a switch
    {
        Activity.Run => 0.020,
        Activity.Dance or Activity.Sing or Activity.Play or Activity.Float => 0.010,
        Activity.Stroll or Activity.Jump => 0.005,
        Activity.Sleep => -0.020,
        Activity.Sit or Activity.Perch or Activity.Read or Activity.Game => -0.004,
        Activity.Eat => -0.010,
        _ => 0.001,
    };

    /// <summary>How long it usually lasts, in seconds. (0, 0) ends by itself: a walk arrives, a jump lands.</summary>
    internal static (double Min, double Max) Duration(this Activity a) => a switch
    {
        Activity.Sleep => (40, 140),
        Activity.Sit or Activity.Perch => (14, 45),
        Activity.Work or Activity.Read or Activity.Game => (18, 55),
        Activity.Dance or Activity.Sing or Activity.Play or Activity.Float => (7, 18),
        Activity.Eat => (8, 16),
        Activity.LookAround => (2.5, 6),
        _ => (0, 0),
    };

    /// <summary>Goes somewhere, as opposed to being busy in one place.</summary>
    public static bool Travels(this Activity a) => a is Activity.Stroll or Activity.Run or Activity.Perch;
}

public sealed record Personality
{
    public string Summary { get; init; } = "";
    /// <summary>Relative likelihood of each activity. Missing means never.</summary>
    public IReadOnlyDictionary<Activity, double> Likes { get; init; } = new Dictionary<Activity, double>();
    /// <summary>1 is average. Higher rests longer between activities.</summary>
    public double Patience { get; init; } = 1;
    /// <summary>1 is average. Higher talks more often.</summary>
    public double Talkativeness { get; init; } = 1;
    /// <summary>Multiplies walking speed.</summary>
    public double Pace { get; init; } = 1;
    public IReadOnlyDictionary<Moment, IReadOnlyList<string>> Lines { get; init; } = new Dictionary<Moment, IReadOnlyList<string>>();
}
