using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DeskMate.Core;

/// <summary>
/// Describes the newest version. The release workflow signs this file, so version, file names and checksums belong
/// together and cannot be mixed from different releases.
/// </summary>
public sealed partial record UpdateManifest
{
    public sealed record Package(string Name, long Size, string Sha256);

    public string Version { get; init; } = "";
    public string Published { get; init; } = "";
    public string MinimumWindows { get; init; } = "10.0.17763";
    public string Notes { get; init; } = "";
    /// <summary>By architecture: "x64", "arm64".</summary>
    public IReadOnlyDictionary<string, Package> Windows { get; init; } = new Dictionary<string, Package>();

    public Version Number => System.Version.Parse(Version);

    /// <summary>Reads the file and rejects anything that is not exactly what the workflow writes.</summary>
    public static UpdateManifest? Parse(byte[] json)
    {
        if (json.Length > 200_000) return null;
        try
        {
            var m = JsonSerializer.Deserialize<UpdateManifest>(json, Json.Options);
            return m is not null && VersionText().IsMatch(m.Version) && System.Version.TryParse(m.MinimumWindows, out _)
                && m.Windows.All(p => p.Value.Name == $"DeskMate-{m.Version}-{p.Key}.exe" && p.Key is "x64" or "arm64" && p.Value.Size is > 0 and < 500_000_000 && Checksum().IsMatch(p.Value.Sha256)) ? m : null;
        }
        catch (Exception e) when (e is JsonException or NotSupportedException or NullReferenceException) { return null; }
    }

    [GeneratedRegex(@"\A\d{1,4}\.\d{1,4}\.\d{1,4}\z")] private static partial Regex VersionText();
    [GeneratedRegex(@"\A[0-9a-f]{64}\z")] private static partial Regex Checksum();
}

/// <summary>Checks that a manifest was signed with DeskMate's release key (ECDSA P-256 with SHA-256).</summary>
public sealed class UpdateSignature
{
    private readonly IReadOnlyList<ECDsa> keys;

    /// <param name="pem">One or more public keys. More than one allows a change of key. Other text is ignored.</param>
    public UpdateSignature(string pem)
    {
        var found = new List<ECDsa>();
        for (var rest = pem.AsSpan(); PemEncoding.TryFind(rest, out var f); rest = rest[f.Location.End..])
        {
            if (!rest[f.Label].SequenceEqual("PUBLIC KEY")) continue;
            var k = ECDsa.Create();
            k.ImportFromPem(rest[f.Location]);
            if (k.KeySize == 256) found.Add(k);
        }
        keys = found;
    }

    /// <summary>The key built into this app, from shared/update-key.pem.</summary>
    public static UpdateSignature BuiltIn()
    {
        using var s = typeof(UpdateSignature).Assembly.GetManifestResourceStream("update-key.pem");
        return new(s is null ? "" : new StreamReader(s, Encoding.UTF8).ReadToEnd());
    }

    /// <summary>Without a key, DeskMate can tell that there is a new version but never installs it.</summary>
    public bool HasKey => keys.Count > 0;

    public bool IsValid(byte[] data, byte[] signatureText)
    {
        var signature = new byte[128];
        return Convert.TryFromBase64String(Encoding.ASCII.GetString(signatureText).Trim(), signature, out var n)
            && keys.Any(k => k.VerifyData(data, signature.AsSpan(0, n), HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence));
    }
}
