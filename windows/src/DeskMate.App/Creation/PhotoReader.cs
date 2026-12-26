using System.Runtime.InteropServices.WindowsRuntime;
using DeskMate.Core;
using DeskMate.Rendering;
using SkiaSharp;
using Windows.Graphics.Imaging;
using Windows.Media.FaceAnalysis;

namespace DeskMate.App.Creation;

/// <summary>A photo prepared for analysis: upright, at most 1024 pixels, without its metadata.</summary>
internal sealed record PreparedPhoto(SKBitmap Image, byte[] Jpeg)
{
    public static PreparedPhoto Load(string file) { var (image, jpeg) = ImageFiles.LoadPhoto(file); return new(image, jpeg); }

    /// <summary>Finds the face with Windows' own detector, then reads the colours. Nothing leaves the PC.</summary>
    public async Task<PhotoReading> ReadOnThisPc()
    {
        var pixels = ImageFiles.Pixels(Image);
        Rect? face;
        try { face = await FindFace(pixels).ConfigureAwait(false); }
        catch (Exception e) when (e is not GenerationException)
        {
            // Some editions, such as Windows N and Server, come without the detector.
            var guess = new Rect(pixels.Width * 0.35, pixels.Height * 0.18, pixels.Width * 0.3, pixels.Width * 0.3);
            var r = Read(pixels, guess);
            return r with { Notes = ["This edition of Windows cannot find faces, so DeskMate assumed one in the upper middle of the photo. Check the colours below.", .. r.Notes] };
        }
        return Read(pixels, face ?? throw GenerationException.NoFace());
    }

    private static PhotoReading Read(PixelImage pixels, Rect face) => AppearanceReader.Read(pixels, new(face, BackgroundMask.Estimate(pixels, face)));

    internal static async Task<Rect?> FindFace(PixelImage p)
    {
        if (!FaceDetector.IsSupported) throw new NotSupportedException();
        var gray = new byte[p.Width * p.Height];
        for (var i = 0; i < gray.Length; i++) gray[i] = (byte)((p.Data[i * 4] * 299 + p.Data[i * 4 + 1] * 587 + p.Data[i * 4 + 2] * 114) / 1000);
        using var picture = SoftwareBitmap.CreateCopyFromBuffer(gray.AsBuffer(), BitmapPixelFormat.Gray8, p.Width, p.Height);
        var detector = await FaceDetector.CreateAsync();
        var faces = await detector.DetectFacesAsync(picture);
        if (faces.Count == 0) return null;
        var b = faces.MaxBy(f => f.FaceBox.Width)!.FaceBox;
        return new(b.X, b.Y, b.Width, b.Height);
    }
}
