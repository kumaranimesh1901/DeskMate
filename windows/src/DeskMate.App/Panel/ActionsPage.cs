using System.Windows;
using System.Windows.Controls;
using DeskMate.Core;
using static DeskMate.App.Panel.Ui;

namespace DeskMate.App.Panel;

internal sealed class ActionsPage : PanelPage
{
    private readonly WrapPanel basic = new(), extra = new();
    private string? shows;

    public ActionsPage(AppModel model) : base(model)
    {
        var intro = Text("", "Quiet");
        foreach (var a in CharacterMenu.Actions) basic.Children.Add(Tile(a));
        Follow(() =>
        {
            intro.Text = $"Ask {Model.Active?.Name ?? "your character"} to do something.";
            if (shows == S.ActiveCharacterID) return;
            shows = S.ActiveCharacterID;
            extra.Children.Clear();
            foreach (var a in CharacterMenu.ExtrasOf(Model.Active)) extra.Children.Add(Tile(a));
        });
        Scroll(intro, basic, Column(12, Text("More", "Subheading"), extra),
            Section("", SwitchRow("Follow the cursor", null, () => Model.FollowsCursor, Model.SetFollowsCursor), SwitchRow("Pause animation", null, () => S.Paused, v => S = S with { Paused = v })),
            Text("You can also right-click the character, drag it, or click it to say hello.", "Quiet"));
    }

    private Button Tile((Activity Activity, string Title, string Glyph) a)
    {
        var words = Text(a.Title); words.HorizontalAlignment = HorizontalAlignment.Center;
        var b = new Button { Width = 144, Margin = new(0, 0, 12, 12), Content = Column(10, Glyph(a.Glyph, 26), words) }.Styled("Tile").Named(a.Title);
        b.Click += (_, _) => Model.Perform(a.Activity);
        return b;
    }
}
