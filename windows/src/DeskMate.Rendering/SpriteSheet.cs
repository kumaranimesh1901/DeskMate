using DeskMate.Core;
using SkiaSharp;

namespace DeskMate.Rendering;

/// <summary>A decoded sprite sheet.</summary>
public sealed class SpriteSheet : IDisposable
{
    public ClipInfo Info { get; }
    public SKImage Image { get; }
    private readonly SKBitmap bitmap;

    private SpriteSheet(SKBitmap bitmap, ClipInfo info)
    {
        (this.bitmap, Info) = (bitmap, info);
        bitmap.SetImmutable();
        Image = SKImage.FromBitmap(bitmap);
    }

    public static SpriteSheet? Load(string file, ClipInfo info) => ImageFiles.Decode(file, SKAlphaType.Premul) is { } b ? Create(b, info) : null;
    public static SpriteSheet? Create(PixelImage pixels, ClipInfo info) => Create(ImageFiles.Bitmap(pixels), info);

    private static SpriteSheet? Create(SKBitmap b, ClipInfo info)
    {
        if (info.IsSane && b.Width >= info.Width * info.Columns && b.Height >= info.Height * info.Rows) return new(b, info);
        b.Dispose();
        return null;
    }

    public SKRect Cell(int frame) { var (x, y) = Info.Cell(frame); return SKRect.Create(x, y, Info.Width, Info.Height); }

    /// <summary>Whether a point of a frame, in sheet pixels from the top left of its cell, shows the body.</summary>
    public bool IsOpaque(int frame, int x, int y)
    {
        if (x < 0 || y < 0 || x >= Info.Width || y >= Info.Height) return false;
        var (cx, cy) = Info.Cell(frame);
        return bitmap.GetPixelSpan()[(cy + y) * bitmap.RowBytes + (cx + x) * 4 + 3] > 40;
    }

    /// <summary>Copies one frame as premultiplied BGRA, for the control panel.</summary>
    public byte[] FramePixels(int frame)
    {
        var (cx, cy) = Info.Cell(frame);
        var pixels = new byte[Info.Width * Info.Height * 4];
        var all = bitmap.GetPixelSpan();
        for (var y = 0; y < Info.Height; y++) all.Slice((cy + y) * bitmap.RowBytes + cx * 4, Info.Width * 4).CopyTo(pixels.AsSpan(y * Info.Width * 4));
        return pixels;
    }

    public void Dispose() { Image.Dispose(); bitmap.Dispose(); }
}

/// <summary>Keeps the few most recently used sheets of one character in memory. All of them together would take over 100 MB.</summary>
public sealed class SpriteSheetCache(string folder, DeskCharacter character, int limit = 5) : IDisposable
{
    private readonly LinkedList<(string Name, SpriteSheet? Sheet)> sheets = new();

    public SpriteSheet? Get(string clip)
    {
        for (var n = sheets.First; n is not null; n = n.Next)
        {
            if (n.Value.Name != clip) continue;
            if (n != sheets.First) { sheets.Remove(n); sheets.AddFirst(n); }
            return n.Value.Sheet;
        }
        // A sheet that cannot be read is remembered too, or it would be tried again on every frame.
        var sheet = character.Clips.TryGetValue(clip, out var info) ? SpriteSheet.Load(Path.Combine(folder, $"{clip}.{character.SheetExtension}"), info) : null;
        sheets.AddFirst((clip, sheet));
        if (sheets.Count > limit) { sheets.Last!.Value.Sheet?.Dispose(); sheets.RemoveLast(); }
        return sheet;
    }

    public void Dispose() { foreach (var s in sheets) s.Sheet?.Dispose(); sheets.Clear(); }
}
