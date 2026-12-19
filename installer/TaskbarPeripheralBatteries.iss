; Taskbar Peripheral Batteries installer (Inno Setup 6). Build with build-installer.bat.
; Installs per user (no administrator rights), so background updates never show a UAC prompt.

#define AppExe "..\TaskbarPeripheralBatteries.exe"
#define AppVersion RemoveFileExt(GetVersionNumbersString(AddBackslash(SourcePath) + AppExe))
#define Repo "https://github.com/lovesmall/taskbar-peripheral-batteries"

[Setup]
AppId={{CA09162E-9CD9-4066-AB4C-D4C5B567C4B4}
AppName=Taskbar Peripheral Batteries
AppVersion={#AppVersion}
AppVerName=Taskbar Peripheral Batteries {#AppVersion}
AppPublisher=lovesmall
AppPublisherURL={#Repo}
AppSupportURL={#Repo}/issues
AppUpdatesURL={#Repo}/releases
VersionInfoVersion={#AppVersion}
DefaultDirName={autopf}\TaskbarPeripheralBatteries
DisableProgramGroupPage=yes
DisableDirPage=yes
PrivilegesRequired=lowest
MinVersion=10.0
OutputDir=..\dist
OutputBaseFilename=TaskbarPeripheralBatteries-Setup-{#AppVersion}
SetupIconFile=..\assets\app.ico
UninstallDisplayIcon={app}\TaskbarPeripheralBatteries.exe
LicenseFile=..\LICENSE
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=no

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "tr"; MessagesFile: "compiler:Languages\Turkish.isl"

[CustomMessages]
en.Autostart=Start Taskbar Peripheral Batteries when I sign in
tr.Autostart=Oturum açınca Taskbar Peripheral Batteries'i başlat
en.Launch=Start Taskbar Peripheral Batteries
tr.Launch=Taskbar Peripheral Batteries'i başlat

[Tasks]
Name: "autostart"; Description: "{cm:Autostart}"

[Files]
Source: "{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"

[Icons]
Name: "{autoprograms}\Taskbar Peripheral Batteries"; Filename: "{app}\TaskbarPeripheralBatteries.exe"

[Registry]
Root: HKCU; Subkey: "Software\TaskbarPeripheralBatteries"; Flags: uninsdeletekey
; The app starts in the language picked for the installer (an existing choice is kept).
; There is no Chinese installer: on a Chinese Windows nothing is stored, so the app follows Windows and shows Chinese.
Root: HKCU; Subkey: "Software\TaskbarPeripheralBatteries"; ValueType: dword; ValueName: "Language"; ValueData: 1; Languages: tr; Flags: createvalueifdoesntexist
Root: HKCU; Subkey: "Software\TaskbarPeripheralBatteries"; ValueType: dword; ValueName: "Language"; ValueData: 2; Languages: en; Check: not ChineseWindows; Flags: createvalueifdoesntexist
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "TaskbarPeripheralBatteries"; ValueData: """{app}\TaskbarPeripheralBatteries.exe"" --autostart"; Flags: uninsdeletevalue; Tasks: autostart

[Run]
Filename: "{app}\TaskbarPeripheralBatteries.exe"; Description: "{cm:Launch}"; Flags: nowait postinstall skipifsilent
; Background updates run the setup with /VERYSILENT /RESTARTAPP=1: start the app again afterwards.
Filename: "{app}\TaskbarPeripheralBatteries.exe"; Flags: nowait; Check: RestartAfterSilentUpdate

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/IM TaskbarPeripheralBatteries.exe /F"; Flags: runhidden waituntilterminated; RunOnceId: "StopApp"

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
    RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'TaskbarPeripheralBatteries');
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Code: Integer;
begin
  Result := '';
  { Close a running copy so it can be replaced (updates). }
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/IM TaskbarPeripheralBatteries.exe /F', '', SW_HIDE, ewWaitUntilTerminated, Code);
end;
