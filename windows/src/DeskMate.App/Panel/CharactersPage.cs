using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using DeskMate.Core;
using DeskMate.Rendering;
using static DeskMate.App.Panel.Ui;

namespace DeskMate.App.Panel;

internal sealed class CharactersPage : PanelPage
{
    private readonly WrapPanel builtIn = new(), mine = new();
    private readonly TextBlock empty = Text("Turn a photo into a character. It will appear here.", "Quiet");
    private object? shows;

    public CharactersPage(AppModel model, Action create) : base(model)
    {
        Scroll(builtIn, Column(12, Sides(Text("Your characters", "Subheading"), Button("Create", create)), empty, mine));
        Follow(Refresh);
    }

    private void Refresh()
    {
        var now = string.Join('|', Model.Characters.Select(c => c.Id + c.Name)) + S.ActiveCharacterID;
        if (now.Equals(shows)) return;
        // Keeps the keyboard focus on the same card after it was chosen.
        var focused = (Keyboard.FocusedElement as FrameworkElement)?.Tag;
        shows = now;
        builtIn.Children.Clear(); mine.Children.Clear();
        foreach (var c in Model.Characters)
        {
            var card = Card(c);
            (c.Kind == CharacterKind.BuiltIn ? builtIn : mine).Children.Add(card);
            if (c.Id.Equals(focused)) card.Loaded += (_, _) => ((Grid)card.Content).Children.OfType<Button>().First().Focus();
        }
        empty.Visibility = mine.Children.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private SpriteSheet? ClipOf(DeskCharacter c, string clip) => c.Clips.TryGetValue(clip, out var i) ? SpriteSheet.Load(Path.Combine(Model.FolderOf(c), $"{clip}.{c.SheetExtension}"), i) : null;

    /// <summary>On hover, the character shows its favourite activity.</summary>
    private static string Favourite(DeskCharacter c) =>
        c.Personality.Likes.Where(l => c.Supports(l.Key.State()) && l.Key is not (Activity.Stroll or Activity.LookAround or Activity.Perch or Activity.Sleep))
            .OrderByDescending(l => l.Value).ThenBy(l => l.Key.Key(), StringComparer.Ordinal).Select(l => l.Key.State().Clip()).FirstOrDefault() ?? "idle";

    private ContentControl Card(DeskCharacter c)
    {
        var active = c.Id == S.ActiveCharacterID;
        var tint = Accent(c);
        var sprite = new SpriteView(0.5, () => ClipOf(c, "idle")) { VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center };
        TextBlock Middle(TextBlock t) { t.HorizontalAlignment = HorizontalAlignment.Center; t.TextTrimming = TextTrimming.CharacterEllipsis; t.TextWrapping = TextWrapping.NoWrap; return t; }
        var stage = new Grid { Height = 164, ClipToBounds = true, Children = { sprite } };
        if (active) stage.Children.Add(Line(5, Glyph("\uE73E", 12), Text("Active", "Small")).With(l => { l.VerticalAlignment = VerticalAlignment.Top; l.HorizontalAlignment = HorizontalAlignment.Left; }));

        var button = new Button
        {
            Tag = c.Id, Width = 224, BorderThickness = new(active ? 2.5 : 1), Padding = new(active ? 10.5 : 12),
            Content = Column(3, stage, Middle(Text(c.Name, "Subheading")), Middle(Text(c.Tagline, "Small")), Middle(Text(c.Personality.Summary, "Small"))),
            ToolTip = c.Personality.Summary,
        }.Styled("Tile").Named($"{c.Name}, {c.Tagline}{(active ? ", active" : "")}");
        button.Background = new LinearGradientBrush(((SolidColorBrush)Brush(tint)).Color with { A = 77 }, ((SolidColorBrush)Brush(tint)).Color with { A = 18 }, 90);
        if (active) button.BorderBrush = Brush(tint);
        button.Click += (_, _) => Model.Select(c);
        button.MouseEnter += (_, _) => sprite.Set(ClipOf(c, Favourite(c)) ?? ClipOf(c, "idle"));
        button.MouseLeave += (_, _) => { if (sprite.IsLoaded) sprite.Set(ClipOf(c, "idle")); };

        var all = new Grid { Margin = new(0, 0, 14, 14), Children = { button } };
        if (c.Kind == CharacterKind.Custom)
        {
            MenuItem Item(string t, Action a) { var m = new MenuItem { Header = t }; m.Click += (_, _) => a(); return m; }
            ContextMenu Menu() => new() { Items = { Item("Put on Desktop", () => Model.Select(c)), Item("Rename…", () => Rename(c)), Item("Delete…", () => Delete(c)) } };
            button.ContextMenu = Menu();
            var more = new Button { Content = Glyph("\uE712"), Padding = new(6), Margin = new(8), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top }.Named($"More for {c.Name}");
            more.Click += (_, _) => { var m = Menu(); m.PlacementTarget = more; m.IsOpen = true; };
            all.Children.Add(more);
        }
        return new() { Content = all, Focusable = false };
    }

    private void Rename(DeskCharacter c) { if (Dialogs.AskForText(Window.GetWindow(this), "Rename character", "Rename", c.Name) is { } n) Model.Rename(c, n); }

    private void Delete(DeskCharacter c)
    {
        if (Dialogs.Confirm(Window.GetWindow(this), $"Delete {c.Name}?", "Its files are removed from this PC. This cannot be undone.")) Model.Delete(c);
    }
}

internal static class Dialogs
{
    public static bool Confirm(Window? owner, string question, string explanation) =>
        MessageBox.Show(owner!, $"{question}\n\n{explanation}", "DeskMate", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;

    public static string? AskForText(Window? owner, string title, string action, string start)
    {
        var box = new TextBox { Text = start, MaxLength = 40, Width = 300 }.Named(title);
        var ok = Button(action, () => { }, primary: true); ok.IsDefault = true;
        var cancel = Button("Cancel", () => { }); cancel.IsCancel = true;
        var w = new Window
        {
            Owner = owner, Title = title, SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = Column(18, box, Line(8, ok, cancel).With(l => l.HorizontalAlignment = HorizontalAlignment.Right)).With(p => p.Margin = new(24)),
        };
        ok.Click += (_, _) => w.DialogResult = true;
        w.Loaded += (_, _) => { box.Focus(); box.SelectAll(); };
        return w.ShowDialog() == true ? box.Text : null;
    }
}
