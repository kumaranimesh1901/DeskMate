# Installs DeskMate like a person would, uses it, updates it and removes it again. For a throw-away computer only.
#   ./test.ps1 -Installer DeskMate-1.1.0-x64.exe -Shots C:\shots
param([Parameter(Mandatory)][string]$Installer, [string]$Shots = "$env:TEMP\shots", [int]$Seconds = 20)
$ErrorActionPreference = 'Stop'
New-Item $Shots -ItemType Directory -Force | Out-Null
$folder = "$env:LOCALAPPDATA\Programs\DeskMate"; $exe = "$folder\DeskMate.exe"; $data = "$env:LOCALAPPDATA\DeskMate"
$run = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$uninstall = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{5B0C3F7E-6E0B-4C57-9B1C-3B1E0A6D9F42}_is1'

trap {
    if (Test-Path "$data\last-crash.txt") { 'DeskMate''s own report:'; Get-Content "$data\last-crash.txt" -TotalCount 40 }
    Shot 'failure'; Write-Host $_; exit 1
}
Add-Type -Namespace Win -Name User -MemberDefinition @'
[DllImport("user32", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string title);
[DllImport("user32")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
[DllImport("user32")] public static extern bool IsWindowVisible(IntPtr h);
[StructLayout(LayoutKind.Sequential)] public struct Rect { public int Left, Top, Right, Bottom; }
[DllImport("user32")] public static extern bool GetWindowRect(IntPtr h, out Rect r);
[DllImport("user32")] static extern bool SetCursorPos(int x, int y);
[DllImport("user32")] static extern void mouse_event(uint flags, int x, int y, uint data, IntPtr extra);
public static void Click(int x, int y) { SetCursorPos(x, y); System.Threading.Thread.Sleep(100); mouse_event(2, 0, 0, 0, IntPtr.Zero); mouse_event(4, 0, 0, 0, IntPtr.Zero); }
[DllImport("user32")] public static extern int GetSystemMetrics(int i);
// The usual processor times are counted in steps of 16 ms and miss work as short as DeskMate's. Cycles are exact.
[DllImport("kernel32")] static extern bool QueryProcessCycleTime(IntPtr process, out ulong cycles);
public static double Cycles(System.Diagnostics.Process p) { ulong c; if (!QueryProcessCycleTime(p.Handle, out c)) throw new System.ComponentModel.Win32Exception(); return c; }
public static double CyclesPerSecond() {
    var me = System.Diagnostics.Process.GetCurrentProcess(); var w = System.Diagnostics.Stopwatch.StartNew(); double before = Cycles(me);
    while (w.ElapsedMilliseconds < 1000) { }
    return (Cycles(me) - before) / w.Elapsed.TotalSeconds;
}
// DEVMODEW, of which only the size of the picture matters here.
[DllImport("user32", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettingsW(string device, int mode, byte[] m);
[DllImport("user32", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettingsW(byte[] m, uint flags);
public static int Resolution(int width, int height) {
    var m = new byte[220]; BitConverter.GetBytes((ushort)220).CopyTo(m, 68);
    for (int i = 0; EnumDisplaySettingsW(null, i, m); i++)
        if (BitConverter.ToInt32(m, 172) == width && BitConverter.ToInt32(m, 176) == height) return ChangeDisplaySettingsW(m, 0);
    return -99;
}
'@
function Panel { [Win.User]::FindWindow([NullString]::Value, 'DeskMate') }
function Character { [Win.User]::FindWindow('DeskMateCharacter', [NullString]::Value) }
function Check($ok, $what) { if ($ok) { "  ok    $what" } else { throw "FAILED: $what" } }
function Running { @(Get-Process DeskMate -ErrorAction SilentlyContinue) }
function WaitFor([scriptblock]$f, $what, $limit = 30) { for ($i = 0; $i -lt $limit * 4; $i++) { if (& $f) { "  ok    $what"; return }; Start-Sleep -Milliseconds 250 }; throw "FAILED: $what" }
function Shot($name) {
    Add-Type -AssemblyName System.Windows.Forms, System.Drawing
    $b = [System.Windows.Forms.SystemInformation]::VirtualScreen
    $bitmap = [System.Drawing.Bitmap]::new($b.Width, $b.Height); $g = [System.Drawing.Graphics]::FromImage($bitmap)
    $g.CopyFromScreen($b.Location, [System.Drawing.Point]::Empty, $b.Size); $bitmap.Save("$Shots\$name.jpg", [System.Drawing.Imaging.ImageFormat]::Jpeg); $g.Dispose(); $bitmap.Dispose()
}
function Setup($arguments) { # -Wait would also wait for the DeskMate that the installer starts.
    $p = Start-Process $Installer $arguments -PassThru; $null = $p.Handle; if (-not $p.WaitForExit(180000)) { throw 'FAILED: the installer takes too long' }
    Check ($p.ExitCode -eq 0) "the installer finishes (exit code $($p.ExitCode))" }

"Windows $([Environment]::OSVersion.Version) $env:PROCESSOR_ARCHITECTURE, administrator: $(([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole('Administrators'))"
"Install"
Setup '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART'
Check (Test-Path $exe) 'the app is in the user''s own folder'
Check (Test-Path "$env:APPDATA\Microsoft\Windows\Start Menu\Programs\DeskMate.lnk") 'it is in the Start menu'
Check ((Get-ItemProperty $uninstall).DisplayName -like 'DeskMate*') 'it is in the list of installed apps'
Check ((Running).Count -eq 0) 'a silent installation starts nothing'

"First start"
(New-Object -ComObject Shell.Application).MinimizeAll(); Start-Sleep 1
$watch = [Diagnostics.Stopwatch]::StartNew()
$p = Start-Process $exe -PassThru
WaitFor { (Panel) -ne 0 } 'the panel opens the first time'
"  info  the panel was there after $($watch.ElapsedMilliseconds) ms"
Start-Sleep 4; Check (-not (Test-Path "$data\last-crash.txt")) 'nothing crashed'; Shot 'first-start'
Start-Process $exe -Wait; Start-Sleep 1
Check ((Running).Count -eq 1) 'a second start does not open a second DeskMate'
[Win.User]::PostMessage((Panel), 0x10, 0, 0) | Out-Null; Start-Sleep 2; $p.Refresh()
Check ((Panel) -eq 0 -and -not $p.HasExited -and (Character) -ne 0) 'closing the panel keeps the character'

"Everyday use for $Seconds seconds"
Start-Sleep 30                                  # the look for updates and .NET's compiling are over by then
$p.Refresh(); $cpu = [Win.User]::Cycles($p); $handles = $p.HandleCount
Start-Sleep $Seconds; $p.Refresh()
$load = ([Win.User]::Cycles($p) - $cpu) / $Seconds / [Win.User]::CyclesPerSecond() * 100
"  info  {0:N1} % of one processor core, {1:N0} MB private memory, {2:N0} MB working set, {3} handles (before: {4})" -f $load, ($p.PrivateMemorySize64 / 1MB), ($p.WorkingSet64 / 1MB), $p.HandleCount, $handles
Check ($load -lt 25) 'it is easy on the processor'
Check ($p.PrivateMemorySize64 -lt 400MB) 'it is easy on the memory'
Check ($p.HandleCount -lt $handles + 50) 'it gives back what it borrows from Windows'
Shot 'everyday'

"Full screen"
$film = Start-Process powershell -PassThru -NoNewWindow -ArgumentList '-NoProfile', '-Command', @'
Add-Type -AssemblyName System.Windows.Forms; $f = [System.Windows.Forms.Form]::new(); $f.FormBorderStyle = 'None'; $f.WindowState = 'Maximized'; $f.TopMost = $true; $f.Text = 'Film'
$f.Add_Shown({ $f.Activate() }); [System.Windows.Forms.Application]::Run($f)
'@
$null = $film.Handle
WaitFor { [Win.User]::FindWindow([NullString]::Value, 'Film') -ne 0 } 'the film starts'
# Windows doesn't let every program put itself in front. A click does.
Start-Sleep 1; [Win.User]::Click(200, 60)
WaitFor { -not [Win.User]::IsWindowVisible((Character)) } 'the character leaves while something fills the screen'
Stop-Process $film
WaitFor { [Win.User]::IsWindowVisible((Character)) } 'and comes back afterwards'

"Another resolution"
$old = [Win.User]::GetSystemMetrics(0), [Win.User]::GetSystemMetrics(1)
$new = if ($old[0] -eq 1280) { 1024, 768 } else { 1280, 720 }
$answer = [Win.User]::Resolution($new[0], $new[1])
if ($answer -ne 0) { "  info  this display cannot change its resolution ($answer)" }
else {
    Start-Sleep 6; $r = [Win.User+Rect]::new(); [Win.User]::GetWindowRect((Character), [ref]$r) | Out-Null
    "  info  $($old -join ' x ') became $($new -join ' x '), the character is at $($r.Left), $($r.Top) to $($r.Right), $($r.Bottom)"
    Check (($r.Left + $r.Right) / 2 -ge 0 -and ($r.Left + $r.Right) / 2 -le $new[0] -and $r.Bottom -gt 100 -and $r.Bottom -le $new[1] + 20) 'the character is still on the screen'       # on the taskbar or on a window
    Shot 'resolution'; [Win.User]::Resolution($old[0], $old[1]) | Out-Null; Start-Sleep 3
}

"Update while it runs"
Setup '/SILENT /SUPPRESSMSGBOXES /NORESTART /RELAUNCH'
WaitFor { (Running).Count -eq 1 -and (Running)[0].Id -ne $p.Id } 'the new version runs instead of the old one'
Start-Sleep 3; $p = (Running)[0]
Check ((Panel) -eq 0 -and (Character) -ne 0) 'the panel stays closed after an update'
Check (Test-Path "$data\settings.json") 'the settings survived'
Check (-not (Test-Path "$data\last-crash.txt")) 'nothing crashed'

"Uninstall while it runs"
if (-not (Test-Path $run)) { New-Item $run | Out-Null }          # a new user has none
Set-ItemProperty $run DeskMate "`"$exe`" --startup"
cmdkey /generic:DeskMate/api.anthropic.com /user:DeskMate /pass:not-a-real-key | Out-Null
$command = (Get-ItemProperty $uninstall).UninstallString.Trim('"')
Start-Process $command '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART' -Wait
WaitFor { -not (Test-Path $exe) } 'the app is gone'
Check ((Running).Count -eq 0) 'it no longer runs'
Check (-not (Get-ItemProperty $run).PSObject.Properties['DeskMate']) 'the startup entry is gone'
Check (-not (cmdkey /list | Select-String 'DeskMate/')) 'the API keys are gone'
Check (-not (Test-Path $uninstall)) 'it left the list of installed apps'
Check (Test-Path "$data\settings.json") 'a silent removal keeps the user''s characters and settings'
if (Test-Path $folder) { "  info  left in the folder: $((Get-ChildItem $folder -Recurse | Select-Object -First 5).Name -join ', ')" }
'All good.'
