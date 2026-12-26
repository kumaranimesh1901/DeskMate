using DeskMate.App.Desktop;
using DeskMate.Core;

namespace DeskMate.App;

/// <summary>The menu shown by a right click on the character, also used beside the clock.</summary>
internal static class CharacterMenu
{
    /// <summary>Title and glyph in Windows' own icon font.</summary>
    public static readonly IReadOnlyList<(Activity Activity, string Title, string Glyph)> Actions =
    [
        (Activity.Sit, "Sit", "\uE77B"), (Activity.Stroll, "Walk", "\uE805"), (Activity.Dance, "Dance", "\uE8D6"), (Activity.Sleep, "Sleep", "\uE708"),
        (Activity.Work, "Work", "\uE7F8"), (Activity.Eat, "Eat", "\uED56"), (Activity.Wave, "Wave", "\uE76E"), (Activity.Jump, "Jump", "\uE74A"),
    ];
    /// <summary>Extra actions some characters have.</summary>
    public static readonly IReadOnlyList<(Activity Activity, string Title, string Glyph)> Extras =
    [
        (Activity.Run, "Run", "\uE945"), (Activity.Perch, "Sit on a Window", "\uE737"), (Activity.Game, "Play a Game", "\uE7FC"), (Activity.Read, "Read", "\uE736"),
        (Activity.Sing, "Sing", "\uE720"), (Activity.Play, "Play Ball", "\uE95E"), (Activity.Float, "Float", "\uE753"),
    ];

    public static string Title(this Activity a) => Actions.Concat(Extras).FirstOrDefault(x => x.Activity == a).Title ?? "Look Around";

    public static IEnumerable<(Activity Activity, string Title, string Glyph)> ExtrasOf(DeskCharacter? c) => Extras.Where(x => c?.Supports(x.Activity.State()) ?? false);

    public static IReadOnlyList<MenuEntry> Items(AppModel m)
    {
        var s = m.Settings;
        MenuEntry Do((Activity Activity, string Title, string) x) => new(x.Title, () => m.Perform(x.Activity));
        return
        [
            new("Change Character", Children: [.. m.Characters.Select(c => new MenuEntry(c.Name, () => m.Select(c), c.Id == s.ActiveCharacterID))]),
            new("Change Action", Children: [.. Actions.Select(Do), MenuEntry.Separator, .. ExtrasOf(m.Active).Select(Do)]),
            MenuEntry.Separator,
            .. Actions.Where(x => x.Activity is Activity.Dance or Activity.Sit or Activity.Sleep).Select(Do),
            new("Follow Cursor", () => m.SetFollowsCursor(!m.FollowsCursor), m.FollowsCursor),
            MenuEntry.Separator,
            new("Create Character…", () => m.OpenPanel(PanelSection.Create)),
            new("Settings…", () => m.OpenPanel(PanelSection.Settings)),
            MenuEntry.Separator,
            new("Pause Animation", () => m.Settings = m.Settings with { Paused = !m.Settings.Paused }, s.Paused),
            s.Hidden ? new("Show Character", () => m.Settings = m.Settings with { Hidden = false }) : new("Hide Character", () => m.Settings = m.Settings with { Hidden = true }),
            new("Quit DeskMate", m.Quit),
        ];
    }

    public static IReadOnlyList<MenuEntry> TrayItems(AppModel m) => [new("Open DeskMate", () => m.OpenPanel(null)), MenuEntry.Separator, .. Items(m)];
}
