namespace DeskMate.Core;

/// <summary>What the character is doing, as far as animation is concerned.</summary>
public enum AnimationState
{
    Idle, Walk, Run, Sit, Stand, Dance, Sleep, Work, Eat, Jump, Wave,
    LookAtCursor, Interact, Dragged,
    // Sitting on windows, falling when the seat disappears, complaining.
    Perch, Leap, Fall, Land, Annoyed,
    // Signature activities that only some characters have.
    Game, Read, Sing, Play, Float,
}

/// <summary>Body posture. Transitions between postures have their own clips.</summary>
public enum Posture { Standing, Sitting, Lying, Perched, Moving, Airborne }

public enum Facing { Left, Right }

public static class AnimationStates
{
    /// <summary>Sprite clip that shows this state.</summary>
    public static string Clip(this AnimationState s) => s switch
    {
        AnimationState.Stand => "idle",
        AnimationState.LookAtCursor => "look",
        AnimationState.Leap => "jump",
        _ => s.ToString().ToLowerInvariant(),
    };

    public static Posture DefaultPosture(this AnimationState s) => s switch
    {
        AnimationState.Sit or AnimationState.Work or AnimationState.Eat or AnimationState.Game or AnimationState.Read => Posture.Sitting,
        AnimationState.Perch => Posture.Perched,
        AnimationState.Sleep => Posture.Lying,
        AnimationState.Walk or AnimationState.Run => Posture.Moving,
        AnimationState.Dragged or AnimationState.Fall or AnimationState.Leap => Posture.Airborne,
        _ => Posture.Standing,
    };

    /// <summary>States that take over at once, without finishing the current transition.</summary>
    public static bool Interrupts(this AnimationState s) =>
        s is AnimationState.Dragged or AnimationState.Fall or AnimationState.Land or AnimationState.Leap;
}
