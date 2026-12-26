using DeskMate.Core;
using DeskMate.Rendering;
using SkiaSharp;

namespace DeskMate.Core.Tests;

public class RenderingTests
{
    private static (CharacterScene Scene, Companion Companion) Stage(string id, double size, double scale)
    {
        var c = Fixtures.Character(id);
        var s = new CharacterScene("DejaVu Sans") { Sheets = new(Path.Combine(Fixtures.Resources, "Characters", id), c) };
        s.Configure(c, size, scale);
        return (s, Fixtures.Companion(c, settings: new() { CharacterSize = size }));
    }

    private static SKBitmap Picture(CharacterScene s)
    {
        var (w, h) = s.PixelSize; var b = new SKBitmap(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul));
        using var c = new SKCanvas(b); s.Draw(c); return b;
    }

    [Fact]
    public void EverySheetOfEveryCharacterDecodes()
    {
        Parallel.ForEach(Fixtures.Characters, c =>
        {
            using var cache = new SpriteSheetCache(Path.Combine(Fixtures.Resources, "Characters", c.Id), c, 2);
            foreach (var clip in c.Clips.Keys) Assert.True(cache.Get(clip) is not null, $"{c.Id} {clip}");
        });
    }

    [Theory, InlineData(1, 1), InlineData(1.5, 1.25), InlineData(2, 2)]
    public void TheBodyIsWhereClicksAreAccepted(double size, double scale)
    {
        var (s, c) = Stage("mika", size, scale); using var _ = s;
        // No shadow and bubble in this comparison: only the body takes clicks.
        s.Update(c.Run(3) with { Bubble = null, IsGrounded = false }, 1, null, false);
        using var b = Picture(s);
        int both = 0, either = 0;
        for (var y = 0; y < b.Height; y += 3)
            for (var x = 0; x < b.Width; x += 3)
            {
                bool drawn = b.GetPixel(x, y).Alpha > 60, hit = s.IsBody((x + 0.5) / scale - s.Feet.X, (b.Height - y - 0.5) / scale - s.Feet.Y);
                if (drawn && hit) both++; if (drawn || hit) either++;
            }
        Assert.True(both > 200 && both > either * 0.95, $"{both} of {either}");
        Assert.True(b.GetPixel(0, 0).Alpha == 0 && b.GetPixel(b.Width - 1, b.Height - 1).Alpha == 0);
    }

    [Fact]
    public void NothingIsDrawnAgainWhenNothingChanged()
    {
        var (s, c) = Stage("kai", 1, 1); using var _ = s;
        var o = c.Run(10) with { Bubble = null };
        Assert.True(s.Update(o, 1, null, false)); Assert.False(s.Update(o, 1 / 60.0, null, false));
        Assert.True(s.Update(o with { Frame = o.Frame with { Index = o.Frame.Index == 0 ? 1 : 0 } }, 1 / 60.0, null, false));
    }

    [Fact]
    public void TheBubbleStaysInsideTheWindowAtBothScreenEdges()
    {
        var (s, c) = Stage("luna", 0.6, 1); using var _ = s;
        var o = c.Run(3) with { Bubble = "Hey! What are you working on? That looks interesting!" };
        foreach (var x in new[] { 34.0, 700, 1478 })
        {
            s.Update(o with { Position = new(x, 70) }, 0.5, (0, 1512), false); s.Update(o with { Position = new(x, 70) }, 0.5, (0, 1512), false);
            using var b = Picture(s);
            for (var y = 0; y < b.Height; y++) Assert.True(b.GetPixel(0, y).Alpha == 0 && b.GetPixel(b.Width - 1, y).Alpha == 0);
        }
    }
}
