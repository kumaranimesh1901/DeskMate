using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DeskMate.Core;

namespace DeskMate.Core.Tests;

public sealed class UpdateTests : IDisposable
{
    /// <summary>Answers like GitHub, from memory.</summary>
    private sealed class FakeGitHub : HttpMessageHandler
    {
        public Dictionary<string, byte[]> Files { get; } = [];
        public List<string> Asked { get; } = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken stop)
        {
            Asked.Add(r.RequestUri!.ToString());
            return Task.FromResult(Files.TryGetValue(r.RequestUri.Segments[^1], out var b) ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(b) } : new(HttpStatusCode.NotFound));
        }
    }

    private readonly string dir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
    private readonly ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private readonly FakeGitHub github = new();
    private readonly byte[] installer = RandomNumberGenerator.GetBytes(300_000);
    public void Dispose() { if (Directory.Exists(dir)) Directory.Delete(dir, true); }

    private void Publish(string version, ECDsa? signer = null, Func<string, string>? tamper = null, string? minimum = null)
    {
        var m = new UpdateManifest
        {
            Version = version, Published = "2026-12-27", Notes = "New", MinimumWindows = minimum ?? "10.0.17763",
            Windows = new Dictionary<string, UpdateManifest.Package> { ["x64"] = new($"DeskMate-{version}-x64.exe", installer.Length, Convert.ToHexStringLower(SHA256.HashData(installer))) },
        };
        var json = JsonSerializer.SerializeToUtf8Bytes(m, Json.Options);
        github.Files["update.json.sig"] = Encoding.ASCII.GetBytes(Convert.ToBase64String((signer ?? key).SignData(json, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence)) + "\n");
        github.Files["update.json"] = tamper is null ? json : Encoding.UTF8.GetBytes(tamper(Encoding.UTF8.GetString(json)));
        github.Files[$"DeskMate-{version}-x64.exe"] = installer;
    }

    private UpdateService Service(string current = "1.1.0", bool withKey = true, string architecture = "x64") =>
        new(new HttpClient(github), new(withKey ? key.ExportSubjectPublicKeyInfoPem() : ""), Version.Parse(current), architecture, new(10, 0, 19045), dir);

    [Fact]
    public async Task ASignedNewerVersionIsDownloadedAndVerified()
    {
        Publish("1.2.0"); var s = Service();
        var u = (await s.Check(default))!; Assert.True(u.CanInstall);
        var last = 0.0;
        await using (var f = await s.Download(u, x => last = x, default))
        {
            Assert.Equal(1, last); Assert.Equal(installer, File.ReadAllBytes(f.Name));
            // Nobody can replace the verified file while it waits to be started.
            if (OperatingSystem.IsWindows()) Assert.ThrowsAny<IOException>(() => File.WriteAllText(f.Name, "x"));
        }
        s.Clean(); Assert.False(Directory.Exists(dir));
        Assert.All(github.Asked, a => Assert.StartsWith("https://github.com/kumaranimesh1901/DeskMate/releases/", a));
    }

    [Theory, InlineData("1.1.0"), InlineData("1.0.9"), InlineData("0.9.0")]
    public async Task SameAndOlderVersionsAreIgnored(string v) { Publish(v); Assert.Null(await Service().Check(default)); }

    [Fact]
    public async Task AnotherKeyOrChangedTextIsRefused()
    {
        Publish("1.2.0", signer: ECDsa.Create(ECCurve.NamedCurves.nistP256)); await Assert.ThrowsAsync<UpdateException>(() => Service().Check(default));
        Publish("1.2.0", tamper: t => t.Replace("\"New\"", "\"Now\"")); await Assert.ThrowsAsync<UpdateException>(() => Service().Check(default));
        Publish("1.2.0"); github.Files.Remove("update.json.sig"); await Assert.ThrowsAsync<UpdateException>(() => Service().Check(default));
    }

    [Theory]
    [InlineData("\"1.2.0\"", "\"1.2.0; calc\"")]
    [InlineData("DeskMate-1.2.0-x64.exe", "../evil.exe")]
    [InlineData("\"x64\"", "\"../x64\"")]
    [InlineData("{", "")]
    public async Task OddManifestsAreRefusedEvenWithoutAKey(string from, string to)
    {
        Publish("1.2.0", tamper: t => t.Replace(from, to)); await Assert.ThrowsAsync<UpdateException>(() => Service(withKey: false).Check(default));
    }

    [Fact]
    public async Task WithoutAKeyItOnlyPointsToTheWebsite()
    {
        Publish("1.2.0"); var s = Service(withKey: false);
        var u = (await s.Check(default))!; Assert.False(u.CanInstall);
        await Assert.ThrowsAsync<UpdateException>(() => s.Download(u, _ => { }, default)); Assert.DoesNotContain(github.Asked, a => a.EndsWith(".exe"));
    }

    [Fact]
    public async Task ChangedShortenedOrEndlessInstallersAreDeleted()
    {
        Publish("1.2.0"); var s = Service(); var u = (await s.Check(default))!;
        var changed = (byte[])installer.Clone(); changed[1000] ^= 1;
        foreach (var bad in new[] { changed, installer[..1000], [.. installer, 1] })
        {
            github.Files["DeskMate-1.2.0-x64.exe"] = bad;
            await Assert.ThrowsAsync<UpdateException>(() => s.Download(u, _ => { }, default)); Assert.False(Directory.Exists(dir));
        }
    }

    [Fact]
    public async Task NothingForThisComputer()
    {
        Publish("1.2.0"); Assert.Null(await Service(architecture: "arm64").Check(default));
        Publish("1.2.0", minimum: "10.0.26100"); Assert.False((await Service().Check(default))!.CanInstall);
        github.Files.Clear(); Assert.Null(await Service().Check(default));
    }
}
