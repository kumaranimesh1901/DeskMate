namespace DeskMate.Core;

/// <summary>
/// Small deterministic generator (SplitMix64). Draws numbers exactly as the Swift standard library does with the same
/// seed, so that both apps can be compared step by step.
/// </summary>
public sealed class SeededGenerator(ulong seed)
{
    private ulong s = seed == 0 ? 0x9E3779B97F4A7C15 : seed;

    public ulong Next()
    {
        unchecked
        {
            s += 0x9E3779B97F4A7C15;
            var z = s;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EB;
            return z ^ (z >> 31);
        }
    }

    /// <summary>Uniform below the bound, without bias (Lemire's method).</summary>
    public ulong Next(ulong bound)
    {
        var high = Math.BigMul(Next(), bound, out var low);
        if (low < bound)
        {
            var t = unchecked(0 - bound) % bound;
            while (low < t) high = Math.BigMul(Next(), bound, out low);
        }
        return high;
    }

    /// <summary>Uniform from min to max, both included.</summary>
    public double Next(double min, double max)
    {
        const ulong steps = 1UL << 53;
        var r = Next(steps + 1);
        return r == steps ? max : (max - min) * (r * (1.0 / steps)) + min;
    }
}
