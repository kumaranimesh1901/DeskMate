using System.Text;
using System.Text.Json.Nodes;
using DeskMate.Core;
using DeskMate.Rendering;
using SkiaSharp;

namespace DeskMate.Core.Tests;

internal sealed class FakeHttp(int status, string body) : IHttpSender
{
    public List<(HttpRequestMessage Request, string Body)> Sent { get; } = [];
    public async Task<(int Status, byte[] Body)> Send(HttpRequestMessage r, TimeSpan timeout, CancellationToken stop)
    {
        Sent.Add((r, await r.Content!.ReadAsStringAsync(stop))); return (status, Encoding.UTF8.GetBytes(body));
    }
}

internal sealed class FakeWardrobe(string? broken = null) : IWardrobe
{
    public IReadOnlyList<string> ClipNames => ["idle", "walk"];
    public ClipInfo Info(string folder, string clip) => new() { Name = clip, Fps = 12, Loop = true, Width = 4, Height = 4, Columns = 2, Frames = 3, AnchorX = 2, AnchorY = 1 };
    public PixelImage Image(string folder, string file)
    {
        if (file == broken) throw GenerationException.MissingAsset(file);
        var mask = file.EndsWith(".mask"); var i = new PixelImage(8, 8);
        for (var k = 0; k < 64; k++) { i.Data[k * 4] = (byte)(mask ? 255 : 204); i.Data[k * 4 + 1] = i.Data[k * 4 + 2] = (byte)(mask ? 0 : 204); i.Data[k * 4 + 3] = 255; }
        return i;
    }
}

public sealed class CreationTests : IDisposable
{
    private readonly string dir = Directory.CreateTempSubdirectory("deskmate-test").FullName;
    public void Dispose() => Directory.Delete(dir, true);

    // ---- Reading a drawn person with known colours ----

    private static readonly Rgb Skin = Rgb.Of("D9A583"), Hair = Rgb.Of("5A2D1C"), Top = Rgb.Of("2E7D5B"), Legs = Rgb.Of("2B3553");
    private static readonly Rect Face = new(150, 120, 100, 110);

    private static (PixelImage Image, byte[] Mask) Person(bool longHair, bool beard = false, bool legsShown = true, bool busy = false)
    {
        var h = legsShown ? 800 : 420; var im = new PixelImage(400, h); var mask = new byte[400 * h];
        void Box(int x0, int x1, int y0, int y1, Rgb c, bool person = true)
        {
            for (var y = y0; y < Math.Min(y1, h); y++)
                for (var x = x0; x < x1; x++)
                {
                    int i = (y * 400 + x) * 4; var n = ((x * 7 + y * 13) % 9 - 4) / 255.0 * (person ? 1 : 0.5);
                    if (!person && busy) n = (x / 20 + y / 20) % 2 * 0.3 - 0.15;
                    byte B(double v) => (byte)(Math.Clamp(v + n, 0, 1) * 255);
                    im.Data[i] = B(c.R); im.Data[i + 1] = B(c.G); im.Data[i + 2] = B(c.B); im.Data[i + 3] = 255; if (person) mask[y * 400 + x] = 255;
                }
        }
        Box(0, 400, 0, h, new(0.75, 0.8, 0.85), person: false);
        Box(135, 265, 60, longHair ? 340 : 150, Hair);
        Box(110, 290, 255, 520, Top); Box(150, 250, 110, 230, Skin); Box(180, 220, 230, 258, Skin);
        if (longHair) { Box(130, 150, 100, 300, Hair); Box(250, 270, 100, 300, Hair); }
        if (beard) Box(165, 235, 205, 230, new(0.32, 0.18, 0.13));
        if (h > 520) Box(120, 280, 520, h, Legs);
        return (im, mask);
    }
    private static void Near(Rgb a, Rgb b) => Assert.True(a.Distance(b) < 0.05, $"{a.Hex} {b.Hex}");

    [Theory, InlineData(true), InlineData(false)]
    public void ReadsColoursAndHairLength(bool givenMask)
    {
        var (im, m) = Person(longHair: true);
        var mask = givenMask ? m : BackgroundMask.Estimate(im, Face);
        Assert.NotNull(mask);
        var r = AppearanceReader.Read(im, new(Face, mask)).Appearance;
        Near(r.Skin, Skin); Near(r.Hair, Hair); Near(r.Top, Top); Near(r.Bottom, Legs); Assert.Equal((HairStyle.Long, false), (r.HairStyle, r.Beard));
    }

    [Fact]
    public void ShortHairAndBeard()
    {
        var (im, m) = Person(false, beard: true); var r = AppearanceReader.Read(im, new(Face, m)).Appearance;
        Assert.Equal((HairStyle.Short, true), (r.HairStyle, r.Beard));
    }

    [Fact]
    public void SaysWhatItCouldNotSee()
    {
        var (im, m) = Person(false, legsShown: false); var r = AppearanceReader.Read(im, new(Face, m));
        Assert.Contains(r.Notes, n => n.Contains("legs")); Assert.Equal(Appearance.Placeholder.Bottom, r.Appearance.Bottom);
        var (busy, _) = Person(false, busy: true); Assert.Null(BackgroundMask.Estimate(busy, Face));
        Assert.Contains(AppearanceReader.Read(busy, new(Face, null)).Notes, n => n.Contains("background"));
    }

    // ---- Services ----

    private const string Answer = """{"stop_reason":"end_turn","content":[{"type":"thinking","thinking":""},{"type":"text","text":"{\"person_visible\":true,\"skin_hex\":\"#C68A5E\",\"hair_hex\":\"#2A1A14\",\"top_hex\":\"#2F6B4F\",\"bottom_hex\":\"#35435E\",\"shoes_hex\":\"#F0F0F0\",\"accent_hex\":\"#FFCC55\",\"hair_style\":\"curly\",\"outfit\":\"jacket\",\"glasses\":true,\"beard\":false,\"bottom_visible\":false}"}]}""";

    [Fact]
    public async Task ClaudeRequestAndAnswer()
    {
        var http = new FakeHttp(200, Answer);
        var r = await new ClaudeAppearanceService(http, "secret-key", "claude-opus-5-6").Read([1, 2, 3], default);
        Assert.Equal((HairStyle.Curly, Outfit.Jacket, true, "#C68A5E"), (r.Appearance.HairStyle, r.Appearance.Outfit, r.Appearance.Glasses, r.Appearance.Skin.Hex)); Assert.Single(r.Notes);
        var (q, body) = Assert.Single(http.Sent); var b = JsonNode.Parse(body)!;
        Assert.Equal("https://api.anthropic.com/v1/messages", q.RequestUri!.ToString()); Assert.Equal("secret-key", q.Headers.GetValues("x-api-key").Single());
        Assert.Equal("claude-opus-5-6", (string?)b["model"]); Assert.DoesNotContain("secret-key", body);
        Assert.Equal(12, b["output_config"]!["format"]!["schema"]!["required"]!.AsArray().Count);
    }

    [Theory]
    [InlineData("""{"stop_reason":"refusal","content":[]}""", GenerationProblem.Declined)]
    [InlineData("""{"stop_reason":"max_tokens","content":[{"type":"text","text":"{"}]}""", GenerationProblem.BadResponse)]
    [InlineData("""{"stop_reason":"end_turn","content":[{"type":"text","text":"{\"person_visible\":true}"}]}""", GenerationProblem.BadResponse)]
    [InlineData("""{"stop_reason":"end_turn"}""", GenerationProblem.BadResponse)]
    [InlineData("""[1]""", GenerationProblem.BadResponse)]
    [InlineData("""not json""", GenerationProblem.BadResponse)]
    public void BadAnswersAreNotASuccess(string body, GenerationProblem p) =>
        Assert.Equal(p, Assert.Throws<GenerationException>(() => ClaudeAppearanceService.Parse(Encoding.UTF8.GetBytes(body))).Problem);

    [Fact]
    public async Task FallsBackToThisPcAndSaysSo()
    {
        var s = new CharacterGenerationService(new(new FakeWardrobe(), new WebpSheetWriter()), new(new FakeHttp(401, """{"error":{"message":"invalid x-api-key"}}"""), "bad", "m"), null, _ => Task.FromResult(true), _ => null);
        var r = await s.Read([], () => Task.FromResult(new PhotoReading(Appearance.Placeholder, ReadingSource.OnDevice, [])), default);
        Assert.Equal(ReadingSource.OnDevice, r.Source); Assert.Contains("invalid x-api-key", r.Notes[0]);
    }

    [Fact]
    public async Task NothingIsSentWithoutPermission()
    {
        var net = new FakeHttp(200, "{}");
        var asked = new List<string>();
        var s = new CharacterGenerationService(new(new FakeWardrobe(), new WebpSheetWriter()), new(net, "k", "m"), new(net, "k", "m", "https://images.test/v1"),
            h => { asked.Add(h); return Task.FromResult(false); }, _ => null);
        var r = await s.Read([1], () => Task.FromResult(new PhotoReading(Appearance.Placeholder, ReadingSource.OnDevice, [])), default);
        var d = await s.Generate(Appearance.Placeholder, [1], dir, (_, _) => { }, default);
        Assert.Equal(["api.anthropic.com", "images.test"], asked); Assert.Empty(net.Sent);
        Assert.Contains("not sent", r.Notes[0]); Assert.Contains("not sent", d.Warnings[0]); Assert.False(d.HasPortrait);
        CharacterGenerationService.ClearDrafts(dir); Assert.False(Directory.Exists(d.Folder));
    }

    [Theory]
    [InlineData("https://api.openai.com/v1/", "api.openai.com")]
    [InlineData("http://localhost:8080/v1", "localhost:8080")]
    [InlineData("http://example.com/v1", null)]
    [InlineData("https://user:pass@example.com/v1", null)]
    [InlineData("file:///c:/x", null)]
    [InlineData("nonsense", null)]
    public void OnlySafeAddressesForPortraits(string url, string? host)
    {
        Assert.Equal(host, PortraitService.HostOf(url));
        var s = new PortraitService(new FakeHttp(200, ""), "k", "m", url);
        if (host is null) Assert.Equal(GenerationProblem.InsecureEndpoint, Assert.Throws<GenerationException>(() => s.Request([], Appearance.Placeholder)).Problem);
        else Assert.EndsWith("/v1/images/edits", s.Request([], Appearance.Placeholder).RequestUri!.ToString());
    }

    // ---- Photos ----

    private static byte[] Encoded(int w, int h, SKEncodedImageFormat f)
    {
        using var b = new SKBitmap(w, h); b.Erase(SKColors.CornflowerBlue); using var p = b.PeekPixels(); using var d = p.Encode(f, 90)!; return d.ToArray();
    }

    [Theory, InlineData(SKEncodedImageFormat.Jpeg), InlineData(SKEncodedImageFormat.Png), InlineData(SKEncodedImageFormat.Webp)]
    public void PhotosAreShrunkAndEncodedAgain(SKEncodedImageFormat f)
    {
        var (image, jpeg) = ImageFiles.LoadPhoto(Encoded(3000, 1500, f));
        Assert.Equal((1024, 512), (image.Width, image.Height)); Assert.Equal([0xFF, 0xD8], jpeg[..2]);
    }

    [Fact]
    public void CameraOrientationIsAppliedAndMetadataRemoved()
    {
        // An Exif block that says "turn right" and holds a marker text where cameras put the place.
        byte[] tiff = [.. "II*\0"u8, 8, 0, 0, 0, 1, 0, 0x12, 1, 3, 0, 1, 0, 0, 0, 6, 0, 0, 0, 0, 0, 0, 0, .. "GPS-SECRET"u8];
        byte[] exif = [.. "Exif\0\0"u8, .. tiff];
        var jpeg = Encoded(400, 200, SKEncodedImageFormat.Jpeg);
        byte[] tagged = [.. jpeg[..2], 0xFF, 0xE1, 0, (byte)(exif.Length + 2), .. exif, .. jpeg[2..]];
        var (image, clean) = ImageFiles.LoadPhoto(tagged);
        Assert.Equal((200, 400), (image.Width, image.Height)); Assert.DoesNotContain("GPS-SECRET", Encoding.Latin1.GetString(clean));
    }

    [Fact]
    public void BrokenDisguisedAndHugeImagesAreRefused()
    {
        void Refused(byte[] b, GenerationProblem p = GenerationProblem.UnreadableImage) => Assert.Equal(p, Assert.Throws<GenerationException>(() => ImageFiles.LoadPhoto(b)).Problem);
        Refused([]); Refused("<svg xmlns='http://www.w3.org/2000/svg'/>"u8.ToArray()); Refused([.. "MZ"u8, .. new byte[5000]]);
        Refused([.. "GIF89a"u8, 64, 0, 64, 0, 0, 0, 0, .. new byte[200]]); Refused(Encoded(400, 400, SKEncodedImageFormat.Png)[..300]); Refused(Encoded(8, 8, SKEncodedImageFormat.Png));
        // A tiny file that claims to be 60000 x 60000 pixels.
        var bomb = Encoded(64, 64, SKEncodedImageFormat.Png);
        foreach (var at in new[] { 16, 20 }) { bomb[at] = 0; bomb[at + 1] = 0; bomb[at + 2] = 0xEA; bomb[at + 3] = 0x60; }
        var crc = System.IO.Hashing.Crc32.Hash(bomb.AsSpan(12, 17)); crc.Reverse().ToArray().CopyTo(bomb, 29);
        Refused(bomb, GenerationProblem.FileTooLarge);
        var big = Path.Combine(dir, "big.jpg"); using (var f = File.Create(big)) f.SetLength(41 * 1024 * 1024);
        Assert.Equal(GenerationProblem.FileTooLarge, Assert.Throws<GenerationException>(() => ImageFiles.LoadPhoto(big)).Problem);
        Assert.Throws<GenerationException>(() => ImageFiles.LoadPhoto(Path.Combine(dir, "missing.png")));
    }

    // ---- The whole way, with the real wardrobe ----

    [Fact]
    public async Task MakesSavesRenamesAndDeletesACharacter()
    {
        var look = Appearance.Placeholder with { HairStyle = HairStyle.Ponytail, Outfit = Outfit.Dress, Glasses = true, Top = Rgb.Of("AA3355") };
        var portrait = new PortraitService(new FakeHttp(500, "{}"), "k", "m", "https://x.test/v1");
        var s = new CharacterGenerationService(new(new BundledWardrobe(Path.Combine(Fixtures.Resources, "Wardrobe")), new WebpSheetWriter()), null, portrait, _ => Task.FromResult(true), ImageFiles.CleanPortrait);
        var last = 0.0;
        var d = await s.Generate(look, [1], Path.Combine(dir, "work"), (_, x) => last = x, default);
        Assert.Equal(1, last); Assert.False(d.HasPortrait); Assert.Single(d.Warnings); Assert.Equal(20, d.Clips.Count);

        var library = new CharacterStorage(Path.Combine(dir, "library"));
        var c = library.Save(d, "  Asha\n "); Assert.Equal("Asha", c.Name); Assert.False(Directory.Exists(d.Folder));
        var loaded = Assert.Single(library.Load()); Assert.Equal(look, loaded.Appearance);
        using var sheets = new SpriteSheetCache(library.FolderFor(c.Id), loaded);
        Assert.All(loaded.Clips.Keys, k => Assert.NotNull(sheets.Get(k)));
        Assert.True(Fixtures.Companion(loaded).Run(120).Position.X > 0);

        library.Rename(loaded, "Riya"); Assert.Equal("Riya", library.Load()[0].Name);
        library.Delete(loaded with { Id = "../library" }); Assert.Single(library.Load());
        library.Delete(loaded); Assert.False(Directory.Exists(library.FolderFor(c.Id)));
    }

    [Fact]
    public async Task AFailedClipLeavesNothingBehind()
    {
        var s = new CharacterGenerationService(new(new FakeWardrobe("walk"), new WebpSheetWriter()), null, null, _ => Task.FromResult(true), _ => null);
        await Assert.ThrowsAsync<GenerationException>(() => s.Generate(Appearance.Placeholder, null, dir, (_, _) => { }, default));
        Assert.Empty(Directory.EnumerateFileSystemEntries(dir));
    }

    [Theory]
    [InlineData("\"sheetExtension\": \"webp\"", "\"sheetExtension\": \"webp/../../x\"")]
    [InlineData("\"idle\": {", "\"../../../secret\": {")]
    [InlineData("\"width\": ", "\"width\": 99999")]
    [InlineData("\"frames\": ", "\"frames\": -")]
    [InlineData("\"height\": ", "\"height\": -")]
    [InlineData("\"walk\": ", "\"walk\": 9999")]
    [InlineData("\"kind\": \"custom\"", "\"kind\": \"builtIn\"")]
    public async Task TamperedCharactersAreIgnored(string from, string to)
    {
        var s = new CharacterGenerationService(new(new FakeWardrobe(), new WebpSheetWriter()), null, null, _ => Task.FromResult(true), _ => null);
        var library = new CharacterStorage(dir);
        var c = library.Save(await s.Generate(Appearance.Placeholder, null, Path.Combine(dir, "w"), (_, _) => { }, default), "A");
        var file = Path.Combine(library.FolderFor(c.Id), "character.json"); var text = File.ReadAllText(file); Assert.Contains(from, text);
        Assert.Contains(library.Load(), x => x.Id == c.Id);
        File.WriteAllText(file, text.Replace(from, to)); Assert.DoesNotContain(library.Load(), x => x.Id == c.Id);
        Assert.True(File.Exists(file));
    }

    [Fact]
    public void SettingsSurviveOldAndBrokenFiles()
    {
        var f = Path.Combine(dir, "s", "settings.json"); var store = new SettingsStorage(f); Assert.Equal(new(), store.Load());
        var s = new AppSettings { CharacterSize = 1.5, ActiveCharacterID = "luna", MovementFrequency = 0.5 }; store.Save(s); Assert.Equal(s, store.Load());
        File.WriteAllText(f, """{"characterSize": 99, "movementSpeed": "fast", "soundEnabled": true, "idleDuration": 1e999}""");
        var r = store.Load(); Assert.Equal((2, 1, true, 8), (r.CharacterSize, r.MovementSpeed, r.SoundEnabled, r.IdleDuration));
        File.WriteAllText(f, "nope"); Assert.Equal(new(), store.Load());
    }
}
