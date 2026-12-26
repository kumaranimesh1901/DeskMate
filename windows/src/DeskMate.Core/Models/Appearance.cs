using System.Globalization;

namespace DeskMate.Core;

/// <summary>An sRGB colour, each channel 0 to 1.</summary>
public readonly record struct Rgb(double R, double G, double B)
{
    public static Rgb? Parse(string? hex)
    {
        var h = hex is ['#', ..] ? hex[1..] : hex;
        return h?.Length == 6 && uint.TryParse(h, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var v)
            ? new((v >> 16 & 255) / 255.0, (v >> 8 & 255) / 255.0, (v & 255) / 255.0) : null;
    }
    internal static Rgb Of(string hex) => Parse(hex)!.Value;

    private static int Byte(double x) => (int)Math.Round(Math.Clamp(x, 0, 1) * 255, MidpointRounding.AwayFromZero);
    public string Hex => $"#{Byte(R):X2}{Byte(G):X2}{Byte(B):X2}";
    public double Luminance => 0.2126 * R + 0.7152 * G + 0.0722 * B;
    public double Distance(Rgb o) => Math.Sqrt(((R - o.R) * (R - o.R) + (G - o.G) * (G - o.G) + (B - o.B) * (B - o.B)) / 3);
}

public enum HairStyle { Bald, Buzz, Short, Messy, Swept, Curly, Bob, Long, Ponytail }

public enum Outfit { Hoodie, Tee, Jacket, Dress, Shorts }

public static class Looks
{
    /// <summary>Long styles have a second layer behind the body.</summary>
    public static bool HasBackLayer(this HairStyle h) => h is HairStyle.Bob or HairStyle.Long or HairStyle.Ponytail;

    public static string Label(this Outfit o) => o switch
    {
        Outfit.Hoodie => "Hoodie and trousers",
        Outfit.Tee => "T-shirt and trousers",
        Outfit.Jacket => "Open jacket",
        Outfit.Dress => "Sweater and skirt",
        _ => "T-shirt and shorts",
    };
}

/// <summary>A person's look, reduced to what the DeskMate wardrobe can show.</summary>
public sealed record Appearance
{
    public Rgb Skin { get; init; } = Rgb.Of("E6B899");
    public Rgb Hair { get; init; } = Rgb.Of("2E211C");
    public HairStyle HairStyle { get; init; } = HairStyle.Short;
    public Outfit Outfit { get; init; } = Outfit.Hoodie;
    public Rgb Top { get; init; } = Rgb.Of("406B8F");
    public Rgb Bottom { get; init; } = Rgb.Of("333D52");
    public Rgb Shoes { get; init; } = Rgb.Of("F0F0F0");
    public Rgb Accent { get; init; } = new(1, 1, 1);
    public bool Glasses { get; init; }
    public bool Beard { get; init; }

    public static readonly Appearance Placeholder = new();
}
