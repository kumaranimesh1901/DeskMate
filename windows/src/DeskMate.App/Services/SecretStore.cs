using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using DeskMate.Core;

namespace DeskMate.App.Services;

/// <summary>
/// API keys in Windows Credential Manager, encrypted for this Windows user. The name of a key contains the server it was
/// entered for, so it is never sent anywhere else.
/// </summary>
internal sealed unsafe partial class SecretStore(string prefix = "DeskMate/")
{
    public static string Claude => ClaudeAppearanceService.Host;
    public static string? Portrait(string baseUrl) => PortraitService.HostOf(baseUrl) is { } h ? "portrait/" + h : null;

    private const int Generic = 1, LocalMachine = 2, NotFound = 1168;

    [StructLayout(LayoutKind.Sequential)]
    private struct CREDENTIAL
    {
        public uint Flags, Type; public char* TargetName, Comment; public long LastWritten; public uint BlobSize; public byte* Blob;
        public uint Persist, AttributeCount; public nint Attributes; public char* TargetAlias, UserName;
    }

    public string? Get(string name)
    {
        if (!CredRead(prefix + name, Generic, 0, out var c)) return null;
        try { return Encoding.UTF8.GetString(c->Blob, (int)c->BlobSize); } finally { CredFree(c); }
    }

    /// <summary>An empty value removes the key.</summary>
    public void Set(string name, string? value)
    {
        value = value?.Trim() ?? "";
        if (value.Length == 0)
        {
            if (!CredDelete(prefix + name, Generic, 0) && Marshal.GetLastPInvokeError() is var e and not NotFound) throw Refused(e);
            return;
        }
        var bytes = Encoding.UTF8.GetBytes(value);
        fixed (byte* b = bytes)
        fixed (char* target = prefix + name, user = "DeskMate")
        {
            var c = new CREDENTIAL { Type = Generic, TargetName = target, UserName = user, Blob = b, BlobSize = (uint)bytes.Length, Persist = LocalMachine };
            if (!CredWrite(c, 0)) throw Refused(Marshal.GetLastPInvokeError());
        }
    }

    /// <summary>Every key DeskMate ever saved, also for addresses that are no longer in use.</summary>
    public void RemoveAll()
    {
        if (!CredEnumerate(prefix + "*", 0, out var n, out var list)) return;
        var names = new List<string>();
        try { for (var i = 0; i < n; i++) names.Add(new(list[i]->TargetName)); } finally { CredFree(list); }
        foreach (var name in names) if (!CredDelete(name, Generic, 0) && Marshal.GetLastPInvokeError() is var e and not NotFound) throw Refused(e);
    }

    private static Win32Exception Refused(int e) => new(e, $"Windows Credential Manager refused the change ({e}).");

    [LibraryImport("advapi32", EntryPoint = "CredReadW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)] [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CredRead(string target, uint type, uint flags, out CREDENTIAL* c);
    [LibraryImport("advapi32", EntryPoint = "CredWriteW", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CredWrite(in CREDENTIAL c, uint flags);
    [LibraryImport("advapi32", EntryPoint = "CredDeleteW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)] [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CredDelete(string target, uint type, uint flags);
    [LibraryImport("advapi32", EntryPoint = "CredEnumerateW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)] [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CredEnumerate(string filter, uint flags, out int count, out CREDENTIAL** list);
    [LibraryImport("advapi32")] private static partial void CredFree(void* p);
}
