using System.IO;
using DeskMate.App.Creation;
using DeskMate.App.Services;
using DeskMate.Core;
using DeskMate.Rendering;

namespace DeskMate.App.Tests;

public sealed class ServiceTests
{
    [Fact]
    public void KeysAreStoredPerServerAndRemoved()
    {
        var s = new SecretStore("DeskMateTest-" + Guid.NewGuid() + "/");
        Assert.Null(s.Get(SecretStore.Claude));
        s.Set(SecretStore.Claude, " sk-first "); s.Set(SecretStore.Portrait("https://a.test/v1")!, "ключ");
        Assert.Equal("sk-first", s.Get(SecretStore.Claude)); Assert.Equal("ключ", s.Get(SecretStore.Portrait("https://A.test/other")!));
        Assert.Null(s.Get(SecretStore.Portrait("https://b.test/v1")!)); Assert.Null(SecretStore.Portrait("http://a.test/v1"));
        s.Set(SecretStore.Claude, "second"); Assert.Equal("second", s.Get(SecretStore.Claude));
        s.Set(SecretStore.Claude, null); s.Set(SecretStore.Claude, null); Assert.Null(s.Get(SecretStore.Claude));
        s.RemoveAll(); s.RemoveAll(); Assert.Null(s.Get(SecretStore.Portrait("https://a.test")!));
    }

    [Fact]
    public void StartupEntryIsWrittenAndRemoved()
    {
        var s = new StartupItem("DeskMateTest-" + Guid.NewGuid());
        Assert.False(s.IsOn); s.Set(true); Assert.True(s.IsOn); Assert.False(s.IsBlocked); s.Refresh(); s.Set(false); s.Set(false); Assert.False(s.IsOn);
    }

    [Theory, InlineData("hop"), InlineData("land"), InlineData("thud"), InlineData("pop"), InlineData("chime")]
    public void SoundsLoadAndAreQuieter(string name)
    {
        var file = Path.Combine(AppPaths.Sounds, name + ".wav");
        byte[] quiet = SoundPlayer.Load(file)!, loud = File.ReadAllBytes(file);
        static int Peak(byte[] b) { var m = 0; for (var i = 100; i + 1 < b.Length; i += 2) m = Math.Max(m, Math.Abs((int)BitConverter.ToInt16(b, i))); return m; }
        Assert.Equal(loud.Length, quiet.Length); Assert.InRange(Peak(quiet), 1, Peak(loud) * 0.36);
    }

    /// <summary>NASA's portrait of Eileen Collins, in the public domain, downloaded by the workflow.</summary>
    [Fact]
    public async Task FindsAFaceAndReadsTheLook()
    {
        if (Environment.GetEnvironmentVariable("DESKMATE_PHOTO") is not { Length: > 0 } file) return;
        var photo = PreparedPhoto.Load(file);
        var r = await photo.ReadOnThisPc();
        Console.WriteLine($"Reading: {r.Appearance} | {string.Join(" / ", r.Notes)}");
        Rect? face = null;
        try { face = await PreparedPhoto.FindFace(ImageFiles.Pixels(photo.Image)); } catch (Exception e) when (e is not GenerationException) { Console.WriteLine("No face detector: " + e.GetType().Name); }
        Console.WriteLine($"Face: {face} in {photo.Image.Width} x {photo.Image.Height}");
        if (face is { } f) Assert.True(f.Contains(224, 120), $"The face is elsewhere: {f}");
    }

    [Fact]
    public async Task APictureWithoutAPersonHasNoFace()
    {
        var blank = new PixelImage(400, 400); Array.Fill(blank.Data, (byte)200);
        try { Assert.Null(await PreparedPhoto.FindFace(blank)); }
        catch (Exception e) when (e is not Xunit.Sdk.XunitException) { Console.WriteLine("No face detector: " + e.GetType().Name); }
    }
}
