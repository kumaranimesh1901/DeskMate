namespace DeskMate.Core;

/// <summary>A generated character that has not been approved yet. Its files are in a temporary folder.</summary>
public sealed record CharacterDraft(Appearance Appearance, IReadOnlyDictionary<string, ClipInfo> Clips, string SheetExtension, string Folder, bool HasPortrait, IReadOnlyList<string> Warnings);

/// <summary>Photo in, animated character out. Every step says honestly when it fell back to something simpler.</summary>
/// <param name="mayUpload">Asks the person before a photo leaves the PC. Gets the name of the server.</param>
/// <param name="checkPortrait">Decodes a downloaded portrait and returns a clean copy of it, or null when it is not a proper image.</param>
public sealed class CharacterGenerationService(AnimationAssetService assets, ClaudeAppearanceService? claude, PortraitService? portrait, Func<string, Task<bool>> mayUpload, Func<byte[], byte[]?> checkPortrait)
{
    /// <summary>Reads the photo. If Claude is on but fails, the reading on this PC is used and a note says why.</summary>
    public async Task<PhotoReading> Read(byte[] jpeg, Func<Task<PhotoReading>> onDevice, CancellationToken stop)
    {
        if (claude is null) return await onDevice().ConfigureAwait(false);
        if (!await mayUpload(ClaudeAppearanceService.Host).ConfigureAwait(false))
        {
            var local = await onDevice().ConfigureAwait(false);
            return local with { Notes = ["The photo was not sent to Claude. It was read on this PC.", .. local.Notes] };
        }
        try { return await claude.Read(jpeg, stop).ConfigureAwait(false); }
        catch (Exception e) when (e is GenerationException or HttpRequestException)
        {
            var r = await onDevice().ConfigureAwait(false);
            return r with { Notes = [$"Claude could not read the photo, so this uses the reading on this PC. {e.Message}", .. r.Notes] };
        }
    }

    /// <summary>Removes drafts that were left behind, for example when the app was closed before saving.</summary>
    public static void ClearDrafts(string workFolder)
    {
        try { foreach (var f in Directory.Exists(workFolder) ? Directory.GetDirectories(workFolder, "draft-*") : []) Directory.Delete(f, recursive: true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    public async Task<CharacterDraft> Generate(Appearance a, byte[]? jpeg, string workFolder, Action<string, double> progress, CancellationToken stop)
    {
        var folder = Path.Combine(workFolder, "draft-" + Guid.NewGuid());
        try
        {
            Directory.CreateDirectory(folder);
            var warnings = new List<string>();
            var painted = false;
            if (portrait is not null && jpeg is not null && portrait.Host is { } host && !await mayUpload(host).ConfigureAwait(false))
                warnings.Add("No portrait was painted, because the photo was not sent.");
            else if (portrait is not null && jpeg is not null)
            {
                progress("Painting the portrait", 0);
                try
                {
                    var image = checkPortrait(await portrait.Paint(jpeg, a, stop).ConfigureAwait(false)) ?? throw GenerationException.BadResponse("The image service");
                    await File.WriteAllBytesAsync(Path.Combine(folder, "portrait.png"), image, stop).ConfigureAwait(false);
                    painted = true;
                }
                catch (Exception e) when (e is GenerationException or HttpRequestException) { warnings.Add($"No portrait was painted. {e.Message}"); }
            }
            progress("Animating", 0);
            var clips = await assets.Build(a, folder, x => progress("Animating", x), stop).ConfigureAwait(false);
            return new(a, clips, assets.Extension, folder, painted, warnings);
        }
        catch (Exception e)
        {
            try { Directory.Delete(folder, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            if (e is IOException or UnauthorizedAccessException) throw GenerationException.CannotWrite(e.Message);
            throw;
        }
    }
}
