using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using DeskMate.App.Desktop;
using DeskMate.App.Panel;
using DeskMate.App.Services;
using SkiaSharp;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace DeskMate.App.Tests;

[CollectionDefinition("App")] public sealed class AppCollection : ICollectionFixture<TestApp>;

/// <summary>The whole app on one user interface thread, with its data in a temporary folder.</summary>
public sealed class TestApp : IDisposable
{
    private readonly Thread thread;
    private readonly string data = Directory.CreateTempSubdirectory("deskmate-tests-").FullName;
    internal Dispatcher Ui { get; private set; } = null!;
    internal AppModel Model { get; private set; } = null!;
    internal DesktopController Desktop { get; private set; } = null!;
    internal PanelHost Panel { get; private set; } = null!;
    internal TrayIcon Tray { get; private set; } = null!;
    internal List<string> Told { get; } = [];

    public TestApp()
    {
        AppPaths.Data = data;
        using var ready = new ManualResetEventSlim();
        Exception? problem = null;
        thread = new(() =>
        {
            try
            {
                Win.SetThreadDpiAwarenessContext(-4);
                Ui = Dispatcher.CurrentDispatcher;
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Ui));
                Model = new() { Secrets = new("DeskMateTest/"), Startup = new("DeskMateTest") };
                Desktop = new(Model); Model.Desktop = Desktop;
                Panel = new(Model); Model.OpenPanel = Panel.Show; Model.Tell = Told.Add;
                Tray = new(Desktop.Window, () => Model.OpenPanel(null), () => CharacterMenu.TrayItems(Model));
                Desktop.Start();
            }
            catch (Exception e) { problem = e; }
            ready.Set();
            if (problem is null) Dispatcher.Run();
        });
        thread.SetApartmentState(ApartmentState.STA); thread.IsBackground = true; thread.Start();
        ready.Wait();
        if (problem is not null) throw new InvalidOperationException("The app did not start.", problem);
    }

    internal T On<T>(Func<T> f) => Ui.Invoke(f);
    internal void On(Action f) => Ui.Invoke(f);
    internal T Wait<T>(Func<Task<T>> f) => Ui.InvokeAsync(f).Task.Unwrap().GetAwaiter().GetResult();
    internal void Wait(Func<Task> f) => Ui.InvokeAsync(f).Task.Unwrap().GetAwaiter().GetResult();

    /// <summary>Waits until something is true, and fails when that takes too long.</summary>
    internal void Until(Func<bool> f, string what, double seconds = 15)
    {
        for (var t = Stopwatch.StartNew(); t.Elapsed.TotalSeconds < seconds; Thread.Sleep(30)) if (On(f)) return;
        Assert.Fail($"Did not happen in {seconds} s: {what}");
    }

    public void Dispose()
    {
        On(() => { Panel.Window?.Close(); Tray.Dispose(); Desktop.Dispose(); });
        Ui.InvokeShutdown(); thread.Join(5000);
        try { Directory.Delete(data, true); } catch (IOException) { }
    }
}

/// <summary>What the tests need from Windows to act like a person at the mouse. The app itself has none of this.</summary>
internal static unsafe partial class Win
{
    [LibraryImport("user32")] public static partial nint SetThreadDpiAwarenessContext(nint c);
    [LibraryImport("user32")] [return: MarshalAs(UnmanagedType.Bool)] public static partial bool SetCursorPos(int x, int y);
    [LibraryImport("user32")] private static partial nint WindowFromPoint(long point);
    public static nint WindowAt(int x, int y) => WindowFromPoint((uint)x | (long)y << 32);
    [LibraryImport("user32")] public static partial int GetSystemMetrics(int i);
    [LibraryImport("user32", EntryPoint = "mouse_event")] private static partial void MouseEvent(uint flags, int dx, int dy, uint data, nint extra);
    [LibraryImport("gdi32")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool BitBlt(nint to, int x, int y, int w, int h, nint from, int fx, int fy, uint op);

    public static void Down() => MouseEvent(2, 0, 0, 0, 0);
    public static void Up() => MouseEvent(4, 0, 0, 0, 0);

    /// <summary>A picture of the screen, the way a person sees it.</summary>
    public static SKBitmap Screen(int x, int y, int w, int h)
    {
        nint screen = Native.GetDC(0), dc = Native.CreateCompatibleDC(screen);
        var header = new Native.BITMAPINFOHEADER { Size = (uint)sizeof(Native.BITMAPINFOHEADER), Width = w, Height = -h, Planes = 1, BitCount = 32 };
        var bitmap = Native.CreateDIBSection(dc, header, 0, out var bits, 0, 0);
        var old = Native.SelectObject(dc, bitmap);
        BitBlt(dc, 0, 0, w, h, screen, x, y, 0x00CC0020 | 0x40000000);      // with layered windows
        var b = new SKBitmap(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Opaque));
        Buffer.MemoryCopy((void*)bits, (void*)b.GetPixels(), b.ByteCount, w * h * 4);
        Native.SelectObject(dc, old); Native.DeleteObject(bitmap); Native.DeleteDC(dc); Native.ReleaseDC(0, screen);
        return b;
    }

    /// <summary>Saves a picture for the build log when DESKMATE_SHOTS names a folder.</summary>
    public static void Keep(SKBitmap b, string name)
    {
        if (Environment.GetEnvironmentVariable("DESKMATE_SHOTS") is not { Length: > 0 } folder) return;
        Directory.CreateDirectory(folder);
        using var pixels = b.PeekPixels(); using var d = pixels.Encode(SKEncodedImageFormat.Jpeg, 70)!; using var f = File.Create(Path.Combine(folder, name + ".jpg")); d.SaveTo(f);
    }

    public static void KeepScreen(string name) { using var b = Screen(0, 0, GetSystemMetrics(0), GetSystemMetrics(1)); Keep(b, name); }
}
