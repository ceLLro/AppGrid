#define AppVersion "1.5.0"
[Setup]
AppId={{1F6503C8-03D8-4C30-9D91-B6746998E26A}
AppName=App Grid
AppVersion={#AppVersion}
AppPublisher=ceLLro
AppPublisherURL=https://github.com/ceLLro/AppGrid
AppSupportURL=https://github.com/ceLLro/AppGrid/issues
AppUpdatesURL=https://github.com/ceLLro/AppGrid/releases
DefaultDirName={localappdata}\Programs\App Grid
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
WizardStyle=modern
SetupIconFile=..\src\App Grid.ico
UninstallDisplayIcon={app}\App Grid.exe
Compression=lzma2
SolidCompression=yes
CloseApplications=yes
RestartApplications=no
OutputDir=..\dist
#ifdef SmokeTest
OutputBaseFilename=AppGrid-Extraction-Test
Uninstallable=no
#else
OutputBaseFilename=AppGrid-Setup-x64
#endif

[Files]
Source: "..\App Grid.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\Grid Shortcut.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion

#ifndef SmokeTest
[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Icons]
Name: "{userprograms}\App Grid"; Filename: "{app}\App Grid.exe"; AppUserModelID: "AppGrid.Launcher"
Name: "{userdesktop}\App Grid"; Filename: "{app}\App Grid.exe"; Tasks: desktopicon; AppUserModelID: "AppGrid.Launcher"

[Run]
Filename: "{app}\App Grid.exe"; Description: "{cm:LaunchProgram,App Grid}"; Flags: nowait postinstall skipifsilent
#endif

[Code]
#ifndef SmokeTest
procedure CurUninstallStepChanged(Step: TUninstallStep);
var
  Command, RunKey: String;
begin
  if Step <> usUninstall then Exit;
  RunKey := 'Software\Microsoft\Windows\CurrentVersion\Run';
  if RegQueryStringValue(HKCU, RunKey, 'App Grid', Command) and
    (CompareText(Command, '"' + ExpandConstant('{app}\App Grid.exe') + '" --startup') = 0) then
    RegDeleteValue(HKCU, RunKey, 'App Grid');
end;
#endif

function InitializeSetup(): Boolean;
var
  ReleaseCode: Cardinal;
begin
  Result := RegQueryDWordValue(HKLM, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', ReleaseCode) and (ReleaseCode >= 528040);
  if not Result then
    MsgBox('Install .NET Framework 4.8 or later to use App Grid.', mbInformation, MB_OK);
end;
