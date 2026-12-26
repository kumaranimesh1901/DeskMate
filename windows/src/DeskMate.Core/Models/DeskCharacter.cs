using System.Text.Json;

namespace DeskMate.Core;

/// <summary>Geometry and timing of one sprite sheet. Sheets have 2 pixels per unit at size 1.</summary>
public sealed record ClipInfo
{
    public string Name { get; init; } = "";
    public double Fps { get; init; }
    public bool Loop { get; init; }
    public int Width { get; init; }
    public int Height { get; init; }
    public int Columns { get; init; }
    public int Frames { get; init; }
    /// <summary>The point between the feet, from the left and from the bottom of a cell. Can lie outside it.</summary>
    public double AnchorX { get; init; }
    public double AnchorY { get; init; }

    public int Rows => (Frames + Columns - 1) / Math.Max(Columns, 1);

    /// <summary>Cell origin in sheet pixels, from the top left.</summary>
    public (int X, int Y) Cell(int index)
    {
        var i = Math.Min(Math.Max(index, 0), Math.Max(Frames - 1, 0));
        return (i % Columns * Width, i / Columns * Height);
    }

    /// <summary>Rejects numbers no real sheet has, before anything allocates memory with them.</summary>
    public bool IsSane => Width is > 0 and <= 2048 && Height is > 0 and <= 2048 && Columns is > 0 and <= 64 && Frames is > 0 and <= 512
        && Fps is >= 0 and <= 120 && Math.Abs(AnchorX) <= 2048 && Math.Abs(AnchorY) <= 2048
        && (long)Width * Columns * Height * Rows <= 64_000_000;
}

/// <summary>Speeds at which the feet do not slide, in units per second at size 1.</summary>
public sealed record Locomotion(double Walk, double Run);

public enum CharacterKind { BuiltIn, Custom }

public sealed record DeskCharacter
{
    public required string Id { get; init; }
    public string Name { get; init; } = "";
    public string Tagline { get; init; } = "";
    public CharacterKind Kind { get; init; }
    public string AccentHex { get; init; } = "808099";
    public Personality Personality { get; init; } = new();
    public Locomotion Locomotion { get; init; } = new(47, 142);
    /// <summary>Clips whose posture differs from the usual one, such as a dog that eats standing up.</summary>
    public IReadOnlyDictionary<AnimationState, Posture> Postures { get; init; } = new Dictionary<AnimationState, Posture>();
    public IReadOnlyDictionary<string, ClipInfo> Clips { get; init; } = new Dictionary<string, ClipInfo>();
    public string SheetExtension { get; init; } = "webp";
    /// <summary>Drawn height of the standing body at size 1. Used to place speech bubbles.</summary>
    public double Height { get; init; } = 118;
    /// <summary>Only for characters made from a photo.</summary>
    public Appearance? Appearance { get; init; }
    public DateTimeOffset? CreatedAt { get; init; }

    public bool Supports(AnimationState s) => Clips.ContainsKey(s.Clip());
    public Posture PostureFor(AnimationState s) => Postures.TryGetValue(s, out var p) ? p : s.DefaultPosture();
}

/// <summary>The characters that ship with DeskMate, from shared/cast.json. Clips come from each character's clips.json.</summary>
public sealed record Cast(IReadOnlyList<DeskCharacter> BuiltIn, Personality CustomPersonality, Locomotion CustomLocomotion)
{
    private static readonly Lazy<Cast> Loaded = new(() =>
    {
        using var s = typeof(Cast).Assembly.GetManifestResourceStream("cast.json")!;
        return JsonSerializer.Deserialize<Cast>(s, Json.Options)!;
    });
    public static Cast Shared => Loaded.Value;

    /// <summary>Loads the characters whose sprite sheets are present.</summary>
    public static IReadOnlyList<DeskCharacter> Load(string charactersFolder) =>
        [.. Shared.BuiltIn.Select(c => (c, clips: ReadClips(Path.Combine(charactersFolder, c.Id, "clips.json"))))
            .Where(x => x.clips?.ContainsKey("idle") == true).Select(x => x.c with { Clips = x.clips! })];

    public static IReadOnlyDictionary<string, ClipInfo>? ReadClips(string file)
    {
        try
        {
            var clips = JsonSerializer.Deserialize<Dictionary<string, ClipInfo>>(File.ReadAllBytes(file), Json.Options);
            return clips is not null && clips.Values.All(c => c.IsSane) ? clips : null;
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return null; }
    }
}
