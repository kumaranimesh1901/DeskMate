; DeskMate for Windows. Built by ../build.ps1, which passes Version, Arch and Source.
#define Name "DeskMate"
#define Run "Software\Microsoft\Windows\CurrentVersion\Run"

[Setup]
AppId={{5B0C3F7E-6E0B-4C57-9B1C-3B1E0A6D9F42}
AppName={#Name}
AppVersion={#Version}
AppVerName={#Name} {#Version}
AppPublisher=DeskMate
AppPublisherURL=https://deskmate-c9r.pages.dev/
AppSupportURL=https://deskmate-c9r.pages.dev/docs/
VersionInfoVersion={#Version}.0
; For the current user only, so Windows never asks for administrator rights.
PrivilegesRequired=lowest
DefaultDirName={autopf}\{#Name}
DisableProgramGroupPage=yes
DisableDirPage=auto
; Windows 10 version 1809.
MinVersion=10.0.17763
#if Arch == "arm64"
ArchitecturesAllowed=arm64
ArchitecturesInstallIn64BitMode=arm64
#else
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
#endif
OutputBaseFilename=DeskMate-{#Version}-{#Arch}
SetupIconFile=..\src\DeskMate.App\Assets\DeskMate.ico
UninstallDisplayIcon={app}\DeskMate.exe
WizardStyle=modern
Compression=lzma2/ultra64
SolidCompression=yes
; Asks a running DeskMate to close before its files are replaced.
CloseApplications=force
RestartApplications=no
#ifdef Sign
SignTool=deskmate
SignedUninstaller=yes
#endif

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked

[Files]
Source: "{#Source}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#Name}"; Filename: "{app}\DeskMate.exe"
Name: "{autodesktop}\{#Name}"; Filename: "{app}\DeskMate.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\DeskMate.exe"; Description: "{cm:LaunchProgram,{#Name}}"; Flags: nowait postinstall skipifsilent
; After an update that was started inside DeskMate.
Filename: "{app}\DeskMate.exe"; Flags: nowait; Check: Relaunch

[UninstallRun]
Filename: "{app}\DeskMate.exe"; Parameters: "--uninstall {code:DataParameter}"; RunOnceId: "Forget"; Flags: waituntilterminated

[Code]
var DeleteData: Boolean;

function Relaunch: Boolean;
var I: Integer;
begin
  Result := False;
  for I := 1 to ParamCount do if CompareText(ParamStr(I), '/RELAUNCH') = 0 then Result := True;
end;

function InitializeUninstall: Boolean;
begin
  Result := True;
  if not UninstallSilent then
    DeleteData := MsgBox('Do you also want to delete the characters you made and your settings?' + #13#10#13#10 + 'Choose No to keep them for a later installation. Saved API keys are removed either way.',
      mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES;
end;

function DataParameter(Param: String): String;
begin
  if DeleteData then Result := '--delete-data' else Result := '';
end;
