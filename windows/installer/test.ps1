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
$p.Refresh(); $cpu = $p.TotalProcessorTime; $handles = $p.HandleCount
Start-Sleep $Seconds; $p.Refresh()
$load = ($p.TotalProcessorTime - $cpu).TotalSeconds / $Seconds * 100
"  info  {0:N1} % of one processor core, {1:N0} MB private memory, {2:N0} MB working set, {3} handles (before: {4})" -f $load, ($p.PrivateMemorySize64 / 1MB), ($p.WorkingSet64 / 1MB), $p.HandleCount, $handles
Check ($load -lt 25) 'it is easy on the processor'
Check ($p.PrivateMemorySize64 -lt 400MB) 'it is easy on the memory'
Check ($p.HandleCount -lt $handles + 50) 'it gives back what it borrows from Windows'
Shot 'everyday'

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
