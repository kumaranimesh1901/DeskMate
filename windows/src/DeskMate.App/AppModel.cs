using System.IO;
using System.Windows.Threading;
using DeskMate.App.Creation;
using DeskMate.App.Desktop;
using DeskMate.App.Services;
using DeskMate.Core;

namespace DeskMate.App;

internal enum PanelSection { Characters, Create, Actions, Behaviour, Settings, About }

/// <summary>Shared state between the control panel, the menus and the desktop.</summary>
internal sealed class AppModel
{
    private readonly CharacterStorage library;
    private readonly SettingsStorage file;
    private readonly DispatcherTimer save = new() { Interval = TimeSpan.FromMilliseconds(600) };
    private List<DeskCharacter> characters;
    private AppSettings settings;

    public bool IsFirstLaunch { get; }
    public SecretStore Secrets { get; init; } = new();
    public StartupItem Startup { get; init; } = new();
    public CreationModel Creation { get; }
    public UpdateModel Updates { get; }
    public DesktopController? Desktop { get; set; }
    public Action<PanelSection?> OpenPanel { get; set; } = _ => { };
    public Action Quit { get; set; } = () => { };
    /// <summary>Shows a problem to the user.</summary>
    public Action<string> Tell { get; set; } = _ => { };
    /// <summary>Something that the panel shows has changed.</summary>
    public event Action Changed = () => { };
    public bool FollowsCursor { get; private set; }

    public AppModel()
    {
        file = new(Path.Combine(AppPaths.Data, "settings.json"));
        library = new(Path.Combine(AppPaths.Data, "Characters"));
        IsFirstLaunch = !file.Exists;
        // A hidden or paused character after a restart looks like a broken app.
        settings = file.Load() with { Hidden = false, Paused = false };
        characters = [.. Cast.Load(AppPaths.Characters), .. library.Load()];
        if (Active is null && characters.Count > 0) settings = settings with { ActiveCharacterID = characters[0].Id };
        CharacterGenerationService.ClearDrafts(AppPaths.Drafts);
        save.Tick += (_, _) => SaveNow();
        Creation = new(this);
        Updates = new(this);
    }

    public IReadOnlyList<DeskCharacter> Characters => characters;
    public DeskCharacter? Active => characters.Find(c => c.Id == settings.ActiveCharacterID);
    public string FolderOf(DeskCharacter c) => c.Kind == CharacterKind.BuiltIn ? Path.Combine(AppPaths.Characters, c.Id) : library.FolderFor(c.Id);

    // ---- Settings ----

    public AppSettings Settings
    {
        get => settings;
        set
        {
            if (value == settings) return;
            var old = settings;
            settings = value;
            if (old.ActiveCharacterID != value.ActiveCharacterID) FollowsCursor = false;
            Desktop?.SettingsChanged(old);
            // Sliders change many times a second; write once they rest.
            save.Stop(); save.Start();
            Changed();
        }
    }

    public void SaveNow()
    {
        save.Stop();
        try { file.Save(settings); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Tell($"Settings could not be saved. {e.Message}"); }
    }

    public void NotifyChanged() => Changed();

    // ---- Characters ----

    public void Select(DeskCharacter c) => Settings = settings with { ActiveCharacterID = c.Id, Hidden = false };

    public void Save(CharacterDraft draft, string name)
    {
        var c = library.Save(draft, name);
        characters = [.. characters, c];
        Select(c);
    }

    public void Rename(DeskCharacter c, string name)
    {
        try { var renamed = library.Rename(c, name); characters = [.. characters.Select(x => x.Id == c.Id ? renamed : x)]; Changed(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Tell($"{c.Name} could not be renamed. {e.Message}"); }
    }

    public void Delete(DeskCharacter c)
    {
        if (c.Kind != CharacterKind.Custom) return;
        if (c.Id == settings.ActiveCharacterID) Settings = settings with { ActiveCharacterID = characters[0].Id };
        try { library.Delete(c); characters = [.. characters.Where(x => x.Id != c.Id)]; Changed(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Tell($"{c.Name} could not be deleted. {e.Message}"); }
    }

    /// <summary>Photo characters, settings, API keys and the startup entry. The built-in characters stay.</summary>
    public void DeleteEverything()
    {
        Creation.Reset();
        CharacterGenerationService.ClearDrafts(AppPaths.Drafts);
        Settings = new();
        try
        {
            library.DeleteAll();
            characters = [.. characters.Where(c => c.Kind == CharacterKind.BuiltIn)];
            Secrets.RemoveAll();
            Startup.Set(false);
            Changed();
            Tell("Your characters, settings and API keys were deleted from this PC.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception) { Changed(); Tell($"Not everything could be deleted. {e.Message}"); }
    }

    // ---- Actions ----

    public void Perform(Activity a)
    {
        FollowsCursor = false;
        Settings = settings with { Hidden = false, Paused = false };
        Desktop?.Perform(a);
        Changed();
    }

    public void SetFollowsCursor(bool on)
    {
        FollowsCursor = on;
        if (on) Settings = settings with { Hidden = false, Paused = false };
        Desktop?.SetFollowsCursor(on);
        Changed();
    }
}
