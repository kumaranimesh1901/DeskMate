using System.IO;
using System.Windows.Threading;
using DeskMate.App.Desktop;
using DeskMate.App.Panel;
using DeskMate.App.Services;

namespace DeskMate.App;

internal static class Program
{
    private static int crashed;

    [STAThread]
    private static int Main(string[] args)
    {
        // Libraries come from DeskMate's folder and from Windows, never from the folder a file was opened in.
        Native.SetDefaultDllDirectories(0x1000);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Crash(e.ExceptionObject as Exception ?? new InvalidOperationException());

        if (args.Contains("--uninstall")) { Uninstall(args.Contains("--delete-data")); return 0; }

        // One DeskMate for each user. Starting it again opens the panel of the one that runs.
        using var show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\DeskMate.Show", out var isFirst);
        if (!isFirst) { show.Set(); return 0; }

        var dispatcher = Dispatcher.CurrentDispatcher;
        dispatcher.UnhandledException += (_, e) => Crash(e.Exception);
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));

        var model = new AppModel();
        using var desktop = new DesktopController(model);
        var panel = new PanelHost(model);
        using var tray = new TrayIcon(desktop.Window, () => model.OpenPanel(null), () => CharacterMenu.TrayItems(model));
        model.Desktop = desktop;
        model.OpenPanel = panel.Show;
        model.Tell = panel.Tell;
        model.Quit = () => dispatcher.BeginInvokeShutdown(DispatcherPriority.Normal);
        desktop.Window.Closing += () => { model.SaveNow(); model.Quit(); };
        model.Updates.Announced += u => tray.Notify($"DeskMate {u.Manifest.Version} is ready", "Click here to see what is new.", () => model.OpenPanel(PanelSection.About));

        var waiting = ThreadPool.RegisterWaitForSingleObject(show, (_, _) => dispatcher.BeginInvoke(() => model.OpenPanel(null)), null, Timeout.Infinite, executeOnlyOnce: false);
        desktop.Start();
        if (model.Characters.Count == 0) model.Tell("The character files are missing. Please install DeskMate again.");
        // After a sign-in the character just appears. When the user starts the app without an icon beside the clock, the panel is the only way in.
        if (!args.Contains(StartupItem.Argument) && (model.IsFirstLaunch || !tray.IsShown || args.Contains("--panel"))) model.OpenPanel(PanelSection.Characters);
        try { model.Startup.Refresh(); } catch (Exception e) when (e is UnauthorizedAccessException or IOException) { }
        model.Updates.Start();

        Dispatcher.Run();
        waiting.Unregister(null);
        model.Creation.Reset();
        model.SaveNow();
        return 0;
    }

    /// <summary>Called by the uninstaller. API keys and the startup entry always go, characters and settings only when the user agreed.</summary>
    private static void Uninstall(bool deleteData)
    {
        CharacterWindow.CloseRunning();
        void Try(Action a) { try { a(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception) { } }
        Try(() => new StartupItem().Set(false));
        Try(new SecretStore().RemoveAll);
        if (deleteData) Try(() => { if (Directory.Exists(AppPaths.Data)) Directory.Delete(AppPaths.Data, recursive: true); });
    }

    /// <summary>Writes what happened to a file on this PC and ends the app. Nothing is sent anywhere.</summary>
    public static void Crash(Exception e)
    {
        if (Interlocked.Exchange(ref crashed, 1) != 0) return;
        try
        {
            Directory.CreateDirectory(AppPaths.Data);
            File.WriteAllText(Path.Combine(AppPaths.Data, "last-crash.txt"), $"DeskMate {UpdateModel.Current}, Windows {Environment.OSVersion.Version}, {DateTimeOffset.Now:u}\n{e}\n");
        }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException) { }
        Native.MessageBox(0, "DeskMate had a problem and has to close. You can start it again from the Start menu.\n\nDetails are in " + Path.Combine(AppPaths.Data, "last-crash.txt"), "DeskMate", 0x10010);
        Environment.Exit(1);
    }
}
