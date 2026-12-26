using static DeskMate.App.Desktop.Native;

namespace DeskMate.App.Desktop;

/// <summary>The icon beside the clock. A click opens the panel, a right click the menu.</summary>
internal sealed unsafe class TrayIcon : IDisposable
{
    private const uint Add = 0, Modify = 1, Delete = 2, HasMessage = 1, HasIcon = 2, HasTip = 4, HasInfo = 0x10, BalloonClicked = WM_USER + 5;
    private readonly CharacterWindow window;
    private readonly nint icon;
    private Action? onNotice;

    public TrayIcon(CharacterWindow window, Action open, Func<IReadOnlyList<MenuEntry>> menu)
    {
        this.window = window;
        var dpi = GetDpiForWindow(window.Handle);
        // 32512 is the number the compiler gives the app's own icon, 49 and 50 are the small icon's width and height.
        icon = LoadImage(GetModuleHandle(0), 32512, 1, GetSystemMetricsForDpi(49, dpi), GetSystemMetricsForDpi(50, dpi), 0);
        window.TrayEvent += e =>
        {
            if (e == WM_LBUTTONUP) open();
            else if (e == WM_RBUTTONUP) { GetCursorPos(out var p); PopupMenu.Show(window.Handle, menu(), p.X, p.Y); }
            else if (e == BalloonClicked) onNotice?.Invoke();
        };
        window.TaskbarRestarted += () => Send(Add, HasMessage | HasIcon | HasTip);
        IsShown = Send(Add, HasMessage | HasIcon | HasTip);
    }

    public bool IsShown { get; }

    public void Notify(string title, string text, Action clicked) { onNotice = clicked; Send(Modify, HasInfo, title, text); }

    private bool Send(uint message, uint flags, string title = "", string text = "")
    {
        var d = new NOTIFYICONDATA { Size = sizeof(NOTIFYICONDATA), Hwnd = window.Handle, Id = 1, Flags = flags, CallbackMessage = CharacterWindow.TrayMessage, Icon = icon };
        Copy("DeskMate", new(d.Tip, 128)); Copy(title, new(d.InfoTitle, 64)); Copy(text, new(d.Info, 256));
        return Shell_NotifyIcon(message, d);
    }

    private static void Copy(string s, Span<char> to) => s.AsSpan(0, Math.Min(s.Length, to.Length - 1)).CopyTo(to);

    public void Dispose() => Send(Delete, 0);
}
