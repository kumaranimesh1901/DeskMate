using System.Security.Cryptography;

namespace DeskMate.Core;

/// <param name="CanInstall">Signed with the key in this app and made for this computer. Otherwise only the website is offered.</param>
public sealed record AvailableUpdate(UpdateManifest Manifest, UpdateManifest.Package? Package, bool CanInstall);

public sealed class UpdateException(string message) : Exception(message);

/// <summary>
/// Finds, downloads and verifies new versions.
///
/// HTTPS alone is not trusted. A version is only installed when its manifest carries a valid signature, is newer than
/// the running version, and the downloaded installer has exactly the signed size and SHA-256. Addresses are fixed in the
/// app and never taken from a download.
/// </summary>
public sealed class UpdateService(HttpClient http, UpdateSignature signature, Version current, string architecture, Version windows, string folder)
{
    public const string Website = "https://deskmate-c9r.pages.dev/download/";
    private const string Latest = "https://github.com/kumaranimesh1901/DeskMate/releases/latest/download/";
    private static string Address(string version, string file) => $"https://github.com/kumaranimesh1901/DeskMate/releases/download/v{version}/{file}";

    /// <summary>A client for GitHub's download servers. Follows their redirects, but never from https to http.</summary>
    public static HttpClient CreateClient() =>
        new(new SocketsHttpHandler { UseCookies = false, MaxAutomaticRedirections = 4, ConnectTimeout = TimeSpan.FromSeconds(20) }) { Timeout = TimeSpan.FromMinutes(20), DefaultRequestHeaders = { { "User-Agent", "DeskMate" } } };

    /// <summary>Returns null when this is the newest version.</summary>
    public async Task<AvailableUpdate?> Check(CancellationToken stop)
    {
        var data = await Get("update.json", 200_000, stop).ConfigureAwait(false);
        if (data is null) return null;                                      // the newest release has no Windows files
        var m = UpdateManifest.Parse(data) ?? throw new UpdateException("The information about the newest version is damaged.");
        if (m.Number <= current) return null;                               // also refuses to go back to an older version
        var trusted = false;
        if (signature.HasKey)
        {
            var sig = await Get("update.json.sig", 1_000, stop).ConfigureAwait(false);
            if (sig is null || !signature.IsValid(data, sig)) throw new UpdateException("A newer version was announced, but its signature is not valid, so DeskMate ignored it.");
            trusted = true;
        }
        var package = m.Windows.GetValueOrDefault(architecture);
        if (package is null) return null;
        return new(m, package, trusted && windows >= System.Version.Parse(m.MinimumWindows));
    }

    private async Task<byte[]?> Get(string file, int limit, CancellationToken stop)
    {
        using var r = await http.GetAsync(Latest + file, HttpCompletionOption.ResponseHeadersRead, stop).ConfigureAwait(false);
        if (r.StatusCode == System.Net.HttpStatusCode.NotFound) return null;
        r.EnsureSuccessStatusCode();
        await using var s = await r.Content.ReadAsStreamAsync(stop).ConfigureAwait(false);
        var buffer = new byte[limit + 1];
        var n = await s.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, stop).ConfigureAwait(false);
        return n <= limit ? buffer[..n] : throw new UpdateException("The information about the newest version is damaged.");
    }

    /// <summary>
    /// Downloads and verifies the installer. The returned file stays open for reading only, so nobody can swap it
    /// between this check and the start of the installer.
    /// </summary>
    public async Task<FileStream> Download(AvailableUpdate update, Action<double> progress, CancellationToken stop)
    {
        if (!update.CanInstall || update.Package is not { } p) throw new UpdateException("This version can only be installed from the website.");
        Clean();
        Directory.CreateDirectory(folder);
        string partial = Path.Combine(folder, p.Name + ".part"), final = Path.Combine(folder, p.Name);
        try
        {
            using (var r = await http.GetAsync(Address(update.Manifest.Version, p.Name), HttpCompletionOption.ResponseHeadersRead, stop).ConfigureAwait(false))
            {
                r.EnsureSuccessStatusCode();
                await using var from = await r.Content.ReadAsStreamAsync(stop).ConfigureAwait(false);
                await using var to = new FileStream(partial, FileMode.Create, FileAccess.Write, FileShare.None);
                var buffer = new byte[128 * 1024];
                long done = 0;
                for (int n; (n = await from.ReadAsync(buffer, stop).ConfigureAwait(false)) > 0;)
                {
                    done += n;
                    if (done > p.Size) throw new UpdateException("The download is larger than it should be, so DeskMate deleted it.");
                    await to.WriteAsync(buffer.AsMemory(0, n), stop).ConfigureAwait(false);
                    progress((double)done / p.Size);
                }
                if (done != p.Size) throw new UpdateException("The download stopped early. Please try again.");
            }
            File.Move(partial, final, overwrite: true);
            var file = new FileStream(final, FileMode.Open, FileAccess.Read, FileShare.Read);
            var hash = Convert.ToHexStringLower(await SHA256.HashDataAsync(file, stop).ConfigureAwait(false));
            if (CryptographicOperations.FixedTimeEquals(System.Text.Encoding.ASCII.GetBytes(hash), System.Text.Encoding.ASCII.GetBytes(p.Sha256))) return file;
            await file.DisposeAsync().ConfigureAwait(false);
            throw new UpdateException("The download does not match its checksum, so DeskMate deleted it.");
        }
        catch { Clean(); throw; }
    }

    /// <summary>Removes finished and broken downloads.</summary>
    public void Clean()
    {
        try { if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
