using System.Windows.Controls;
using DeskMate.Core;
using static DeskMate.App.Panel.Ui;

namespace DeskMate.App.Panel;

internal sealed class BehaviourPage : PanelPage
{
    public BehaviourPage(AppModel model) : base(model)
    {
        static string Amount(double x) => x < 0.05 ? "Never" : x < 0.7 ? "Seldom" : x < 1.5 ? "Normal" : "Often";
        Grid[] random =
        [
            (Grid)SliderRow("Activity frequency", null, 0.25, 3, () => S.ActivityFrequency, v => S = S with { ActivityFrequency = v }, x => x < 0.7 ? "Lazy" : x < 1.5 ? "Normal" : "Busy"),
            (Grid)SliderRow("Idle time between activities", null, 2, 60, () => S.IdleDuration, v => S = S with { IdleDuration = v }, x => $"about {(int)x} s"),
            (Grid)SliderRow("Movement frequency", "How often it walks, runs or climbs onto windows.", 0, 3, () => S.MovementFrequency, v => S = S with { MovementFrequency = v }, Amount),
            (Grid)SliderRow("Animation frequency", "How often it dances, waves and does other things in one place.", 0, 3, () => S.AnimationFrequency, v => S = S with { AnimationFrequency = v }, Amount),
        ];
        Follow(() => { foreach (var r in random) r.IsEnabled = S.RandomActivities; });

        var likes = new ContentControl { Focusable = false };
        string? shows = null;
        Follow(() =>
        {
            if (shows == S.ActiveCharacterID || Model.Active is not { } c) return;
            shows = c.Id;
            likes.Content = Section($"{c.Name}’s personality", [Text(c.Personality.Summary), .. c.Personality.Likes.Where(l => c.Supports(l.Key.State()))
                .OrderByDescending(l => l.Value).ThenBy(l => l.Key.Key(), StringComparer.Ordinal).Take(5).Select(l => Row(l.Key.Title(), null, new ProgressBar { Width = 160, Maximum = 3, Value = Math.Min(l.Value, 3) }))]);
        });

        Scroll(
            Section("Life of its own", [SwitchRow("Random activities", "When off, your character stays where it is until you ask it for something.", () => S.RandomActivities, v => S = S with { RandomActivities = v }), .. random]),
            Section("Movement",
                SliderRow("Movement speed", null, 0.5, 2, () => S.MovementSpeed, v => S = S with { MovementSpeed = v }, x => $"{x:0.0}×"),
                SwitchRow("Sit on windows", "Characters climb onto window edges, and fall when you close the window.", () => S.SitOnWindows, v => S = S with { SitOnWindows = v })),
            Section("Cursor",
                SwitchRow("React to the cursor", "Characters look at the cursor when it moves nearby.", () => S.CursorInteraction, v => S = S with { CursorInteraction = v }),
                SliderRow("Sensitivity", "How easily the cursor gets attention.", 0.25, 3, () => S.InteractionSensitivity, v => S = S with { InteractionSensitivity = v }, x => x < 0.7 ? "Calm" : x < 1.5 ? "Normal" : "Curious")),
            likes);
    }
}
