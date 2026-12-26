namespace DeskMate.Core;

/// <summary>Plain RGBA pixels, 8 bits, straight alpha, top row first.</summary>
public sealed class PixelImage
{
    public int Width { get; }
    public int Height { get; }
    public byte[] Data { get; }

    public PixelImage(int width, int height, byte[]? data = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        Data = data ?? new byte[checked(width * height * 4)];
        if (Data.Length != width * height * 4) throw new ArgumentException("The data does not fit the size.", nameof(data));
        (Width, Height) = (width, height);
    }

    public Rgb Color(int x, int y)
    {
        var i = (y * Width + x) * 4;
        return new(Data[i] / 255.0, Data[i + 1] / 255.0, Data[i + 2] / 255.0);
    }
}
