using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using DeskMate.App.Services;
using DeskMate.Core;

namespace DeskMate.App;

internal enum UpdateState { Unknown, Checking, UpToDate, Available, Downloading, Failed }

/// <summary>Looks for a new version once a day and installs it only when the user asks for that.</summary>
internal sealed class UpdateModel(AppModel model)
{
    private readonly UpdateService service = new(UpdateService.CreateClient(), UpdateSignature.BuiltIn(), Current, RuntimeInformation.OSArchitecture == Architecture.Arm64 ? "arm64" : "x64",
        Environment.OSVersion.Version, AppPaths.Updates);
    private readonly DispatcherTimer daily = new() { Interval = TimeSpan.FromSeconds(30) };

    public static Version Current { get; } = typeof(UpdateModel).Assembly.GetName().Version is { } v ? new(v.Major, v.Minor, v.Build) : new(0, 0, 0);

    public UpdateState State { get; private set; }
    public AvailableUpdate? Found { get; private set; }
    public string? Problem { get; private set; }
    public double Progress { get; private set; }
    /// <summary>A new version was found by the daily check.</summary>
    public event Action<AvailableUpdate> Announced = _ => { };

    public void Start()
    {
        service.Clean();                                    // the installer that brought this version
        daily.Tick += async (_, _) =>
        {
            daily.Interval = TimeSpan.FromHours(24);
            if (!model.Settings.CheckForUpdates || State is UpdateState.Checking or UpdateState.Downloading) return;
            await Check();
            if (State == UpdateState.Available && Found!.Manifest.Version != model.Settings.SkippedVersion) Announced(Found);
            // A computer that was offline is not a problem worth showing.
            else if (State == UpdateState.Failed) Set(UpdateState.Unknown);
        };
        daily.Start();
    }

    private void Set(UpdateState s, string? problem = null) { State = s; Problem = problem; model.NotifyChanged(); }

    public async Task Check()
    {
        Set(UpdateState.Checking);
        try { Found = await service.Check(default); Set(Found is null ? UpdateState.UpToDate : UpdateState.Available); }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or UpdateException or IOException)
        {
            Found = null;
            Set(UpdateState.Failed, e is UpdateException ? e.Message : "DeskMate could not reach the download server. Check your internet connection.");
        }
    }

    public void Skip() { if (Found is { } f) model.Settings = model.Settings with { SkippedVersion = f.Manifest.Version }; }

    /// <summary>Downloads, verifies and starts the installer, then closes DeskMate so that its files can be replaced.</summary>
    public async Task Install()
    {
        if (Found is not { } update || State == UpdateState.Downloading) return;
        if (!update.CanInstall) { Browser.Open(UpdateService.Website); return; }
        Progress = 0; Set(UpdateState.Downloading);
        try
        {
            IProgress<double> report = new Progress<double>(x => { if (x - Progress > 0.01 || x == 1) { Progress = x; model.NotifyChanged(); } });
            await using var installer = await service.Download(update, report.Report, default);
            // The file is still open here, which keeps other programs from replacing it before Windows has started it.
            using var p = Process.Start(new ProcessStartInfo(installer.Name) { UseShellExecute = false, ArgumentList = { "/SILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/RELAUNCH" } });
            model.Quit();
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or UpdateException or IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            Set(UpdateState.Failed, e is UpdateException ? e.Message : $"The update could not be installed. {e.Message}");
        }
    }
}

internal static class Browser
{
    /// <summary>Opens a fixed address of DeskMate's own in the user's browser.</summary>
    public static void Open(string address)
    {
        if (!address.StartsWith("https://", StringComparison.Ordinal) && !address.StartsWith("ms-settings:", StringComparison.Ordinal)) return;
        try { using var p = Process.Start(new ProcessStartInfo(address) { UseShellExecute = true }); } catch (System.ComponentModel.Win32Exception) { }
    }
}
