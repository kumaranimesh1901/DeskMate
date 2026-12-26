using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DeskMate.Rendering;

namespace DeskMate.App.Panel;

/// <summary>Plays one clip in the control panel. Stands still while nobody can see it, or when animations are off in Windows.</summary>
internal sealed class SpriteView : Image
{
    private readonly DispatcherTimer timer = new(DispatcherPriority.Render);
    private readonly Func<SpriteSheet?>? load;
    private readonly bool playing;
    private readonly double scale;
    private SpriteSheet? sheet;
    private WriteableBitmap? picture;
    private int frame;

    /// <param name="scale">Units per sheet pixel.</param>
    /// <param name="load">Called when the view appears. The view then owns the sheet and frees it when it disappears.</param>
    public SpriteView(double scale, Func<SpriteSheet?>? load = null, bool playing = true)
    {
        (this.scale, this.load, this.playing) = (scale, load, playing && SystemParameters.ClientAreaAnimation);
        Stretch = Stretch.Fill;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        timer.Tick += (_, _) => { if (sheet is not null) { frame = (frame + 1) % Math.Max(sheet.Info.Frames, 1); Draw(); } };
        Loaded += (_, _) => { if (this.load is not null && sheet is null) Set(this.load()); };
        Unloaded += (_, _) => { timer.Stop(); if (this.load is not null) { sheet?.Dispose(); sheet = null; } };
        IsVisibleChanged += (_, _) => Run();
    }

    public SpriteSheet? Sheet => sheet;

    /// <summary>Shows another clip.</summary>
    public void Set(SpriteSheet? next)
    {
        if (load is not null) sheet?.Dispose();
        sheet = next; frame = 0;
        if (next is null) { Source = null; timer.Stop(); return; }
        var i = next.Info;
        if (picture is null || picture.PixelWidth != i.Width || picture.PixelHeight != i.Height) picture = new(i.Width, i.Height, 96, 96, PixelFormats.Pbgra32, null);
        Source = picture; Width = i.Width * scale; Height = i.Height * scale;
        Draw(); Run();
    }

    private void Run()
    {
        if (sheet is null) return;
        timer.Interval = TimeSpan.FromSeconds(1 / Math.Clamp(sheet.Info.Fps, 1, 60));
        timer.IsEnabled = playing && IsVisible;
    }

    private void Draw() => picture!.WritePixels(new(0, 0, picture.PixelWidth, picture.PixelHeight), sheet!.FramePixels(frame), picture.PixelWidth * 4, 0);
}
