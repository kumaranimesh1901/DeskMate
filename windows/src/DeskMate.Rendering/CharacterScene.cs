using DeskMate.Core;
using SkiaSharp;

namespace DeskMate.Rendering;

/// <summary>
/// Draws the current sprite, its soft shadow, the speech bubble and the sleep letters. All sizes are desktop units,
/// y up, measured from the feet. The window's scale turns them into pixels.
/// </summary>
public sealed class CharacterScene : IDisposable
{
    private readonly record struct Letter(double Born, bool Left);

    private readonly SKPaint spritePaint = new(), fill = new() { IsAntialias = true }, stroke = new() { IsAntialias = true, IsStroke = true, StrokeWidth = 1 };
    private readonly SKFont bubbleFont, letterFont;
    private readonly List<Letter> letters = [];
    private double size = 1, bodyHeight = 118, scale = 1, now, nextLetter;
    private string? text;
    private IReadOnlyList<string> lines = [];
    private double bubbleWidth, bubbleHeight, bubbleSince, bubbleGone = -1;
    private (Frame Frame, double Hop, double Flush, bool Grounded, AnimationState State, double Shift, string? Bubble, double Scale, double Size)? drawn;
    private Frame shown;
    private double hop;

    public SpriteSheetCache? Sheets { get; set; }
    /// <summary>Feet position from the bottom left of the window.</summary>
    public Point Feet { get; private set; } = new(130, 34);
    public (int Width, int Height) PixelSize => ((int)Math.Ceiling(Feet.X * 2 * scale), (int)Math.Ceiling((Feet.Y + 160 * size + 74) * scale));

    public CharacterScene(string fontFamily = "Segoe UI")
    {
        var face = SKTypeface.FromFamilyName(fontFamily, SKFontStyleWeight.SemiBold, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright);
        bubbleFont = new(face, 12.5f) { Subpixel = true, Edging = SKFontEdging.Antialias };
        letterFont = new(face, 15) { Edging = SKFontEdging.Antialias, Embolden = true };
    }

    public void Configure(DeskCharacter character, double characterSize, double pixelsPerUnit)
    {
        (size, scale, bodyHeight) = (characterSize, pixelsPerUnit, character.Height * characterSize);
        Feet = new(Math.Max(130, 92 * size), 34 * size);
        drawn = null; letters.Clear();
    }

    /// <summary>Takes the next moment. Returns true when the picture has changed and has to be drawn again.</summary>
    /// <param name="screen">The left and right edge of the screen, so that the bubble stays on it.</param>
    public bool Update(Companion.Output o, double dt, (double Min, double Max)? screen, bool asleep)
    {
        now += dt;
        (shown, hop) = (o.Frame, o.Hop);
        if (o.Bubble != text)
        {
            text = o.Bubble;
            if (text is not null) { Measure(text); bubbleSince = now; bubbleGone = -1; } else bubbleGone = now;
        }
        // The bubble leans inwards near a screen edge, its tail stays above the head.
        double shift = 0;
        if (screen is { } s && text is not null)
        {
            var half = bubbleWidth / 2 + 4;
            shift = Math.Round(Math.Max(s.Min + half - o.Position.X, 0) + Math.Min(s.Max - half - o.Position.X, 0));
            shift = Math.Clamp(shift, half - Feet.X, Feet.X - half);
        }
        if (asleep && now > nextLetter) { nextLetter = now + 1.6; letters.Add(new(now, o.Frame.Mirrored)); }
        letters.RemoveAll(l => now - l.Born > 2.6);

        var next = (o.Frame, Math.Round(o.Hop, 1), Math.Round(o.Flush, 2), o.IsGrounded, o.State, shift, text, scale, size);
        var moving = letters.Count > 0 || (text is not null && now - bubbleSince < 0.3) || (bubbleGone >= 0 && now - bubbleGone < 0.25);
        if (!moving && drawn == next) return false;
        drawn = next;
        return true;
    }

    /// <summary>Whether a point touches the character. Measured from the feet, y up.</summary>
    public bool IsBody(double x, double y)
    {
        if (Sheets?.Get(shown.Clip) is not { } sheet) return false;
        var k = 2 / size;
        double dx = x * k * (shown.Mirrored ? -1 : 1), dy = (y - hop) * k;
        return sheet.IsOpaque(shown.Index, (int)Math.Floor(dx + sheet.Info.AnchorX), (int)Math.Floor(sheet.Info.Height - (dy + sheet.Info.AnchorY)));
    }

    public void Draw(SKCanvas c)
    {
        c.Clear(SKColors.Transparent);
        if (drawn is not { } d) return;
        c.Save();
        c.Scale((float)scale);
        // From here on the origin is between the feet, y down as usual on a canvas.
        c.Translate((float)Feet.X, (float)(PixelSize.Height / scale - Feet.Y));
        if (d.Grounded && d.State != AnimationState.Perch)
        {
            fill.Color = SKColors.Black.WithAlpha((byte)(0.22 * 255 * (1 - Math.Min(hop / 60, 0.7))));
            c.DrawOval(0, -1, (float)(30 * size), (float)(4.5 * size), fill);
        }
        if (Sheets?.Get(shown.Clip) is { } sheet) DrawSprite(c, sheet, d.Flush);
        foreach (var l in letters) DrawLetter(c, l);
        if (lines.Count > 0) DrawBubble(c, d.Shift, d.State);
        c.Restore();
    }

    private void DrawSprite(SKCanvas c, SpriteSheet sheet, double flush)
    {
        var i = sheet.Info;
        var k = (float)(0.5 * size);
        c.Save();
        c.Translate(0, (float)-hop);
        c.Scale(shown.Mirrored ? -k : k, k);
        if (flush > 0)
        {
            // Mixes the colours with an orange version of themselves.
            var f = (float)(flush * 0.45);
            spritePaint.ColorFilter = SKColorFilter.CreateColorMatrix([1, 0, 0, 0, 0, 0, 1 - f * 0.52f, 0, 0, 0, 0, 0, 1 - f * 0.84f, 0, 0, 0, 0, 0, 1, 0]);
        }
        else spritePaint.ColorFilter = null;
        c.DrawImage(sheet.Image, sheet.Cell(shown.Index), SKRect.Create((float)-i.AnchorX, (float)(i.AnchorY - i.Height), i.Width, i.Height),
            new SKSamplingOptions(SKCubicResampler.Mitchell), spritePaint);
        c.Restore();
    }

    private void DrawLetter(SKCanvas c, Letter l)
    {
        double t = now - l.Born, p = t / 2.6, side = l.Left ? -1 : 1;
        var alpha = t < 0.5 ? t / 0.5 : t < 1.7 ? 1 : Math.Max(1 - (t - 1.7) / 0.9, 0);
        c.Save();
        c.Translate((float)(side * (26 + 16 * p)), (float)(-bodyHeight * 0.62 - 34 * p));
        c.Scale((float)(0.6 + 0.5 * p));
        stroke.Color = new SKColor(64, 64, 64, (byte)(178 * alpha)); stroke.StrokeWidth = 2.4f;
        c.DrawText("z", 0, 5, SKTextAlign.Center, letterFont, stroke);
        fill.Color = SKColors.White.WithAlpha((byte)(255 * alpha));
        c.DrawText("z", 0, 5, SKTextAlign.Center, letterFont, fill);
        c.Restore();
    }

    // ---- Speech bubble: a cream pill with a small tail ----

    private void Measure(string s)
    {
        const double widest = 200;
        var found = new List<string>();
        var line = "";
        foreach (var word in s.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var longer = line.Length == 0 ? word : $"{line} {word}";
            if (line.Length > 0 && bubbleFont.MeasureText(longer) > widest) { found.Add(line); line = word; } else line = longer;
        }
        if (line.Length > 0) found.Add(line);
        lines = found;
        bubbleWidth = Math.Max(found.Max(l => bubbleFont.MeasureText(l)) + 24, 44); bubbleHeight = found.Count * 17 + 14;
    }

    private void DrawBubble(SKCanvas c, double shift, AnimationState state)
    {
        double alpha, pop;
        if (bubbleGone >= 0)
        {
            alpha = 1 - (now - bubbleGone) / 0.2; pop = 1;
            if (alpha <= 0) return;
        }
        else
        {
            var t = now - bubbleSince;
            alpha = Math.Min(t / 0.12, 1);
            pop = t < 0.13 ? 0.6 + 0.46 * t / 0.13 : t < 0.21 ? 1.06 - 0.06 * (t - 0.13) / 0.08 : 1;
        }
        var seated = state switch
        {
            AnimationState.Sit or AnimationState.Work or AnimationState.Eat or AnimationState.Game or AnimationState.Read or AnimationState.Perch => 0.80,
            AnimationState.Sleep => 0.62,
            _ => 1,
        };
        c.Save();
        c.Translate(0, (float)-(bodyHeight * seated + hop + 4));
        c.Scale((float)pop);
        float w = (float)bubbleWidth, h = (float)bubbleHeight, x = (float)shift - w / 2, r = Math.Min(h / 2, 16);
        var t0 = Math.Min(Math.Max(0, x + 18), x + w - 18);
        var pill = SKRect.Create(x, -8 - h, w, h);
        using var tail = new SKPathBuilder();
        tail.MoveTo(t0 - 6, -9); tail.LineTo(t0 - 1, 0); tail.LineTo(t0 + 6, -9);
        using var path = tail.Detach();
        stroke.Color = new SKColor(115, 77, 56, (byte)(72 * alpha)); stroke.StrokeWidth = 1;
        fill.Color = new SKColor(255, 246, 230, (byte)(255 * alpha));
        c.DrawRoundRect(pill, r, r, fill); c.DrawRoundRect(pill, r, r, stroke);
        c.DrawPath(path, fill); c.DrawPath(path, stroke);
        fill.Color = new SKColor(107, 69, 51, (byte)(255 * alpha));
        for (var i = 0; i < lines.Count; i++) c.DrawText(lines[i], pill.MidX, pill.Top + 7 + 17 * i + 13, SKTextAlign.Center, bubbleFont, fill);
        c.Restore();
    }

    public void Dispose()
    {
        spritePaint.Dispose(); fill.Dispose(); stroke.Dispose(); bubbleFont.Dispose(); letterFont.Dispose(); Sheets?.Dispose();
    }
}
