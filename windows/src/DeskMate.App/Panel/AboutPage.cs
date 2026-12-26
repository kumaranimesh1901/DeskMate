using System.Windows;
using System.Windows.Controls;
using DeskMate.Core;
using static DeskMate.App.Panel.Ui;

namespace DeskMate.App.Panel;

internal sealed class AboutPage : PanelPage
{
    private const string Site = "https://deskmate-c9r.pages.dev/";

    public AboutPage(AppModel model) : base(model)
    {
        var u = model.Updates;
        var words = Text("");
        var action = Button("", () => { }, primary: true); action.Click += async (_, _) => await (u.State == UpdateState.Available ? u.Install() : u.Check());
        var skip = Button("Skip This Version", u.Skip);
        var bar = new ProgressBar { Maximum = 1, Height = 4 }.Named("Download");
        var notes = Text("", "Quiet");
        Follow(() =>
        {
            var m = u.Found?.Manifest;
            words.Text = u.State switch
            {
                UpdateState.Checking => "Looking for a new version…",
                UpdateState.UpToDate => "You have the newest version.",
                UpdateState.Available when u.Found!.CanInstall => $"DeskMate {m!.Version} is ready to install.",
                UpdateState.Available => $"DeskMate {m!.Version} is on the website.",
                UpdateState.Downloading => $"Downloading DeskMate {m!.Version}…",
                UpdateState.Failed => u.Problem,
                _ => $"This is DeskMate {UpdateModel.Current}.",
            };
            var ready = u.State == UpdateState.Available;
            action.Content = !ready ? "Check for Updates" : u.Found!.CanInstall ? "Install Update" : "Open Website";
            action.IsEnabled = u.State is not (UpdateState.Checking or UpdateState.Downloading);
            skip.Visibility = ready && m!.Version != S.SkippedVersion ? Visibility.Visible : Visibility.Collapsed;
            bar.Visibility = u.State == UpdateState.Downloading ? Visibility.Visible : Visibility.Collapsed; bar.Value = u.Progress;
            notes.Text = m?.Notes ?? ""; notes.Visibility = ready && notes.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        });

        Button Link(string t, string path) => Button(t, () => Browser.Open(Site + path));
        Scroll(
            Column(4, Text($"DeskMate {UpdateModel.Current}", "Subheading"), Text("Little characters. Big personality. Always on your desktop.", "Quiet")),
            Section("Updates", Column(10, Sides(words, Line(8, skip, action)), bar, notes),
                SwitchRow("Look for new versions", "Once a day, DeskMate asks GitHub for the newest version number. Nothing about you is sent, and nothing is installed without your click.",
                    () => S.CheckForUpdates, v => S = S with { CheckForUpdates = v })),
            Section("Privacy", Text("DeskMate has no account, no tracking and no advertising. It never reads your keyboard, your clipboard, your screen or the titles of your windows. It only looks at where windows are, so that characters can sit on them."),
                Line(8, Link("Website", ""), Link("Privacy Policy", "privacy/"), Link("Help", "docs/"))),
            Section("Made with", Text("SkiaSharp and .NET, both under the MIT licence. The full texts are in the Licenses folder beside the app.", "Quiet")));
    }
}
