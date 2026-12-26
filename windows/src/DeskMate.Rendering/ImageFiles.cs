using DeskMate.Core;
using SkiaSharp;

namespace DeskMate.Rendering;

/// <summary>Reads and writes image files. Everything is checked before it is decoded.</summary>
public static class ImageFiles
{
    private const long MaximumFile = 40 * 1024 * 1024, MaximumPixels = 64_000_000;

    /// <summary>Decodes a sprite sheet.</summary>
    public static SKBitmap? Decode(string file, SKAlphaType alpha)
    {
        try
        {
            if (new FileInfo(file) is not { Exists: true, Length: > 0 and < MaximumFile }) return null;
            using var data = SKData.CreateCopy(File.ReadAllBytes(file));
            using var codec = SKCodec.Create(data);
            if (codec is null || (long)codec.Info.Width * codec.Info.Height > MaximumPixels) return null;
            return Decode(codec, new(codec.Info.Width, codec.Info.Height), alpha);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    private static SKBitmap? Decode(SKCodec codec, SKSizeI size, SKAlphaType alpha)
    {
        // Straight pixels are read in the order of PixelImage, others in the order Windows draws.
        var type = alpha == SKAlphaType.Unpremul ? SKColorType.Rgba8888 : SKColorType.Bgra8888;
        var bitmap = new SKBitmap();
        if (bitmap.TryAllocPixels(new SKImageInfo(size.Width, size.Height, type, alpha, SKColorSpace.CreateSrgb()))
            && codec.GetPixels(bitmap.Info, bitmap.GetPixels()) == SKCodecResult.Success) return bitmap;
        bitmap.Dispose();
        return null;
    }

    public static PixelImage Pixels(SKBitmap b)
    {
        using var straight = new SKBitmap(new SKImageInfo(b.Width, b.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        using (var p = b.PeekPixels()) p.ReadPixels(straight.Info, straight.GetPixels(), straight.RowBytes);
        return new(b.Width, b.Height, straight.GetPixelSpan().ToArray());
    }

    /// <summary>The pixels as Windows' own picture classes want them.</summary>
    public static byte[] Bgra(SKBitmap b)
    {
        using var straight = new SKBitmap(new SKImageInfo(b.Width, b.Height, SKColorType.Bgra8888, SKAlphaType.Premul));
        using (var p = b.PeekPixels()) p.ReadPixels(straight.Info, straight.GetPixels(), straight.RowBytes);
        return straight.GetPixelSpan().ToArray();
    }

    public static unsafe SKBitmap Bitmap(PixelImage p)
    {
        var b = new SKBitmap(new SKImageInfo(p.Width, p.Height, SKColorType.Bgra8888, SKAlphaType.Premul));
        fixed (byte* data = p.Data)
        {
            using var straight = new SKPixmap(new SKImageInfo(p.Width, p.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul), (nint)data);
            straight.ReadPixels(b.Info, b.GetPixels(), b.RowBytes);
        }
        return b;
    }

    /// <summary>
    /// Prepares a photo for reading: checks size and real format, turns it upright, shrinks it to at most 1024 pixels
    /// and encodes it again. The copy has no location or camera data, and it is the only version used from here on.
    /// </summary>
    public static (SKBitmap Image, byte[] Jpeg) LoadPhoto(string file)
    {
        byte[] bytes;
        try
        {
            if (new FileInfo(file).Length > MaximumFile) throw GenerationException.TooLarge();
            bytes = File.ReadAllBytes(file);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { throw GenerationException.Unreadable(); }
        return LoadPhoto(bytes);
    }

    public static (SKBitmap Image, byte[] Jpeg) LoadPhoto(byte[] bytes)
    {
        using var data = SKData.CreateCopy(bytes);
        using var codec = SKCodec.Create(data);
        // The format comes from the content. A renamed file of another type is refused.
        if (codec is null || codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png or SKEncodedImageFormat.Webp)) throw GenerationException.Unreadable();
        const int target = 1024;
        // JPEG files can be decoded at a fraction of their size, which keeps huge photos cheap.
        var full = new SKSizeI(codec.Info.Width, codec.Info.Height);
        var size = codec.EncodedFormat == SKEncodedImageFormat.Jpeg ? codec.GetScaledDimensions(Math.Min(1f, (float)target / Math.Max(full.Width, full.Height))) : full;
        if (Math.Min(full.Width, full.Height) < 32) throw GenerationException.Unreadable();
        if ((long)size.Width * size.Height > MaximumPixels) throw GenerationException.TooLarge();
        using var raw = Decode(codec, size, SKAlphaType.Premul) ?? throw GenerationException.Unreadable();

        var turned = codec.EncodedOrigin >= SKEncodedOrigin.LeftTop;
        int w = turned ? raw.Height : raw.Width, h = turned ? raw.Width : raw.Height;
        var k = Math.Min(1f, (float)target / Math.Max(w, h));
        var image = new SKBitmap(new SKImageInfo(Math.Max(1, (int)(w * k)), Math.Max(1, (int)(h * k)), SKColorType.Bgra8888, SKAlphaType.Premul));
        using (var canvas = new SKCanvas(image))
        using (var source = SKImage.FromBitmap(raw))
        {
            canvas.Clear(SKColors.White);
            canvas.Scale(k);
            canvas.Concat(Upright(codec.EncodedOrigin, w, h));
            canvas.DrawImage(source, 0, 0, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        }
        using var pixels = image.PeekPixels();
        using var jpeg = pixels.Encode(SKEncodedImageFormat.Jpeg, 88) ?? throw GenerationException.Unreadable();
        return (image, jpeg.ToArray());
    }

    private static SKMatrix Upright(SKEncodedOrigin o, float w, float h) => o switch
    {
        SKEncodedOrigin.TopRight => new(-1, 0, w, 0, 1, 0, 0, 0, 1),
        SKEncodedOrigin.BottomRight => new(-1, 0, w, 0, -1, h, 0, 0, 1),
        SKEncodedOrigin.BottomLeft => new(1, 0, 0, 0, -1, h, 0, 0, 1),
        SKEncodedOrigin.LeftTop => new(0, 1, 0, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightTop => new(0, -1, w, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightBottom => new(0, -1, w, -1, 0, h, 0, 0, 1),
        SKEncodedOrigin.LeftBottom => new(0, 1, 0, -1, 0, h, 0, 0, 1),
        _ => SKMatrix.Identity,
    };

    /// <summary>Decodes a downloaded portrait and encodes it again, so that only pixels reach the disk.</summary>
    public static byte[]? CleanPortrait(byte[] downloaded)
    {
        using var data = SKData.CreateCopy(downloaded);
        using var codec = SKCodec.Create(data);
        if (codec is null || codec.EncodedFormat is not (SKEncodedImageFormat.Png or SKEncodedImageFormat.Webp or SKEncodedImageFormat.Jpeg) || (long)codec.Info.Width * codec.Info.Height > 16_000_000) return null;
        using var bitmap = Decode(codec, new(codec.Info.Width, codec.Info.Height), SKAlphaType.Premul);
        using var pixels = bitmap?.PeekPixels();
        using var png = pixels?.Encode(SKEncodedImageFormat.Png, 100);
        return png?.ToArray();
    }
}

/// <summary>Writes WebP with transparency, about a tenth of the size of PNG.</summary>
public sealed class WebpSheetWriter : ISheetWriter
{
    public string Extension => "webp";

    public unsafe void Write(PixelImage image, string file)
    {
        fixed (byte* data = image.Data)
        {
            using var pixels = new SKPixmap(new SKImageInfo(image.Width, image.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul), (nint)data);
            using var webp = pixels.Encode(SKEncodedImageFormat.Webp, 90) ?? throw GenerationException.CannotWrite("a sprite sheet could not be encoded");
            File.WriteAllBytes(file, webp.ToArray());
        }
    }
}

/// <summary>Reads the wardrobe layers shipped inside the app.</summary>
public sealed class BundledWardrobe(string root) : IWardrobe
{
    private readonly Lazy<Dictionary<string, IReadOnlyDictionary<string, ClipInfo>>> infos = new(() => Directory.Exists(root)
        ? Directory.EnumerateDirectories(root).Select(f => (Name: Path.GetFileName(f), Clips: Cast.ReadClips(Path.Combine(f, "clips.json")))).Where(x => x.Clips is not null).ToDictionary(x => x.Name, x => x.Clips!) : []);

    public IReadOnlyList<string> ClipNames => infos.Value.TryGetValue("base", out var b) ? [.. b.Keys.Order(StringComparer.Ordinal)] : [];

    public ClipInfo Info(string folder, string clip) =>
        infos.Value.TryGetValue(folder, out var f) && f.TryGetValue(clip, out var i) ? i : throw GenerationException.MissingAsset($"{folder}/{clip}");

    public PixelImage Image(string folder, string file)
    {
        using var b = ImageFiles.Decode(Path.Combine(root, folder, file + ".webp"), SKAlphaType.Unpremul) ?? throw GenerationException.MissingAsset($"{folder}/{file}.webp");
        return new(b.Width, b.Height, b.GetPixelSpan().ToArray());
    }
}
