using System.Windows.Threading;
using static DeskMate.App.Desktop.Native;

namespace DeskMate.App.Desktop;

/// <summary>One line of a menu. No action and no children makes it a separator.</summary>
internal sealed record MenuEntry(string Title, Action? Run = null, bool Checked = false, IReadOnlyList<MenuEntry>? Children = null)
{
    public static readonly MenuEntry Separator = new("");
}

/// <summary>A native Windows menu, which works with the keyboard and screen readers without further effort.</summary>
internal static class PopupMenu
{
    private const uint Checked = 8, Popup = 0x10, SeparatorLine = 0x800, ReturnCommand = 0x100, RightButton = 2;

    public static void Show(nint owner, IReadOnlyList<MenuEntry> entries, int x, int y)
    {
        var actions = new List<Action>();
        var menu = Build(entries, actions);
        try
        {
            // Windows closes the menu on a click elsewhere only when its owner is in front.
            SetForegroundWindow(owner);
            var chosen = TrackPopupMenuEx(menu, ReturnCommand | RightButton, x, y, owner, 0);
            PostMessage(owner, WM_NULL, 0, 0);
            if (chosen > 0) Dispatcher.CurrentDispatcher.BeginInvoke(actions[chosen - 1]);
        }
        finally { DestroyMenu(menu); }                      // also destroys the menus inside it
    }

    private static nint Build(IReadOnlyList<MenuEntry> entries, List<Action> actions)
    {
        var menu = CreatePopupMenu();
        foreach (var e in entries)
        {
            var title = e.Title.Replace("&", "&&");         // a single & would underline the next letter
            if (e.Children is { } c) AppendMenu(menu, Popup, Build(c, actions), title);
            else if (e.Run is { } run) { actions.Add(run); AppendMenu(menu, e.Checked ? Checked : 0, actions.Count, title); }
            else AppendMenu(menu, SeparatorLine, 0, null);
        }
        return menu;
    }
}
