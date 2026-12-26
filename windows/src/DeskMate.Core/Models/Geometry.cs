namespace DeskMate.Core;

/// <summary>A point in desktop units, y up. One unit is one pixel at 100 % scaling.</summary>
public readonly record struct Point(double X, double Y);

/// <summary>A rectangle with its origin at the bottom left, y up.</summary>
public readonly record struct Rect(double X, double Y, double Width, double Height)
{
    public double MinX => X;
    public double MaxX => X + Width;
    public double MidX => X + Width / 2;
    public double MinY => Y;
    public double MaxY => Y + Height;
    public bool Contains(double x, double y) => x >= MinX && x < MaxX && y >= MinY && y < MaxY;
    public Rect Scaled(double k) => new(X * k, Y * k, Width * k, Height * k);
}
