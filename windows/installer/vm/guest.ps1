# Runs inside the virtual computer after its first sign-in. Results go back to the host.
$hostAddress = 'http://10.0.2.2:8000'
$work = 'C:\test'; New-Item $work -ItemType Directory -Force | Out-Null; Set-Location $work
$ProgressPreference = 'SilentlyContinue'
function Send($file, $name) { Invoke-WebRequest "$hostAddress/$name" -Method Put -InFile $file -UseBasicParsing | Out-Null }
$code = 1
try {
    Get-ScheduledTask ServerManager -ErrorAction SilentlyContinue | Disable-ScheduledTask | Out-Null
    foreach ($i in 1..30) { try { Invoke-WebRequest "$hostAddress/files.zip" -OutFile files.zip -UseBasicParsing; break } catch { Start-Sleep 2 } }
    tar.exe -xf files.zip
    Start-Sleep 20                                      # the desktop is still settling
    & { ./test.ps1 -Installer (Get-Item *-x64.exe).FullName -Shots "$work\shots" } *>&1 | Out-File install.txt -Encoding utf8
    $installed = $LASTEXITCODE -ne 1 -and (Select-String -Path install.txt 'All good.' -Quiet)
    $env:DESKMATE_PHOTO = "$work\photo.png"; $env:DESKMATE_SHOTS = "$work\shots"; $env:DOTNET_CLI_TELEMETRY_OPTOUT = 'true'; $env:DOTNET_NOLOGO = 'true'
    & "$work\dotnet\dotnet.exe" vstest "$work\tests\DeskMate.Windows.Tests.dll" '--logger:console;verbosity=normal' *>&1 | Out-File tests.txt -Encoding utf8
    if ($installed -and $LASTEXITCODE -eq 0) { $code = 0 }
}
catch { $_ | Out-File error.txt -Encoding utf8 }
foreach ($f in Get-ChildItem "$work\*.txt", "$work\shots\*.jpg" -ErrorAction SilentlyContinue) { Send $f.FullName $f.Name }
"$code" | Out-File code.txt -Encoding ascii; Send "$work\code.txt" 'code'
Stop-Computer -Force
