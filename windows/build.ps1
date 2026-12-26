# Builds DeskMate for Windows and its installer:  ./build.ps1 -Arch x64
# The version comes from Directory.Build.props unless -Version is given.
# Needs the .NET 10 SDK and Inno Setup 6.3 or newer.
#
# Optional code signing: set WINDOWS_CERTIFICATE (a .pfx file as Base64) and WINDOWS_CERTIFICATE_PASSWORD.
param([ValidateSet('x64', 'arm64')][string]$Arch = 'x64', [string]$Version, [string]$Output = "$PSScriptRoot/out")
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

if (-not $Version) { [xml]$props = Get-Content "$PSScriptRoot/Directory.Build.props"; $Version = "$($props.Project.PropertyGroup.Version)".Trim() }
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw 'Write the version as three numbers.' }
$app = "$Output/app-$Arch"
if (Test-Path $app) { Remove-Item $app -Recurse -Force }

dotnet restore "$PSScriptRoot/src/DeskMate.App" --locked-mode
if ($LASTEXITCODE) { throw 'The packages could not be restored.' }
dotnet publish "$PSScriptRoot/src/DeskMate.App" --no-restore -c Release -r "win-$Arch" "-p:Version=$Version" -o $app
if ($LASTEXITCODE) { throw 'The build failed.' }

# Licences of everything that is inside.
$packages = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { "$HOME/.nuget/packages" }
New-Item "$app/Licenses" -ItemType Directory -Force | Out-Null
foreach ($p in 'skiasharp', 'skiasharp.nativeassets.win32', "microsoft.netcore.app.runtime.win-$Arch", "microsoft.windowsdesktop.app.runtime.win-$Arch") {
    $folder = Get-ChildItem "$packages/$p" -Directory | Sort-Object { [version]($_.Name -replace '-.*') } | Select-Object -Last 1
    foreach ($f in Get-ChildItem $folder -File | Where-Object Name -Match '^(LICENSE|THIRD-PARTY-NOTICES)') { Copy-Item $f "$app/Licenses/$p-$($f.Name)" }
}

$iscc = (Get-Command iscc -ErrorAction SilentlyContinue).Source ?? "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
$arguments = "/DVersion=$Version", "/DArch=$Arch", "/DSource=$app", "/O$Output", '/Qp'
$pfx = $null
try {
    if ($env:WINDOWS_CERTIFICATE) {
        $pfx = Join-Path ([IO.Path]::GetTempPath()) "$([guid]::NewGuid()).pfx"
        [IO.File]::WriteAllBytes($pfx, [Convert]::FromBase64String($env:WINDOWS_CERTIFICATE))
        $signtool = (Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\signtool.exe" | Sort-Object FullName | Select-Object -Last 1).FullName
        $sign = 'sign', '/fd', 'SHA256', '/td', 'SHA256', '/tr', 'http://timestamp.digicert.com', '/f', $pfx, '/p', $env:WINDOWS_CERTIFICATE_PASSWORD
        & $signtool @sign (Get-ChildItem $app -Filter 'DeskMate*' -File | Where-Object Extension -In '.exe', '.dll').FullName
        # $q is Inno Setup's quotation mark, $f the file it wants signed.
        $command = ('"{0}" {1} $f' -f $signtool, (($sign | ForEach-Object { if ($_ -match '\s') { "`"$_`"" } else { $_ } }) -join ' ')).Replace('"', '$q')
        $arguments += '/DSign', "/Sdeskmate=$command"
    }
    & $iscc @arguments "$PSScriptRoot/installer/DeskMate.iss"
    if ($LASTEXITCODE) { throw 'The installer could not be built.' }
}
finally { if ($pfx) { Remove-Item $pfx -Force } }

$file = Get-Item "$Output/DeskMate-$Version-$Arch.exe"
"{0}  {1:N1} MB  SHA-256 {2}" -f $file.Name, ($file.Length / 1MB), (Get-FileHash $file).Hash.ToLower()
