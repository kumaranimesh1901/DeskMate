using System.Reflection;
using DeskMate.Core;

namespace DeskMate.Core.Tests;

internal static class Fixtures
{
    public static readonly string Repo = typeof(Fixtures).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().First(a => a.Key == "RepoRoot").Value!;
    public static readonly string Shared = Path.Combine(Repo, "shared");
    public static readonly string Resources = Path.Combine(Repo, "app", "Resources");

    /// <summary>The real characters with their real clips.</summary>
    public static readonly IReadOnlyList<DeskCharacter> Characters = Cast.Load(Path.Combine(Resources, "Characters"));
    public static DeskCharacter Character(string id) => Characters.First(c => c.Id == id);

    private static ClipInfo Clip(string n, int frames, double fps, bool loop) =>
        new() { Name = n, Fps = fps, Loop = loop, Width = 200, Height = 260, Columns = 8, Frames = frames, AnchorX = 100, AnchorY = 10 };

    /// <summary>Same timing as the rendered human clips.</summary>
    public static readonly IReadOnlyDictionary<string, ClipInfo> Clips = new[]
    {
        Clip("idle", 30, 12, true), Clip("look", 27, 0, false), Clip("turn", 5, 20, false), Clip("walk", 16, 20, true), Clip("run", 12, 22, true),
        Clip("sit_down", 9, 16, false), Clip("sit", 20, 10, true), Clip("perch", 20, 12, true), Clip("lie_down", 9, 14, false), Clip("sleep", 16, 6, true),
        Clip("dance", 32, 16, true), Clip("work", 16, 12, true), Clip("eat", 20, 10, true), Clip("jump", 13, 18, false), Clip("wave", 20, 15, false),
        Clip("interact", 14, 14, false), Clip("dragged", 14, 14, true), Clip("fall", 8, 14, true), Clip("land", 24, 13, false), Clip("annoyed", 18, 12, true),
    }.ToDictionary(c => c.Name);

    public static DeskCharacter Kai => Cast.Shared.BuiltIn[0] with { Clips = Clips };
    public static readonly Screen Main = new(1, new(0, 0, 1512, 982), new(0, 70, 1512, 874));
    public static readonly DesktopWorld World = new([Main]);

    public static Companion Companion(DeskCharacter? c = null, ulong seed = 7, AppSettings? settings = null) =>
        new(c ?? Kai, settings ?? new(), new(700, 70), seed) { Hour = () => 14 };

    public static Companion.Output Run(this Companion c, double seconds, DesktopWorld? world = null, Action<Companion.Output>? each = null)
    {
        var o = c.Tick(0, world ?? World);
        for (var i = 0; i < (int)(seconds * 60); i++) { o = c.Tick(1 / 60.0, world ?? World); each?.Invoke(o); }
        return o;
    }
}
