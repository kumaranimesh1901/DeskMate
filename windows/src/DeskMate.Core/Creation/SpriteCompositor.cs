namespace DeskMate.Core;

/// <summary>One rendered layer of one clip.</summary>
/// <param name="Mask">How much of each recolourable region covers a pixel, in the R, G and B channels.</param>
public sealed record LayerSheet(ClipInfo Info, PixelImage Color, PixelImage? Mask, IReadOnlyList<Rgb> Tints);

/// <summary>Which wardrobe layers make up a look, back to front.</summary>
/// <param name="Suffix">"" or ".back"</param>
public sealed record WardrobeLayer(string Folder, string Suffix, bool HasMask, IReadOnlyList<Rgb> Tints)
{
    public static IReadOnlyList<WardrobeLayer> For(Appearance a)
    {
        var layers = new List<WardrobeLayer>();
        var hair = "hair-" + Json.CamelCase(a.HairStyle.ToString());
        if (a.HairStyle.HasBackLayer()) layers.Add(new(hair, ".back", false, [a.Hair]));
        layers.Add(new("base", "", true, [a.Skin, a.Shoes, a.Hair]));
        layers.Add(new("outfit-" + Json.CamelCase(a.Outfit.ToString()), "", true, [a.Top, a.Bottom, a.Accent]));
        if (a.Beard) layers.Add(new("beard", "", false, [a.Hair]));
        if (a.HairStyle != HairStyle.Bald) layers.Add(new(hair, "", false, [a.Hair]));
        if (a.Glasses) layers.Add(new("glasses", "", false, []));
        return layers;
    }
}

public static class SpriteCompositor
{
    /// <summary>Region materials were rendered in this grey (#CCCCCC).</summary>
    private const float Neutral = 0.8f;
    private static readonly float[] ToLinear = [.. Enumerable.Range(0, 256).Select(i => MathF.Pow(i / 255f, 2.2f))];

    /// <summary>Tints and stacks layers of one clip. All layers share frame count and timing, only their crops differ.</summary>
    public static (ClipInfo Info, PixelImage Image)? Compose(IReadOnlyList<LayerSheet> layers)
    {
        if (layers.Count == 0 || layers[0].Info is not { } first || layers.Any(l => l.Info.Frames != first.Frames || l.Info.Columns != first.Columns
            || l.Color.Width < l.Info.Width * l.Info.Columns || l.Color.Height < l.Info.Height * l.Info.Rows || (l.Mask is { } m && (m.Width != l.Color.Width || m.Height != l.Color.Height)))) return null;
        static int Round(double v) => (int)Math.Round(v, MidpointRounding.AwayFromZero);
        // Smallest cell that holds every layer, measured from the shared anchor.
        int left = layers.Max(l => Round(l.Info.AnchorX)), right = layers.Max(l => l.Info.Width - Round(l.Info.AnchorX));
        int below = layers.Max(l => Round(l.Info.AnchorY)), above = layers.Max(l => l.Info.Height - Round(l.Info.AnchorY));
        var info = first with { Width = left + right, Height = above + below, AnchorX = left, AnchorY = below };
        if (!info.IsSane) return null;
        int width = info.Width * info.Columns;
        var image = new PixelImage(width, info.Height * info.Rows);
        foreach (var l in layers) Draw(l, info, image.Data, width, left - Round(l.Info.AnchorX), above - (l.Info.Height - Round(l.Info.AnchorY)));
        return (info, image);
    }

    private static void Draw(LayerSheet l, ClipInfo target, byte[] dst, int width, int dx, int dy)
    {
        var i = l.Info;
        byte[] src = l.Color.Data;
        var msk = l.Mask?.Data;
        var t = l.Tints.Select(c => (R: (float)c.R / Neutral, G: (float)c.G / Neutral, B: (float)c.B / Neutral)).ToArray();
        for (var f = 0; f < i.Frames; f++)
        {
            var (sx, sy) = i.Cell(f);
            var (cx, cy) = target.Cell(f);
            for (var y = 0; y < i.Height; y++)
            {
                int s = ((sy + y) * l.Color.Width + sx) * 4, d = ((cy + dy + y) * width + cx + dx) * 4;
                for (var x = 0; x < i.Width; x++, s += 4, d += 4)
                {
                    var a = src[s + 3];
                    if (a == 0) continue;
                    float r = src[s], g = src[s + 1], b = src[s + 2];
                    if (msk is not null && t.Length == 3)
                    {
                        float w0 = ToLinear[msk[s]], w1 = ToLinear[msk[s + 1]], w2 = ToLinear[msk[s + 2]], sum = w0 + w1 + w2;
                        if (sum > 0.6f) { w0 /= sum; w1 /= sum; w2 /= sum; }        // edges between two regions
                        var rest = Math.Max(1 - (w0 + w1 + w2), 0);
                        r *= rest + w0 * t[0].R + w1 * t[1].R + w2 * t[2].R;
                        g *= rest + w0 * t[0].G + w1 * t[1].G + w2 * t[2].G;
                        b *= rest + w0 * t[0].B + w1 * t[1].B + w2 * t[2].B;
                    }
                    else if (t.Length > 0) { r *= t[0].R; g *= t[0].G; b *= t[0].B; }
                    // Source over destination, straight alpha.
                    float sa = a / 255f, da = dst[d + 3] / 255f, oa = sa + da * (1 - sa), k = da * (1 - sa);
                    dst[d] = (byte)Math.Min((r * sa + dst[d] * k) / oa + 0.5f, 255);
                    dst[d + 1] = (byte)Math.Min((g * sa + dst[d + 1] * k) / oa + 0.5f, 255);
                    dst[d + 2] = (byte)Math.Min((b * sa + dst[d + 2] * k) / oa + 0.5f, 255);
                    dst[d + 3] = (byte)Math.Min(oa * 255 + 0.5f, 255);
                }
            }
        }
    }
}

/// <summary>Reads wardrobe files.</summary>
public interface IWardrobe
{
    IReadOnlyList<string> ClipNames { get; }
    ClipInfo Info(string folder, string clip);
    PixelImage Image(string folder, string file);
}

/// <summary>Writes finished sheets.</summary>
public interface ISheetWriter
{
    string Extension { get; }
    void Write(PixelImage image, string file);
}

/// <summary>Dresses the shared animated body in a person's look and writes one sprite sheet per clip.</summary>
public sealed class AnimationAssetService(IWardrobe source, ISheetWriter writer)
{
    public string Extension => writer.Extension;

    public (ClipInfo Info, PixelImage Image) ComposeClip(string clip, Appearance a) =>
        SpriteCompositor.Compose([.. WardrobeLayer.For(a).Select(l => new LayerSheet(source.Info(l.Folder, clip), source.Image(l.Folder, clip + l.Suffix),
            l.HasMask ? source.Image(l.Folder, clip + ".mask") : null, l.Tints))]) ?? throw GenerationException.MissingAsset(clip);

    /// <summary>Builds every clip. A clip that fails stops the whole job, so a character is never saved half finished.</summary>
    public async Task<IReadOnlyDictionary<string, ClipInfo>> Build(Appearance a, string folder, Action<double> progress, CancellationToken stop)
    {
        var names = source.ClipNames;
        if (names.Count == 0) throw GenerationException.MissingAsset("wardrobe");
        var clips = new Dictionary<string, ClipInfo>();
        // A few at a time keeps memory low and leaves the computer usable.
        var options = new ParallelOptions { MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount / 2, 1, 4), CancellationToken = stop };
        await Parallel.ForEachAsync(names, options, (n, _) =>
        {
            var (info, image) = ComposeClip(n, a);
            writer.Write(image, Path.Combine(folder, $"{n}.{writer.Extension}"));
            lock (clips) { clips[n] = info; progress((double)clips.Count / names.Count); }
            return ValueTask.CompletedTask;
        }).ConfigureAwait(false);
        return clips;
    }
}
