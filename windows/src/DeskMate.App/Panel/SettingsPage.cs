using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using DeskMate.App.Services;
using DeskMate.Core;
using static DeskMate.App.Panel.Ui;

namespace DeskMate.App.Panel;

internal sealed class SettingsPage : PanelPage
{
    public SettingsPage(AppModel model) : base(model)
    {
        static string Percent(double x) => $"{Math.Round(x * 100)}%";
        var blocked = Sides(Text("Windows has this switched off in Startup apps.", "Quiet"), Button("Open Startup Apps", () => Browser.Open("ms-settings:startupapps")));
        Follow(() => blocked.Visibility = Model.Startup.IsBlocked ? Visibility.Visible : Visibility.Collapsed);

        var claude = Column(12, KeyRow("Claude API key", () => SecretStore.Claude), TextRow("Model", () => S.ClaudeModel, v => S = S with { ClaudeModel = v }));
        var unsafeAddress = Text(GenerationException.Insecure().Message); unsafeAddress.SetResourceReference(TextBlock.ForegroundProperty, "SystemFillColorCautionBrush");
        var imageKey = KeyRow("Image API key", () => SecretStore.Portrait(S.PortraitBaseURL));
        var portrait = Column(12, TextRow("Address", () => S.PortraitBaseURL, v => S = S with { PortraitBaseURL = v }), imageKey, unsafeAddress, TextRow("Model", () => S.PortraitModel, v => S = S with { PortraitModel = v }));
        Follow(() =>
        {
            static Visibility If(bool x) => x ? Visibility.Visible : Visibility.Collapsed;
            claude.Visibility = If(S.UseClaudeAnalysis); portrait.Visibility = If(S.UsePortraitGeneration);
            var safe = SecretStore.Portrait(S.PortraitBaseURL) is not null;
            imageKey.Visibility = If(safe); unsafeAddress.Visibility = If(!safe);
        });

        Scroll(
            Section("General",
                SwitchRow("Launch at startup", "Your character appears when you sign in to Windows.", () => Model.Startup.IsOn, SetStartup), blocked,
                SwitchRow("Always on top", null, () => S.AlwaysOnTop, v => S = S with { AlwaysOnTop = v }),
                SwitchRow("Hide during full screen", "Films, games and presentations stay undisturbed.", () => S.HideInFullScreen, v => S = S with { HideInFullScreen = v }),
                SwitchRow("Pause animation", null, () => S.Paused, v => S = S with { Paused = v }),
                SwitchRow("Hide character", null, () => S.Hidden, v => S = S with { Hidden = v })),
            Section("Appearance",
                SliderRow("Character size", null, 0.6, 2, () => S.CharacterSize, v => S = S with { CharacterSize = v }, Percent),
                SliderRow("Character opacity", null, 0.3, 1, () => S.CharacterOpacity, v => S = S with { CharacterOpacity = v }, Percent)),
            Section("Sound and speech",
                SwitchRow("Speech bubbles", null, () => S.SpeechBubbles, v => S = S with { SpeechBubbles = v }),
                SwitchRow("Sound", null, () => S.SoundEnabled, v => S = S with { SoundEnabled = v })),
            Column(8,
                Section("Character creation",
                    SwitchRow("Read photos with Claude", "Recognises hairstyle, clothing type and glasses. Your photo is sent to Anthropic. When off, photos are read on this PC.",
                        () => S.UseClaudeAnalysis, v => S = S with { UseClaudeAnalysis = v }), claude,
                    SwitchRow("Paint a portrait with an image model", "Adds a painted portrait to the review step. Your photo is sent to the address below. Animations always come from DeskMate’s own wardrobe.",
                        () => S.UsePortraitGeneration, v => S = S with { UsePortraitGeneration = v }), portrait),
                Text("These services are optional and bill you directly. API keys are stored in Windows Credential Manager. A key is only sent to the address it was entered for. DeskMate asks before it sends a photo.", "Small")),
            Section("Your data", Row("Delete all my data", "Removes the characters you made, your settings and your API keys from this PC.", Button("Delete…", DeleteAll))));
    }

    private void SetStartup(bool on)
    {
        try { Model.Startup.Set(on); } catch (Exception e) when (e is UnauthorizedAccessException or IOException or System.Security.SecurityException) { Model.Tell($"Launch at startup could not be changed. {e.Message}"); }
    }

    private void DeleteAll()
    {
        if (Dialogs.Confirm(Window.GetWindow(this), "Delete all your DeskMate data?", "This removes the characters you made, your settings and your API keys from this PC. It cannot be undone.")) Model.DeleteEverything();
    }

    /// <summary>Saves on Return or when the field loses focus.</summary>
    private FrameworkElement TextRow(string title, Func<string> get, Action<string> set)
    {
        var box = new TextBox { Width = 300, MaxLength = 300 };
        void Save() { if (box.Text.Trim() is { Length: > 0 } t) set(t); Sync(); }
        box.LostKeyboardFocus += (_, _) => Save();
        box.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) Save(); };
        Follow(() => { if (!box.IsKeyboardFocused) box.Text = get(); });
        return Row(title, null, box);
    }

    /// <summary>Never shows a stored key, only whether there is one.</summary>
    private FrameworkElement KeyRow(string title, Func<string?> name)
    {
        var box = new PasswordBox { Width = 200, MaxLength = 1000 };
        var state = Text("", "Small");
        void Store(string? v)
        {
            if (name() is not { } n) return;
            try { Model.Secrets.Set(n, v); } catch (Win32Exception e) { Model.Tell(e.Message); }
            box.Clear(); Sync();
        }
        void Save() { if (box.Password.Length > 0) Store(box.Password); }
        var remove = Button("Remove", () => Store(null));
        box.LostKeyboardFocus += (_, _) => Save();
        box.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) Save(); };
        Follow(() =>
        {
            var stored = name() is { } n && Model.Secrets.Get(n) is not null;
            state.Text = stored ? "Saved" : "Not set"; remove.Visibility = stored ? Visibility.Visible : Visibility.Collapsed;
        });
        var row = Row(title, null, Line(10, state, box, remove));
        box.Named(title);
        return row;
    }
}
