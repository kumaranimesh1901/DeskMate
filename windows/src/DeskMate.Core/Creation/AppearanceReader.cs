namespace DeskMate.Core;

public enum ReadingSource { OnDevice, Claude }

/// <summary>What a photo tells us, and what it does not.</summary>
/// <param name="Notes">Plain sentences for the person: guesses, missing parts, fallbacks.</param>
public sealed record PhotoReading(Appearance Appearance, ReadingSource Source, IReadOnlyList<string> Notes);

/// <param name="Face">Face box in pixels, origin at the top left, from the eyebrows to the chin.</param>
/// <param name="PersonMask">One byte per pixel, above 127 where the person is. Null when it is not known.</param>
public sealed record PhotoLandmarks(Rect Face, byte[]? PersonMask);

/// <summary>Reads colours and hair length from the pixels around a face. Runs on this PC, nothing is uploaded.</summary>
public static class AppearanceReader
{
    public static PhotoReading Read(PixelImage image, PhotoLandmarks marks)
    {
        var f = marks.Face;
        var notes = new List<string>();
        var mask = marks.PersonMask is { } pm && pm.Length == image.Width * image.Height ? pm : null;
        var none = Appearance.Placeholder;

        // Samples a box given in face units: (0,0) is the top left of the face, (1,1) the chin line.
        (List<Rgb> Colors, double Coverage) Samples(double ax, double bx, double ay, double by, Func<Rgb, bool>? keep = null)
        {
            int x0 = (int)(f.X + ax * f.Width), x1 = Math.Max((int)(f.X + bx * f.Width), x0), y0 = (int)(f.Y + ay * f.Height), y1 = Math.Max((int)(f.Y + by * f.Height), y0);
            var step = Math.Max(1, (int)Math.Sqrt((double)(x1 - x0 + 1) * (y1 - y0 + 1) / 4000));
            var found = new List<Rgb>();
            var seen = 0;
            for (var y = y0; y <= y1; y += step)
            {
                if (y < 0 || y >= image.Height) continue;
                for (var x = x0; x <= x1; x += step)
                {
                    if (x < 0 || x >= image.Width) continue;
                    seen++;
                    if (mask is not null && mask[y * image.Width + x] < 128) continue;
                    var c = image.Color(x, y);
                    if (keep?.Invoke(c) ?? true) found.Add(c);
                }
            }
            return (found, seen == 0 ? 0 : (double)found.Count / seen);
        }

        // Skin: cheeks and nose bridge. The median ignores shine and shadow.
        var skin = Median([.. Samples(0.18, 0.38, 0.50, 0.68).Colors, .. Samples(0.62, 0.82, 0.50, 0.68).Colors]) ?? none.Skin;

        // Hair: above and beside the forehead, unlike skin.
        bool NotSkin(Rgb c) => c.Distance(skin) > 0.13;
        var crown = Samples(0.10, 0.90, -0.50, -0.12, NotSkin);
        List<Rgb> temples = [.. Samples(-0.16, -0.02, -0.10, 0.30, NotSkin).Colors, .. Samples(1.02, 1.16, -0.10, 0.30, NotSkin).Colors];
        var hair = Dominant([.. crown.Colors, .. temples]) ?? new Rgb(0.2, 0.15, 0.13);
        var style = HairStyle.Short;
        if (mask is null) notes.Add("I could not separate the person from the background, so the colours may be off.");
        if (crown.Coverage < 0.12)
        {
            style = HairStyle.Buzz; hair = Dominant(crown.Colors) ?? new Rgb(skin.R * 0.45, skin.G * 0.42, skin.B * 0.42);
        }
        else
        {
            bool IsHair(Rgb c) => c.Distance(hair) < 0.15;
            double Side(double a, double b) => Math.Max(Samples(-0.30, -0.02, a, b, IsHair).Coverage, Samples(1.02, 1.30, a, b, IsHair).Coverage);
            if (Side(1.10, 1.55) > 0.30) style = HairStyle.Long; else if (Side(0.62, 0.95) > 0.32) style = HairStyle.Bob;
        }

        // Clothes: the torso, without skin and hair.
        var top = none.Top;
        var torso = Samples(-0.25, 1.25, 1.55, 2.7, c => c.Distance(skin) > 0.10 && (style == HairStyle.Short || c.Distance(hair) > 0.08));
        if (torso.Colors.Count > 40 && Dominant(torso.Colors) is { } t) top = t; else notes.Add("I could not see the top clearly, so I picked a colour.");
        var bottom = none.Bottom;
        var legs = Samples(-0.15, 1.15, 4.3, 5.6, c => c.Distance(skin) > 0.10);
        if (legs.Colors.Count > 60 && legs.Coverage > 0.2 && Dominant(legs.Colors) is { } b) bottom = b; else notes.Add("The photo does not show the legs, so I picked neutral trousers.");

        // Beard: the chin is clearly darker than the cheeks and close to the hair colour.
        var chin = Median(Samples(0.34, 0.66, 0.84, 0.97).Colors) ?? skin;
        var beard = skin.Luminance - chin.Luminance > 0.14 && chin.Distance(hair) < chin.Distance(skin);

        notes.Add("Clothing type and glasses are guesses. Check them below.");
        return new(new Appearance
        {
            Skin = skin, Hair = hair, HairStyle = style, Outfit = Outfit.Hoodie, Top = top, Bottom = bottom,
            Shoes = none.Shoes, Accent = top.Luminance > 0.6 ? new(0.25, 0.27, 0.33) : new(0.97, 0.96, 0.93), Beard = beard,
        }, ReadingSource.OnDevice, notes);
    }

    private static Rgb? Median(List<Rgb> c)
    {
        if (c.Count == 0) return null;
        // Average of the middle fifth by brightness.
        var s = c.OrderBy(x => x.Luminance).ToList();
        int a = s.Count * 2 / 5, b = Math.Min(s.Count * 3 / 5, s.Count - 1);
        return Mean(s.GetRange(a, b - a + 1));
    }

    private static Rgb Mean(IReadOnlyCollection<Rgb> c) => new(c.Average(x => x.R), c.Average(x => x.G), c.Average(x => x.B));

    /// <summary>The most common colour, found by coarse binning and then averaging the winner's neighbourhood.</summary>
    private static Rgb? Dominant(List<Rgb> c)
    {
        if (c.Count == 0) return null;
        static int Bin(Rgb v) => (int)(v.R * 7.99) << 6 | (int)(v.G * 7.99) << 3 | (int)(v.B * 7.99);
        var best = c.GroupBy(Bin).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).First();
        var center = Mean([.. best]);
        var near = c.Where(x => x.Distance(center) < 0.10).ToList();
        return near.Count == 0 ? center : Mean(near);
    }
}

/// <summary>
/// Separates a person from a plain background. Windows has no built-in person segmentation like the Mac's, so this
/// spreads inwards from the photo's upper edges over similar colours. Busy backgrounds give no mask, and the reader
/// then says that the colours may be off.
/// </summary>
public static class BackgroundMask
{
    public static byte[]? Estimate(PixelImage image, Rect face)
    {
        int w = image.Width, h = image.Height;
        var d = image.Data;
        var background = new bool[w * h];
        var queue = new Queue<int>();
        void Seed(int x, int y) { var i = y * w + x; if (!background[i]) { background[i] = true; queue.Enqueue(i); } }
        // The person usually touches the lower edges, so start only beside and above the face.
        var bottom = Math.Clamp((int)(face.Y + face.Height), 1, h);
        for (var x = 0; x < w; x++) Seed(x, 0);
        for (var y = 0; y < bottom; y++) { Seed(0, y); Seed(w - 1, y); }

        const int limit = 9;                    // per channel between neighbours: follows soft gradients, stops at edges
        while (queue.TryDequeue(out var i))
        {
            int x = i % w, y = i / w;
            void Visit(int nx, int ny)
            {
                if (nx < 0 || ny < 0 || nx >= w || ny >= h) return;
                var n = ny * w + nx;
                if (background[n]) return;
                int a = i * 4, b = n * 4;
                if (Math.Abs(d[a] - d[b]) > limit || Math.Abs(d[a + 1] - d[b + 1]) > limit || Math.Abs(d[a + 2] - d[b + 2]) > limit) return;
                background[n] = true; queue.Enqueue(n);
            }
            Visit(x - 1, y); Visit(x + 1, y); Visit(x, y - 1); Visit(x, y + 1);
        }

        // Trust it only when it found most of the area beside the head and did not leak into the face.
        double Share(double ax, double bx, double ay, double by)
        {
            int n = 0, hit = 0;
            for (var y = Math.Max((int)ay, 0); y < Math.Min((int)by, h); y++)
                for (var x = Math.Max((int)ax, 0); x < Math.Min((int)bx, w); x++) { n++; if (background[y * w + x]) hit++; }
            return n == 0 ? 0 : (double)hit / n;
        }
        var beside = Math.Max(Share(0, face.X - face.Width * 0.6, 0, face.MaxY), Share(face.MaxX + face.Width * 0.6, w, 0, face.MaxY));
        if (beside < 0.6 || Share(face.X, face.MaxX, face.Y, face.MaxY) > 0.05) return null;
        return Array.ConvertAll(background, b => b ? (byte)0 : (byte)255);
    }
}
