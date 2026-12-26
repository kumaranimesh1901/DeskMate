using System.Windows;

namespace DeskMate.App.Panel;

/// <summary>Creates the control panel when it is opened and lets go of it when it is closed.</summary>
internal sealed class PanelHost(AppModel model)
{
    private Application? app;
    private PanelWindow? window;

    public PanelWindow? Window => window;

    private void Prepare()
    {
        if (app is not null) return;
        app = Application.Current ?? new Application();
        app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        app.ThemeMode = ThemeMode.System;
        app.Resources.MergedDictionaries.Add(new() { Source = new("pack://application:,,,/DeskMate;component/Panel/Theme.xaml") });
    }

    public void Show(PanelSection? section)
    {
        Prepare();
        if (window is null)
        {
            window = new(model);
            window.Closed += (_, _) => { window = null; model.SaveNow(); };
        }
        if (section is { } s) window.Go(s);
        window.Show();
        if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
        window.Activate();
    }

    public void Tell(string message)
    {
        Prepare();
        if (window is { IsVisible: true }) MessageBox.Show(window, message, "DeskMate"); else MessageBox.Show(message, "DeskMate");
    }
}
