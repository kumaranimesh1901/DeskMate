using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using DeskMate.App.Creation;
using DeskMate.Core;
using DeskMate.Rendering;
using Microsoft.Win32;
using Path = System.IO.Path;
using static DeskMate.App.Panel.Ui;

namespace DeskMate.App.Panel;

internal sealed partial class CreatePage : PanelPage
{
    private static readonly string[] Clips = ["idle", "walk", "run", "sit", "dance", "sleep", "work", "eat", "wave", "jump"];
    private readonly CreationModel creation;
    private readonly Action done;
    private SpriteView? preview;
    private ProgressBar? bar;
    private TextBlock? step;

    public CreatePage(AppModel model, Action done) : base(model)
    {
        (creation, this.done) = (model.Creation, done);
        Loaded += (_, _) => { creation.StageChanged += Build; creation.PreviewChanged += ShowPreview; creation.Progressed += ShowProgress; Build(); };
        Unloaded += (_, _) => { creation.StageChanged -= Build; creation.PreviewChanged -= ShowPreview; creation.Progressed -= ShowProgress; };
    }

    private void Build()
    {
        preview?.Set(null);                                 // its picture may already be gone
        (preview, bar, step) = (null, null, null);
        FrameworkElement? problem = null;
        if (creation.Error is { } e)
        {
            var box = new Border { Child = Line(10, Glyph("\uE7BA"), Text(e).With(t => t.MaxWidth = 620)) }.Styled("Card");
            box.SetResourceReference(Border.BackgroundProperty, "SystemFillColorCautionBackgroundBrush"); box.Padding = new(14);
            problem = box;
        }
        Scroll(problem, creation.Stage switch
        {
            CreationStage.Reading => Waiting("Reading the photo", null),
            CreationStage.Generating g => Waiting(g.Step, g.Progress),
            CreationStage.Editing => Editor(),
            CreationStage.Review r => Review(r.Draft),
            _ => Start(),
        });
    }

    private static Grid Tall(UIElement inside) => new() { MinHeight = 380, Children = { inside.With(i => { if (i is FrameworkElement f) { f.VerticalAlignment = VerticalAlignment.Center; f.HorizontalAlignment = HorizontalAlignment.Center; } }) } };

    // ---- 1. Choose a photo ----

    private Grid Start()
    {
        TextBlock Middle(TextBlock t) { t.TextAlignment = TextAlignment.Center; t.HorizontalAlignment = HorizontalAlignment.Center; t.MaxWidth = 420; return t; }
        var frame = new Rectangle { RadiusX = 20, RadiusY = 20, StrokeThickness = 1.5, StrokeDashArray = [5, 4] };
        frame.SetResourceReference(Shape.StrokeProperty, "ControlStrongStrokeColorDefaultBrush"); frame.SetResourceReference(Shape.FillProperty, "CardBackgroundFillColorDefaultBrush");
        var g = Tall(Column(14, Glyph("\uE8B8", 46), Middle(Text("Create Your Own Character", "Subheading")),
            Middle(Text("Drop a photo here, or choose one. JPG, PNG or WEBP. One person with a clearly visible face works best.", "Quiet")),
            Button("Choose Photo…", Choose, primary: true).With(b => b.HorizontalAlignment = HorizontalAlignment.Center),
            Middle(Text(S.UseClaudeAnalysis || S.UsePortraitGeneration ? "An online service is switched on in Settings. DeskMate asks before it sends the photo." : "The photo stays on this PC.", "Small"))));
        g.Children.Insert(0, frame);
        return g;
    }

    private void Choose()
    {
        var d = new OpenFileDialog { Title = "Choose a photo of one person with a clearly visible face", Filter = "Photos (JPG, PNG, WEBP)|*.jpg;*.jpeg;*.png;*.webp", DereferenceLinks = true };
        if (d.ShowDialog(Window.GetWindow(this)) == true) _ = creation.Load(d.FileName);
    }

    // ---- 2. Wait ----

    private Grid Waiting(string title, double? x)
    {
        bar = new ProgressBar { Width = 280, Maximum = 1, IsIndeterminate = x is null or 0, Value = x ?? 0 }.Named(title);
        step = Text(title, "Subheading").With(t => t.HorizontalAlignment = HorizontalAlignment.Center);
        return Tall(Column(16, bar, step, Button("Cancel", creation.Cancel).With(b => b.HorizontalAlignment = HorizontalAlignment.Center)));
    }

    private void ShowProgress()
    {
        if (creation.Stage is not CreationStage.Generating g || bar is null || step is null) return;
        bar.IsIndeterminate = g.Progress <= 0; bar.Value = g.Progress; step.Text = g.Step;
    }

    // ---- 3. Correct the look ----

    private Grid Editor()
    {
        var photo = creation.Photo?.Image;
        BitmapSource? picture = null;
        if (photo is not null) { picture = BitmapSource.Create(photo.Width, photo.Height, 96, 96, PixelFormats.Bgr32, null, ImageFiles.Bgra(photo), photo.Width * 4); picture.Freeze(); }
        preview = new(0.75) { VerticalAlignment = VerticalAlignment.Bottom };
        ShowPreview();
        var left = Column(14, picture is null ? null : new Image { Source = picture, MaxWidth = 210, MaxHeight = 210 }.Named("Your photo"),
            new Border { Width = 210, Height = 224, ClipToBounds = true, Child = preview }.Styled("Card").With(b => b.Padding = new(0)), Button("Another Photo…", Choose));

        void Change(Func<Appearance, Appearance> f) => creation.Look = f(creation.Look);
        ComboBox Pick<T>(IEnumerable<(string Title, T Value)> items, T now, Action<T> set)
        {
            var all = items.ToList();
            var c = new ComboBox { Width = 200, ItemsSource = all.Select(i => i.Title), SelectedIndex = all.FindIndex(i => i.Value!.Equals(now)) };
            c.SelectionChanged += (_, _) => { if (c.SelectedIndex >= 0) set(all[c.SelectedIndex].Value); };
            return c;
        }
        FrameworkElement Color(string title, Func<Appearance, Rgb> get, Func<Appearance, Rgb, Appearance> set)
        {
            var swatch = new Border { Width = 44, Height = 20, CornerRadius = new(5), Background = Brush(get(creation.Look)) };
            var b = new Button { Content = swatch, Padding = new(6) };
            b.Click += (_, _) => { if (PickColor(get(creation.Look)) is { } c) { Change(l => set(l, c)); swatch.Background = Brush(c); } };
            return Row(title, null, b);
        }
        var look = creation.Look;
        var form = Section("",
            Row("Hairstyle", null, Pick(Enum.GetValues<HairStyle>().Select(h => (h.ToString(), h)), look.HairStyle, h => Change(l => l with { HairStyle = h }))),
            Row("Clothes", null, Pick(Enum.GetValues<Outfit>().Select(o => (o.Label(), o)), look.Outfit, o => Change(l => l with { Outfit = o }))),
            Color("Skin", l => l.Skin, (l, c) => l with { Skin = c }), Color("Hair", l => l.Hair, (l, c) => l with { Hair = c }), Color("Top", l => l.Top, (l, c) => l with { Top = c }),
            Color("Bottom", l => l.Bottom, (l, c) => l with { Bottom = c }), Color("Shoes", l => l.Shoes, (l, c) => l with { Shoes = c }), Color("Details", l => l.Accent, (l, c) => l with { Accent = c }),
            SwitchRow("Glasses", null, () => creation.Look.Glasses, v => Change(l => l with { Glasses = v })), SwitchRow("Beard", null, () => creation.Look.Beard, v => Change(l => l with { Beard = v })));
        var right = Column(12, [Text(creation.Source == ReadingSource.Claude ? "Read by Claude" : "Read on this PC", "Subheading"), .. creation.Notes.Select(n => Text(n, "Quiet")), form,
            Sides(Button("Read Photo Again", () => _ = creation.Read()).With(b => b.HorizontalAlignment = HorizontalAlignment.Left), Button("Generate Character", () => _ = creation.Generate(), primary: true))]);
        right.Margin = new(24, 0, 0, 0);
        Grid.SetColumn(right, 1);
        return new() { ColumnDefinitions = { new() { Width = GridLength.Auto }, new() }, Children = { left, right } };
    }

    private void ShowPreview() => preview?.Set(creation.Preview);

    /// <summary>Windows' own colour dialog.</summary>
    private unsafe Rgb? PickColor(Rgb now)
    {
        static uint Bgr(Rgb c) => (uint)(c.R * 255 + 0.5) | (uint)(c.G * 255 + 0.5) << 8 | (uint)(c.B * 255 + 0.5) << 16;
        var own = stackalloc uint[16];
        for (var i = 0; i < 16; i++) own[i] = 0xFFFFFF;
        (own[0], own[1], own[2], own[3], own[4], own[5]) = (Bgr(creation.Look.Skin), Bgr(creation.Look.Hair), Bgr(creation.Look.Top), Bgr(creation.Look.Bottom), Bgr(creation.Look.Shoes), Bgr(creation.Look.Accent));
        var c = new CHOOSECOLOR { Size = sizeof(CHOOSECOLOR), Owner = new WindowInteropHelper(Window.GetWindow(this)!).Handle, Result = Bgr(now), Custom = own, Flags = 1 | 2 };
        return ChooseColor(ref c) == 0 ? null : new((c.Result & 255) / 255.0, (c.Result >> 8 & 255) / 255.0, (c.Result >> 16 & 255) / 255.0);
    }

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct CHOOSECOLOR { public int Size; public nint Owner, Instance; public uint Result; public uint* Custom; public uint Flags; public nint Data, Hook, Template; }
    [LibraryImport("comdlg32", EntryPoint = "ChooseColorW")] private static partial int ChooseColor(ref CHOOSECOLOR c);

    // ---- 4. See every animation, then decide ----

    private StackPanel Review(CharacterDraft d)
    {
        var clip = "idle";
        var view = new SpriteView(0.9, () => SpriteSheet.Load(Path.Combine(d.Folder, $"{clip}.{d.SheetExtension}"), d.Clips[clip])) { VerticalAlignment = VerticalAlignment.Bottom };
        var stage = new Border { Height = 310, MinWidth = 380, ClipToBounds = true, Child = view }.Styled("Card").With(b => b.Padding = new(0, 0, 0, 8));
        Image? portrait = null;
        if (d.HasPortrait)
        {
            // Read completely, so that the file is free when the character is saved.
            var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.StreamSource = new MemoryStream(File.ReadAllBytes(Path.Combine(d.Folder, "portrait.png"))); b.EndInit();
            portrait = new Image { Source = b, MaxHeight = 280 }.Named("Painted portrait");
        }
        var choices = new WrapPanel();
        foreach (var name in Clips.Where(d.Clips.ContainsKey))
        {
            var title = char.ToUpperInvariant(name[0]) + name[1..];
            var r = new RadioButton { Content = title, IsChecked = name == clip }.Styled("Page").With(x => x.GroupName = "Clips");
            r.Checked += (_, _) => { clip = name; view.Set(SpriteSheet.Load(Path.Combine(d.Folder, $"{name}.{d.SheetExtension}"), d.Clips[name])); };
            choices.Children.Add(r);
        }
        var box = new TextBox { Text = creation.Name, MaxLength = 40, Width = 240 }.Named("Name of your character");
        box.TextChanged += (_, _) => creation.Name = box.Text;
        return Column(16, [Line(20, portrait, stage), choices, .. d.Warnings.Select(w => Text(w, "Quiet")),
            Column(6, Text("Name", "Quiet"), box.With(b => b.HorizontalAlignment = HorizontalAlignment.Left)),
            Line(8, Button("Save Character", () => { view.Set(null); if (creation.Save()) done(); }, primary: true), Button("Regenerate", () => _ = creation.Generate()), Button("Change the Look", creation.Edit),
                Button("Discard", creation.Reset))]);
    }
}
