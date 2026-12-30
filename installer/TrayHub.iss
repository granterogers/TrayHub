; Builds the TrayHub installer: iscc /DAppVersion=1.2.3 installer\TrayHub.iss
; It installs for the current user only, so it never asks for administrator rights.
; Source: https://jrsoftware.org/ishelp/
#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif

[Setup]
AppId={{BAB749CC-032D-493E-9339-FA99A85B89E7}
AppName=TrayHub
AppVersion={#AppVersion}
AppVerName=TrayHub {#AppVersion}
AppPublisher=Grant Rogers
AppPublisherURL=https://github.com/granterogers/TrayHub
AppSupportURL=https://github.com/granterogers/TrayHub/issues
VersionInfoVersion={#AppVersion}
DefaultDirName={autopf}\TrayHub
DisableProgramGroupPage=yes
DisableDirPage=yes
DisableReadyPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.22000
CloseApplications=force
RestartApplications=no
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
SetupIconFile=..\src\TrayHub.App\Assets\app.ico
UninstallDisplayIcon={app}\TrayHub.exe
OutputDir=..\artifacts
OutputBaseFilename=TrayHub-Setup-x64

[Tasks]
Name: startup; Description: "Start TrayHub when I sign in to Windows"

[Files]
Source: "..\dist\TrayHub\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "*.pdb"
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\TrayHub"; Filename: "{app}\TrayHub.exe"

[Registry]
; The same value as the "Start with Windows" switch. Only on a first install, so an upgrade keeps the user's choice.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "TrayHub"; ValueData: """{app}\TrayHub.exe"""; Tasks: startup; Check: IsFirstInstall

[Run]
; Closes a copy running from another folder, as only one can run at a time.
Filename: "{app}\TrayHub.exe"; Parameters: "--exit"; Flags: runhidden waituntilterminated
Filename: "{app}\TrayHub.exe"; Description: "Start TrayHub now"; Flags: nowait postinstall skipifsilent
; Through Explorer, so that TrayHub is not a child of the installer. Otherwise winget, and "Start-Process -Wait",
; go on waiting until TrayHub closes.
Filename: "{win}\explorer.exe"; Parameters: """{app}\TrayHub.exe"""; Flags: nowait; Check: WizardSilent

[UninstallRun]
; Also puts back what power saving changed, even if TrayHub is not running.
Filename: "{app}\TrayHub.exe"; Parameters: "--restore"; Flags: runhidden waituntilterminated; RunOnceId: "CloseTrayHub"

[Code]
const
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';
  GraphicsKey = 'Software\Microsoft\DirectX\UserGpuPreferences';

var
  FirstInstall: Boolean;

function IsFirstInstall: Boolean;
begin
  Result := FirstInstall;
end;

{ Lets a running copy save and close before its files are replaced. }
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Code: Integer;
begin
  FirstInstall := not FileExists(ExpandConstant('{app}\TrayHub.exe'));
  if not FirstInstall then
    Exec(ExpandConstant('{app}\TrayHub.exe'), '--exit', '', SW_HIDE, ewWaitUntilTerminated, Code);
  Result := '';
end;

{ The user may have turned "Start with Windows" on later, so remove it whoever set it, but only if it is this copy. }
procedure CurUninstallStepChanged(Step: TUninstallStep);
var
  Command: String;
begin
  if (Step = usUninstall) and RegQueryStringValue(HKCU, RunKey, 'TrayHub', Command)
    and (CompareText(Command, ExpandConstant('"{app}\TrayHub.exe"')) = 0) then
    RegDeleteValue(HKCU, RunKey, 'TrayHub');
  if Step = usUninstall then
    RegDeleteValue(HKCU, GraphicsKey, ExpandConstant('{app}\TrayHub.exe'));
end;
