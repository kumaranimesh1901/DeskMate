using System.IO;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace DeskMate.App.Tests;

/// <summary>Fails when the app gains an ability that a desktop companion must not have. The Mac app has Scripts/security-check.sh for this.</summary>
public sealed class AbilitiesTests
{
    // Watching the keyboard, reading the screen or the clipboard, acting on other programs, starting programs, loading code.
    private static readonly string[] Functions =
    [
        "SetWindowsHook", "GetAsyncKeyState", "GetKeyState", "GetKeyboardState", "RegisterRawInputDevices", "GetRawInput", "SendInput", "keybd_event", "mouse_event",
        "BitBlt", "StretchBlt", "PrintWindow", "GetPixel", "GetWindowText", "OpenClipboard", "GetClipboardData", "AddClipboardFormatListener",
        "OpenProcess", "ReadProcessMemory", "WriteProcessMemory", "VirtualAllocEx", "CreateRemoteThread", "CreateProcess", "ShellExecute", "WinExec", "LoadLibrary", "AdjustTokenPrivileges",
    ];
    private static readonly string[] Types =
    [
        "System.Net.Sockets.TcpListener", "System.Net.Sockets.Socket", "System.Net.HttpListener", "System.IO.Pipes.NamedPipeServerStream", "System.Windows.Clipboard", "System.Windows.Forms.Clipboard",
        "Windows.Graphics.Capture.*", "Windows.Media.Capture.*", "Windows.ApplicationModel.DataTransfer.Clipboard", "System.Windows.Automation.AutomationElement",
        "System.Runtime.Serialization.Formatters.*", "Microsoft.CSharp.*",
    ];

    private static (HashSet<string> Functions, HashSet<string> Types) Used(string file)
    {
        using var pe = new PEReader(File.OpenRead(file));
        var m = pe.GetMetadataReader();
        var functions = m.MethodDefinitions.Select(h => m.GetMethodDefinition(h).GetImport()).Where(i => !i.Name.IsNil).Select(i => m.GetString(i.Name)).ToHashSet();
        var types = m.TypeReferences.Select(m.GetTypeReference).Select(t => m.GetString(t.Namespace) + "." + m.GetString(t.Name)).ToHashSet();
        return (functions, types);
    }

    [Theory, InlineData("DeskMate.dll"), InlineData("DeskMate.Core.dll"), InlineData("DeskMate.Rendering.dll")]
    public void HasNoAbilityItShouldNotHave(string file)
    {
        var (functions, types) = Used(Path.Combine(AppContext.BaseDirectory, file));
        Assert.DoesNotContain(functions, f => Functions.Any(b => f.StartsWith(b, StringComparison.Ordinal)));
        Assert.DoesNotContain(types, t => Types.Any(b => b.EndsWith('*') ? t.StartsWith(b[..^1], StringComparison.Ordinal) : t == b));
        if (file == "DeskMate.dll") Assert.Contains("CreateWindowExW", functions);      // the check itself still works
    }

    /// <summary>Two reasons to start something: an update that was verified, and a page in the browser.</summary>
    [Fact]
    public void ProgramsAreStartedInOnePlaceOnly()
    {
        using var pe = new PEReader(File.OpenRead(Path.Combine(AppContext.BaseDirectory, "DeskMate.dll")));
        var m = pe.GetMetadataReader();
        var starts = m.MemberReferences.Where(h => m.GetString(m.GetMemberReference(h).Name) == "Start" && m.GetMemberReference(h).Parent is { Kind: HandleKind.TypeReference } p
            && m.GetString(m.GetTypeReference((TypeReferenceHandle)p).Name) == "Process").Select(h => System.Reflection.Metadata.Ecma335.MetadataTokens.GetToken(h)).ToHashSet();
        Assert.NotEmpty(starts);
        var users = new HashSet<string>();
        foreach (var h in m.MethodDefinitions)
        {
            var d = m.GetMethodDefinition(h);
            if (d.RelativeVirtualAddress == 0) continue;
            var il = pe.GetMethodBody(d.RelativeVirtualAddress).GetILBytes()!;
            for (var i = 0; i + 4 < il.Length; i++)
                if (il[i] == 0x28 && starts.Contains(BitConverter.ToInt32(il, i + 1)))
                {
                    var t = m.GetTypeDefinition(d.GetDeclaringType());
                    while (!t.GetDeclaringType().IsNil) t = m.GetTypeDefinition(t.GetDeclaringType());
                    users.Add(m.GetString(t.Name));
                }
        }
        Assert.Equal(["Browser", "UpdateModel"], users.Order());
    }
}
