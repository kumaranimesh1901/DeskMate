using System.Text.Json;
using System.Text.RegularExpressions;

namespace DeskMate.Core;

/// <summary>The library of photo characters on this PC: one folder each, with character.json and the sprite sheets.</summary>
public sealed partial class CharacterStorage(string root)
{
    public string FolderFor(string id) => Guid.TryParseExact(id, "D", out _) ? Path.Combine(root, id) : throw new ArgumentException("Not a character of the library.", nameof(id));

    public DeskCharacter Save(CharacterDraft draft, string name)
    {
        var c = new DeskCharacter
        {
            Id = Guid.NewGuid().ToString("D"), Name = Clean(name), Tagline = "Made from your photo", Kind = CharacterKind.Custom, AccentHex = draft.Appearance.Top.Hex[1..],
            Personality = Cast.Shared.CustomPersonality, Locomotion = Cast.Shared.CustomLocomotion, Clips = draft.Clips, SheetExtension = draft.SheetExtension,
            Appearance = draft.Appearance, CreatedAt = DateTimeOffset.UtcNow,
        };
        try
        {
            Directory.CreateDirectory(root);
            Write(c, draft.Folder);
            Directory.Move(draft.Folder, FolderFor(c.Id));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { throw GenerationException.CannotWrite(e.Message); }
        return c;
    }

    /// <summary>Damaged entries are skipped, never deleted.</summary>
    public IReadOnlyList<DeskCharacter> Load()
    {
        if (!Directory.Exists(root)) return [];
        try { return [.. Directory.EnumerateDirectories(root).Select(Read).OfType<DeskCharacter>().OrderBy(c => c.CreatedAt ?? DateTimeOffset.MinValue)]; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return []; }
    }

    private static DeskCharacter? Read(string folder)
    {
        try
        {
            var file = new FileInfo(Path.Combine(folder, "character.json"));
            if (!file.Exists || file.Length > 1_000_000) return null;
            var c = JsonSerializer.Deserialize<DeskCharacter>(File.ReadAllBytes(file.FullName), Json.Options);
            // Names from the file become paths, so only plain ones are accepted.
            return c is not null && c.Id == Path.GetFileName(folder) && Guid.TryParseExact(c.Id, "D", out _) && c.Kind == CharacterKind.Custom
                && c.SheetExtension is "webp" or "png" && IsSane(c) && c.Clips.ContainsKey("idle")
                && c.Clips.All(p => ClipName().IsMatch(p.Key) && p.Value.IsSane && File.Exists(Path.Combine(folder, $"{p.Key}.{c.SheetExtension}")))
                ? c with { Name = Clean(c.Name) } : null;
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException or ArgumentException or NotSupportedException or NullReferenceException) { return null; }
    }

    public DeskCharacter Rename(DeskCharacter c, string name)
    {
        c = c with { Name = Clean(name) };
        Write(c, FolderFor(c.Id));
        return c;
    }

    /// <summary>Removes the character with all its files, the portrait included.</summary>
    public void Delete(DeskCharacter c)
    {
        if (c.Kind != CharacterKind.Custom || !Guid.TryParseExact(c.Id, "D", out _)) return;      // never outside the library
        if (Directory.Exists(FolderFor(c.Id))) Directory.Delete(FolderFor(c.Id), recursive: true);
    }

    /// <summary>Removes every photo character, also ones that no longer load.</summary>
    public void DeleteAll() { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }

    /// <summary>The numbers in character.json steer the engine, so none of them is trusted.</summary>
    private static bool IsSane(DeskCharacter c) =>
        c.Height is >= 20 and <= 1000 && c.Locomotion is { Walk: >= 1 and <= 2000, Run: >= 1 and <= 2000 }
        && c.Personality is { Patience: >= 0.01 and <= 100, Talkativeness: >= 0.01 and <= 100, Pace: >= 0.01 and <= 100 } p && p.Likes.Values.All(v => v is >= 0 and <= 1000);

    private static void Write(DeskCharacter c, string folder) => AtomicFile.Write(Path.Combine(folder, "character.json"), JsonSerializer.SerializeToUtf8Bytes(c, Json.Options));

    private static string Clean(string s)
    {
        var t = new string([.. s.Where(ch => !char.IsControl(ch))]).Trim();
        return t.Length == 0 ? "My character" : t.Length > 40 ? t[..40] : t;
    }

    [GeneratedRegex(@"\A[a-z_]{1,24}\z")] private static partial Regex ClipName();
}

public sealed class SettingsStorage(string file)
{
    public bool Exists => File.Exists(file);

    public AppSettings Load()
    {
        try { return AppSettings.Read(File.ReadAllBytes(file)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return new(); }
    }

    public void Save(AppSettings s)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        AtomicFile.Write(file, JsonSerializer.SerializeToUtf8Bytes(s, Json.Options));
    }
}

internal static class AtomicFile
{
    /// <summary>Writes beside the file first, so that a crash never leaves half a file.</summary>
    public static void Write(string file, byte[] data)
    {
        var temporary = file + ".new";
        File.WriteAllBytes(temporary, data);
        File.Move(temporary, file, overwrite: true);
    }
}
