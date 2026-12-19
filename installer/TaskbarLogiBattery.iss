; TaskbarLogiBattery installer (Inno Setup 6). Build with build-installer.bat.
; Installs per user (no administrator rights), so background updates never show a UAC prompt.

#define AppExe "..\TaskbarLogiBattery.exe"
#define AppVersion RemoveFileExt(GetVersionNumbersString(AddBackslash(SourcePath) + AppExe))
#define Repo "https://github.com/batuhanbecel/TaskbarLogiBattery"

[Setup]
AppId={{5C1B7E2A-94D3-4F0B-8A6E-3D2C71B9E4F5}
AppName=TaskbarLogiBattery
AppVersion={#AppVersion}
AppVerName=TaskbarLogiBattery {#AppVersion}
AppPublisher=Batuhan Becel
AppPublisherURL={#Repo}
AppSupportURL={#Repo}/issues
AppUpdatesURL={#Repo}/releases
VersionInfoVersion={#AppVersion}
DefaultDirName={autopf}\TaskbarLogiBattery
DisableProgramGroupPage=yes
DisableDirPage=yes
PrivilegesRequired=lowest
MinVersion=10.0
OutputDir=..\dist
OutputBaseFilename=TaskbarLogiBattery-Setup-{#AppVersion}
SetupIconFile=..\assets\app.ico
UninstallDisplayIcon={app}\TaskbarLogiBattery.exe
LicenseFile=..\LICENSE
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=no

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "tr"; MessagesFile: "compiler:Languages\Turkish.isl"

[CustomMessages]
en.Autostart=Start TaskbarLogiBattery when I sign in
tr.Autostart=Oturum açınca TaskbarLogiBattery'yi başlat
en.Launch=Start TaskbarLogiBattery
tr.Launch=TaskbarLogiBattery'yi başlat

[Tasks]
Name: "autostart"; Description: "{cm:Autostart}"

[Files]
Source: "{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"

[Icons]
Name: "{autoprograms}\TaskbarLogiBattery"; Filename: "{app}\TaskbarLogiBattery.exe"

[Registry]
Root: HKCU; Subkey: "Software\TaskbarLogiBattery"; Flags: uninsdeletekey
; The app starts in the language picked for the installer (an existing choice is kept).
; There is no Chinese installer: on a Chinese Windows nothing is stored, so the app follows Windows and shows Chinese.
Root: HKCU; Subkey: "Software\TaskbarLogiBattery"; ValueType: dword; ValueName: "Language"; ValueData: 1; Languages: tr; Flags: createvalueifdoesntexist
Root: HKCU; Subkey: "Software\TaskbarLogiBattery"; ValueType: dword; ValueName: "Language"; ValueData: 2; Languages: en; Check: not ChineseWindows; Flags: createvalueifdoesntexist
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "TaskbarLogiBattery"; ValueData: """{app}\TaskbarLogiBattery.exe"" --autostart"; Flags: uninsdeletevalue; Tasks: autostart

[Run]
Filename: "{app}\TaskbarLogiBattery.exe"; Description: "{cm:Launch}"; Flags: nowait postinstall skipifsilent
; Background updates run the setup with /VERYSILENT /RESTARTAPP=1: start the app again afterwards.
Filename: "{app}\TaskbarLogiBattery.exe"; Flags: nowait; Check: RestartAfterSilentUpdate

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/IM TaskbarLogiBattery.exe /F"; Flags: runhidden waituntilterminated; RunOnceId: "StopApp"

[Code]
{ Primary language of the Windows display language: $04 = Chinese. }
function ChineseWindows: Boolean;
begin
  Result := (GetUILanguage and $3FF) = $04;
end;

function RestartAfterSilentUpdate: Boolean;
begin
  Result := WizardSilent and (ExpandConstant('{param:RESTARTAPP|0}') = '1');
end;

{ "Start with Windows" unticked: remove an entry left by an earlier install or by the app menu. }
procedure CurStepChanged(CurStep: TSetupStep);
begin
  if (CurStep = ssPostInstall) and not WizardIsTaskSelected('autostart') and not WizardSilent then
    RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'TaskbarLogiBattery');
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Code: Integer;
begin
  Result := '';
  { Close a running copy so it can be replaced (updates). }
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/IM TaskbarLogiBattery.exe /F', '', SW_HIDE, ewWaitUntilTerminated, Code);
end;
