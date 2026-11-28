; Inno Setup script. Built by CI (.github/workflows/build.yml); locally:
;   dotnet publish -c Release -r win-x64 -o publish
;   iscc /DAppVersion=0.1.0 /DSourceDir=..\publish installer\HeartRateWidget.iss

#ifndef AppVersion
  #define AppVersion "0.1.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\publish"
#endif

[Setup]
AppId={{6F1C2B7E-3D4A-4E8B-9C21-8A7F5D3E1B90}
AppName=Heart Rate Widget
AppVersion={#AppVersion}
AppVerName=Heart Rate Widget {#AppVersion}
AppPublisher=DevelMagic s.r.o.
DefaultDirName={localappdata}\Programs\HeartRateWidget
DefaultGroupName=Heart Rate Widget
DisableProgramGroupPage=yes
; Per-user install: no admin prompt.
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
OutputDir=..\dist
OutputBaseFilename=HeartRateWidget-Setup-{#AppVersion}
UninstallDisplayIcon={app}\HeartRateWidget.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
Name: "autostart"; Description: "Start with Windows"; GroupDescription: "Other:"; Flags: unchecked

[Files]
Source: "{#SourceDir}\HeartRateWidget.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\Heart Rate Widget"; Filename: "{app}\HeartRateWidget.exe"
Name: "{group}\Heart Rate Widget (demo)"; Filename: "{app}\HeartRateWidget.exe"; Parameters: "--demo"
Name: "{userdesktop}\Heart Rate Widget"; Filename: "{app}\HeartRateWidget.exe"; Tasks: desktopicon
Name: "{userstartup}\Heart Rate Widget"; Filename: "{app}\HeartRateWidget.exe"; Tasks: autostart

[Run]
Filename: "{app}\HeartRateWidget.exe"; Description: "{cm:LaunchProgram,Heart Rate Widget}"; Flags: nowait postinstall skipifsilent
