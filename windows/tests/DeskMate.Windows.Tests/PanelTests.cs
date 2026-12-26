using System.IO;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using DeskMate.App.Creation;
using DeskMate.App.Panel;
using DeskMate.Core;
using SkiaSharp;

namespace DeskMate.App.Tests;

[Collection("App")]
public sealed class PanelTests(TestApp app)
{
    private static IEnumerable<T> All<T>(DependencyObject o) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) { var c = VisualTreeHelper.GetChild(o, i); if (c is T t) yield return t; foreach (var x in All<T>(c)) yield return x; }
    }

    private void Open(PanelSection s) { app.On(() => app.Model.OpenPanel(s)); Settle(); }
    private void Settle() { app.Ui.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle); Thread.Sleep(250); }
    private PanelWindow Panel => app.Panel.Window!;

    private void Shot(string name) => app.On(() =>
    {
        var root = (FrameworkElement)Panel.Content;
        var b = new System.Windows.Media.Imaging.RenderTargetBitmap((int)root.ActualWidth, (int)root.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        var v = new DrawingVisual();
        using (var c = v.RenderOpen()) { var r = new System.Windows.Rect(0, 0, root.ActualWidth, root.ActualHeight); c.DrawRectangle(Panel.Background ?? Brushes.White, null, r); c.DrawRectangle(new VisualBrush(root), null, r); }
        b.Render(v);
        using var s = new SKBitmap(new SKImageInfo(b.PixelWidth, b.PixelHeight, SKColorType.Bgra8888, SKAlphaType.Premul));
        b.CopyPixels(new Int32Rect(0, 0, b.PixelWidth, b.PixelHeight), s.GetPixels(), s.ByteCount, s.RowBytes);
        Win.Keep(s, name);
    });

    [Theory, InlineData(0), InlineData(1), InlineData(2), InlineData(3), InlineData(4), InlineData(5)]
    public void EveryPageOpensAndEveryControlHasAName(int section)
    {
        app.On(() => app.Model.Settings = new AppSettings { UseClaudeAnalysis = section == 4, UsePortraitGeneration = section == 4 });
        Open((PanelSection)section);
        Shot("panel-" + (PanelSection)section);
        app.On(() =>
        {
            var controls = All<Control>(Panel).Where(c => c is ButtonBase or RangeBase or TextBox or PasswordBox or Selector && c.IsVisible && c.TemplatedParent is null).ToList();
            Assert.NotEmpty(controls);
            Assert.All(controls, c => Assert.False(string.IsNullOrWhiteSpace(UIElementAutomationPeer.CreatePeerForElement(c)?.GetName()), $"{c.GetType().Name} without a name: {(c as ContentControl)?.Content}"));
        });
    }

    [Fact]
    public void SwitchesAndSlidersChangeTheSettings()
    {
        app.On(() => app.Model.Settings = new());
        foreach (var s in new[] { PanelSection.Behaviour, PanelSection.Settings })
        {
            Open(s);
            var before = app.Model.Settings;
            var count = app.On(() => All<CheckBox>(Panel).Count());
            for (var i = 0; i < count; i++)
            {
                var name = app.On(() => System.Windows.Automation.AutomationProperties.GetName(All<CheckBox>(Panel).ElementAt(i)));
                var old = app.Model.Settings; var startup = app.Model.Startup.IsOn;
                void Press() => app.On(() => { var c = All<CheckBox>(Panel).ElementAt(i); ((System.Windows.Automation.Provider.IToggleProvider)new CheckBoxAutomationPeer(c)).Toggle(); c.RaiseEvent(new(ButtonBase.ClickEvent)); });
                Press(); Assert.True(old != app.Model.Settings || startup != app.Model.Startup.IsOn, name + " does nothing");
                Press(); Assert.True(old == app.Model.Settings && startup == app.Model.Startup.IsOn, name + " does not go back");
            }
            Assert.Equal(before, app.Model.Settings);
            app.On(() => { foreach (var x in All<Slider>(Panel).ToList()) { var old = app.Model.Settings; x.Value = x.Value == x.Maximum ? x.Minimum : x.Maximum; Assert.NotEqual(old, app.Model.Settings); } });
        }
        app.On(() => app.Model.SaveNow());
        Assert.Contains("\"characterSize\": 2", File.ReadAllText(Path.Combine(Services.AppPaths.Data, "settings.json")));
        app.On(() => app.Model.Settings = new());
    }

    [Fact]
    public void ActionsReachTheCharacter()
    {
        app.On(() => app.Model.Settings = new() { RandomActivities = false });
        Open(PanelSection.Actions);
        app.On(() => All<Button>(Panel).First(b => System.Windows.Automation.AutomationProperties.GetName(b) == "Sit").RaiseEvent(new(ButtonBase.ClickEvent)));
        app.Until(() => app.Desktop.Companion!.Animation.State == AnimationState.Sit, "it sits");
    }

    [Fact]
    public void APhotoBecomesACharacterAndCanBeDeleted()
    {
        var photo = Environment.GetEnvironmentVariable("DESKMATE_PHOTO");
        if (string.IsNullOrEmpty(photo)) return;
        var creation = app.Model.Creation;
        app.On(() => app.Model.Settings = new());
        Open(PanelSection.Create);
        app.Wait(() => creation.Load(Path.Combine(AppContext.BaseDirectory, "DeskMate.dll")));
        Assert.Contains("could not read this image", creation.Error); Settle(); Shot("create-error");
        app.Wait(() => creation.Load(photo));
        Assert.Null(creation.Error); Assert.IsType<CreationStage.Editing>(creation.Stage);
        app.On(() => creation.Look = creation.Look with { HairStyle = HairStyle.Long, Glasses = true });
        app.Until(() => creation.Preview is not null, "a preview"); Settle(); Shot("create-edit");
        app.Wait(creation.Generate);
        Assert.Null(creation.Error); Assert.IsType<CreationStage.Review>(creation.Stage); Settle(); Shot("create-review");
        app.On(() => { creation.Name = "Eileen"; Assert.True(creation.Save()); });
        var c = app.Model.Active!; Assert.Equal("Eileen", c.Name); Assert.True(Directory.Exists(app.Model.FolderOf(c)));
        Open(PanelSection.Characters); Shot("panel-mine"); Win.KeepScreen("mine");
        app.On(() => app.Model.DeleteEverything());
        Assert.DoesNotContain(app.Model.Characters, x => x.Kind == CharacterKind.Custom); Assert.False(Directory.Exists(Path.Combine(Services.AppPaths.Data, "Characters")));
        Assert.Contains("deleted", app.Told[^1]);
    }

    [Fact]
    public void ClosingThePanelLeavesTheCharacter()
    {
        app.On(() => app.Model.Settings = new());
        Open(PanelSection.Characters); app.On(() => Panel.Close()); Assert.Null(app.Panel.Window);
        var n = app.Desktop.Drawn; app.Until(() => app.Desktop.Drawn > n + 3, "the character lives on");
        Open(PanelSection.About); Assert.Equal(PanelSection.About, Panel.Section);
    }
}
