using Microsoft.Win32;

namespace DeskMate.App.Services;

/// <summary>Launch at startup, through the list that Settings and Task Manager show to the user.</summary>
internal sealed class StartupItem(string name = "DeskMate")
{
    private const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run", Approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    public const string Argument = "--startup";
    private static string Command => $"\"{Environment.ProcessPath}\" {Argument}";

    public bool IsOn { get { using var k = Registry.CurrentUser.OpenSubKey(Run); return k?.GetValue(name) is string; } }

    /// <summary>Switched off in Task Manager or Settings. Only the user can change that, so DeskMate doesn't try.</summary>
    public bool IsBlocked { get { using var k = Registry.CurrentUser.OpenSubKey(Approved); return IsOn && k?.GetValue(name) is byte[] { Length: > 0 } b && (b[0] & 1) == 1; } }

    public void Set(bool on)
    {
        using var k = Registry.CurrentUser.CreateSubKey(Run);
        if (on) k.SetValue(name, Command); else k.DeleteValue(name, throwOnMissingValue: false);
    }

    /// <summary>Keeps working after the app was moved.</summary>
    public void Refresh() { using var k = Registry.CurrentUser.OpenSubKey(Run); if (k?.GetValue(name) is string s && s != Command) Set(true); }
}
