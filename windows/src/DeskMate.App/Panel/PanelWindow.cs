using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using DeskMate.App.Creation;
using static DeskMate.App.Panel.Ui;

namespace DeskMate.App.Panel;

internal sealed class PanelWindow : Window
{
    private readonly AppModel model;
    private readonly ContentControl page = new() { Focusable = false };
    private readonly TextBlock title = Text("", "Heading");
    private readonly Dictionary<PanelSection, RadioButton> entries = [];
    private readonly ContentControl card = new() { Focusable = false };
    private object? cardShows;

    private static readonly IReadOnlyList<(PanelSection Section, string Title, string Glyph)> Sections =
    [
        (PanelSection.Characters, "Characters", "\uE716"), (PanelSection.Create, "Create Your Own", "\uE790"), (PanelSection.Actions, "Actions", "\uE768"),
        (PanelSection.Behaviour, "Behaviour", "\uE9E9"), (PanelSection.Settings, "Settings", "\uE713"), (PanelSection.About, "About and Updates", "\uE946"),
    ];

    public PanelSection Section { get; private set; } = (PanelSection)(-1);

    public PanelWindow(AppModel model)
    {
        this.model = model;
        Title = "DeskMate";
        // Never larger than the screen, also at 200 % scaling on a small laptop.
        var room = SystemParameters.WorkArea;
        (Width, Height) = (Math.Min(1000, room.Width * 0.95), Math.Min(700, room.Height * 0.95));
        (MinWidth, MinHeight) = (Math.Min(820, Width), Math.Min(520, Height));
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Icon = BitmapFrame.Create(new Uri("pack://application:,,,/DeskMate;component/Assets/DeskMate.png"));
        SetResourceReference(BackgroundProperty, "ApplicationBackgroundBrush");

        var pages = new StackPanel();
        foreach (var (s, name, glyph) in Sections)
        {
            var e = new RadioButton { Content = Line(12, Glyph(glyph).With(InheritColor), new TextBlock { Text = name }) }.Styled("Page").Named(name);
            e.Checked += (_, _) => Go(s);
            entries[s] = e; pages.Children.Add(e);
        }
        var logo = Line(10, new Image { Source = Icon, Width = 34, Height = 34 }, Text("DeskMate", "Subheading"));
        logo.Margin = new(8, 6, 0, 18);
        DockPanel.SetDock(logo, Dock.Top); DockPanel.SetDock(card, Dock.Bottom);
        var side = new DockPanel { Width = 214, Margin = new(12), Children = { logo, card, pages } };

        title.Margin = new(28, 22, 28, 14);
        DockPanel.SetDock(title, Dock.Top); DockPanel.SetDock(side, Dock.Left);
        Content = new DockPanel { Children = { side, new DockPanel { Children = { title, page } } } };

        model.Changed += Sync;
        model.Creation.AskToUpload = AskToUpload;
        Closed += (_, _) => { model.Changed -= Sync; model.Creation.AskToUpload = _ => false; };
        // Files can be dropped anywhere, not only on the page for new characters.
        AllowDrop = true;
        DragOver += (_, e) => { e.Effects = Dropped(e) is null ? DragDropEffects.None : DragDropEffects.Copy; e.Handled = true; };
        Drop += (_, e) => { if (Dropped(e) is { } f) { Go(PanelSection.Create); _ = model.Creation.Load(f); } };
        Sync();
    }

    private static string? Dropped(DragEventArgs e) => e.Data.GetData(DataFormats.FileDrop) is string[] { Length: 1 } f ? f[0] : null;
    private static void InheritColor(TextBlock t) => t.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding("Foreground") { RelativeSource = new(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(RadioButton), 1) });

    public void Go(PanelSection s)
    {
        if (s == Section) return;
        Section = s;
        entries[s].IsChecked = true;
        title.Text = Sections.First(x => x.Section == s).Title;
        page.Content = s switch
        {
            PanelSection.Characters => new CharactersPage(model, () => Go(PanelSection.Create)),
            PanelSection.Create => new CreatePage(model, () => Go(PanelSection.Characters)),
            PanelSection.Actions => new ActionsPage(model),
            PanelSection.Behaviour => new BehaviourPage(model),
            PanelSection.Settings => new SettingsPage(model),
            _ => new AboutPage(model),
        };
    }

    private bool AskToUpload(string host) => MessageBox.Show(this,
        $"Send this photo to {host}?\n\nYou turned this online service on in Settings. The provider receives the photo without its location data. If you choose No, DeskMate continues on this PC.",
        "DeskMate", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;

    /// <summary>Who is on the desktop, with a quick way to hide.</summary>
    private void Sync()
    {
        var s = model.Settings;
        if (model.Active is not { } c) { card.Content = null; return; }
        if (cardShows is ValueTuple<string, string, bool, bool> v && v == (c.Id, c.Name, s.Hidden, s.Paused)) return;
        cardShows = (c.Id, c.Name, s.Hidden, s.Paused);
        var face = new Border
        {
            Width = 44, Height = 52, CornerRadius = new(10), Background = Brush(Accent(c), 0.25), ClipToBounds = true,
            Child = new SpriteView(0.2, () => Rendering.SpriteSheet.Load(System.IO.Path.Combine(model.FolderOf(c), $"idle.{c.SheetExtension}"), c.Clips["idle"]), playing: false) { VerticalAlignment = VerticalAlignment.Bottom },
        };
        var hide = new Button { Content = Glyph(s.Hidden ? "\uED1A" : "\uE7B3"), Padding = new(8), ToolTip = s.Hidden ? "Show character" : "Hide character" }.Named(s.Hidden ? "Show character" : "Hide character");
        hide.Click += (_, _) => model.Settings = model.Settings with { Hidden = !model.Settings.Hidden };
        var name = Text(c.Name); name.FontWeight = FontWeights.SemiBold; name.TextTrimming = TextTrimming.CharacterEllipsis; name.TextWrapping = TextWrapping.NoWrap;
        var state = Text(s.Hidden ? "Hidden" : s.Paused ? "Paused" : "On your desktop", "Small");
        AutomationProperties.SetLiveSetting(state, AutomationLiveSetting.Polite);
        var words = Column(1, name, state); words.MaxWidth = 92;
        card.Content = new Border { Padding = new(8), Child = Sides(Line(10, face, words), hide).With(g => hide.Margin = new(4, 0, 0, 0)) }.Styled("Card").With(b => b.Padding = new(8));
    }
}
