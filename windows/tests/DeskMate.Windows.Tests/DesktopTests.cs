using System.Diagnostics;
using System.Windows;
using DeskMate.App.Desktop;
using DeskMate.Core;
using Activity = DeskMate.Core.Activity;

namespace DeskMate.App.Tests;

[Collection("App")]
public sealed class DesktopTests(TestApp app)
{
    private DesktopController Desktop => app.Desktop;
    private nint Handle => Desktop.Window.Handle;
    private (int X, int Y) Pixels(double up = 0) => app.On(() => { var p = Desktop.Companion!.Movement.Position; return Desktop.Screens.ToPixels(new(p.X, p.Y + up)); });

    private void Calm(string character = "kai")
    {
        app.On(() => { Win.SetCursorPos(5, 5); app.Model.Settings = new AppSettings { RandomActivities = false, ActiveCharacterID = character, CursorInteraction = false, SitOnWindows = false }; });
        app.Until(() => !Desktop.Companion!.Movement.IsMoving && !Desktop.Companion.Movement.IsAirborne && !Desktop.Companion.Movement.IsHeld, "the character stands");
        Thread.Sleep(400);
    }

    [Fact]
    public void TheCharacterIsOnTheScreen()
    {
        Calm();
        app.Until(() => Desktop.Drawn > 5, "pictures are drawn");
        var (x, y) = Pixels();
        using var with = Win.Screen(x - 60, y - 130, 120, 130);
        Win.KeepScreen("desktop");
        app.On(() => app.Model.Settings = app.Model.Settings with { Hidden = true }); Thread.Sleep(300);
        using var without = Win.Screen(x - 60, y - 130, 120, 130);
        app.On(() => app.Model.Settings = app.Model.Settings with { Hidden = false });
        var different = 0;
        for (var i = 0; i < 130; i++) for (var j = 0; j < 120; j++) if (with.GetPixel(j, i) != without.GetPixel(j, i)) different++;
        // Large enough to be a character, small enough not to be a filled box.
        Assert.InRange(different, 1500, 120 * 130 * 0.8);
        // The feet are on the taskbar's upper edge.
        app.On(() => Assert.Equal(Desktop.Screens.World.Screens[0].Visible.MinY, Desktop.Companion!.Movement.Position.Y, 1.0));
    }

    [Fact]
    public void ClicksBesideTheBodyGoThrough()
    {
        Calm();
        var (x, y) = Pixels(50);
        Win.SetCursorPos(x, y); app.Until(() => Win.WindowAt(x, y) == Handle, "the body can be clicked");
        Win.SetCursorPos(x + 75, y - 20); app.Until(() => Win.WindowAt(x + 75, y - 20) != Handle, "the space beside it cannot");
        app.Until(() => Win.WindowAt(x, y) != Handle && Win.WindowAt(x, y - 110) != Handle, "nothing catches clicks while the cursor is elsewhere, not even a speech bubble");
    }

    [Fact]
    public void AClickPokesAndKeepsTheFocusElsewhere()
    {
        Calm();
        var front = Native.GetForegroundWindow();
        var (x, y) = Pixels(50);
        Win.SetCursorPos(x, y); app.Until(() => Win.WindowAt(x, y) == Handle, "the body can be clicked");
        Win.Down(); Thread.Sleep(60); Win.Up();
        app.Until(() => Desktop.Companion!.Animation.State != AnimationState.Idle, "it reacts", 3);
        Assert.Equal(front, Native.GetForegroundWindow());
    }

    [Fact]
    public void DraggingCarriesAndDropsIt()
    {
        Calm();
        var (x, y) = Pixels(50);
        Win.SetCursorPos(x, y); app.Until(() => Win.WindowAt(x, y) == Handle, "the body can be clicked");
        Win.Down();
        for (var i = 1; i <= 20; i++) { Win.SetCursorPos(x - i * 8, y - i * 10); Thread.Sleep(15); }
        app.Until(() => Desktop.Companion!.Movement.IsHeld && Desktop.Window.IsDragging, "it is held", 3);
        Win.KeepScreen("dragged");
        var held = Pixels(50); Assert.InRange(held.X, x - 160 - 60, x - 160 + 60);
        Win.Up();
        app.Until(() => !Desktop.Companion!.Movement.IsHeld && !Desktop.Companion.Movement.IsAirborne, "it lands");
        app.On(() => Assert.Equal(Desktop.Screens.World.Screens[0].Visible.MinY, Desktop.Companion!.Movement.Position.Y, 1.0));
    }

    [Fact]
    public void WindowsAreSeatsOnlyWhereTheyAreVisible()
    {
        Calm();
        var (window, handle) = app.On(() =>
        {
            var w = new Window { Left = 100, Top = 300, Width = 400, Height = 200, Title = "Seat", ShowActivated = false, Topmost = true }; w.Show();
            return (w, new System.Windows.Interop.WindowInteropHelper(w).Handle);
        });
        try
        {
            app.On(() => app.Model.Settings = app.Model.Settings with { SitOnWindows = true });
            app.Until(() => { Desktop.Screens.Invalidate(); return Desktop.Screens.World.Ledges.Any(l => l.WindowId == handle); }, "the window is found");
            var ledge = app.On(() => Desktop.Screens.World.Ledges.First(l => l.WindowId == handle));
            Assert.InRange(ledge.MaxX - ledge.MinX, 380, 401);
            app.On(() => app.Model.Perform(Activity.Perch));
            app.Until(() => Desktop.Companion!.Movement.Support is { Kind: SupportKind.Window }, "it sits on the window", 60);
            Thread.Sleep(500); Win.KeepScreen("perch");
            app.On(window.Hide);
            app.Until(() => Desktop.Companion!.Movement.Support is { Kind: SupportKind.Floor }, "it falls when the window goes");
        }
        finally { app.On(window.Close); }
    }

    [Fact]
    public void HiddenAndPausedCharactersCostNothing()
    {
        app.On(() => app.Panel.Window?.Close());            // its gallery moves too
        Calm();
        foreach (var s in new[] { app.Model.Settings with { Hidden = true }, app.Model.Settings with { Paused = true } })
        {
            app.On(() => app.Model.Settings = s); Thread.Sleep(1000);     // .NET compiles in the background for a moment
            var (before, cpu) = (Desktop.Drawn, Process.GetCurrentProcess().TotalProcessorTime);
            Thread.Sleep(2000);
            Assert.Equal(before, Desktop.Drawn); Assert.False(Desktop.IsRunning);
            Assert.InRange((Process.GetCurrentProcess().TotalProcessorTime - cpu).TotalMilliseconds, 0, 200);
        }
        app.On(() => app.Model.Settings = app.Model.Settings with { Hidden = false, Paused = false });
        var n = Desktop.Drawn; app.Until(() => Desktop.Drawn > n + 2, "it moves again");
    }

    [Theory, InlineData(0.6), InlineData(2)]
    public void EveryCharacterDrawsAtEverySize(double size)
    {
        foreach (var c in app.Model.Characters.Where(c => c.Kind == CharacterKind.BuiltIn).ToList())
        {
            var n = Desktop.Drawn;
            app.On(() => app.Model.Settings = new AppSettings { ActiveCharacterID = c.Id, CharacterSize = size, CharacterOpacity = 0.8, AlwaysOnTop = size > 1 });
            app.On(() => app.Model.Perform(Activity.Dance));
            app.Until(() => Desktop.Drawn > n + 8 && Desktop.Companion!.Animation.State == AnimationState.Dance, c.Name + " dances");
        }
    }

    [Fact]
    public void TheMenusOfferWhatTheCharacterCan()
    {
        Calm("luna");
        var items = app.On(() => CharacterMenu.TrayItems(app.Model));
        Assert.Equal(app.Model.Characters.Count, items.First(i => i.Title == "Change Character").Children!.Count);
        Assert.Contains(items.First(i => i.Title == "Change Action").Children!, i => i.Title == "Dance");
        Assert.All(items, i => Assert.True(i.Run is not null || i.Children is not null || i == MenuEntry.Separator));
        app.On(items.First(i => i.Title == "Hide Character").Run!); Assert.True(app.Model.Settings.Hidden);
        app.On(app.On(() => CharacterMenu.Items(app.Model)).First(i => i.Title == "Show Character").Run!); Assert.False(app.Model.Settings.Hidden);
        app.On(app.On(() => CharacterMenu.Items(app.Model)).First(i => i.Title == "Follow Cursor").Run!); Assert.True(app.Model.FollowsCursor);
        app.On(() => app.Model.SetFollowsCursor(false));
        Assert.True(app.Tray.IsShown);
    }
}
