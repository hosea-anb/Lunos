[Setup]
AppId=LunosDesktop
AppName=Lunos
AppVersion=1.0.0
AppPublisher=Lunos
DefaultDirName={localappdata}\Programs\Lunos
DefaultGroupName=Lunos
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
SetupIconFile=..\src\moon.ico
UninstallDisplayIcon={app}\Lunos.exe
OutputDir=..\..
OutputBaseFilename=Lunos-Setup
Compression=lzma2/fast
SolidCompression=yes
WizardStyle=modern
[Files]
Source: "..\..\Lunos.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion
[Icons]
Name: "{group}\Lunos"; Filename: "{app}\Lunos.exe"
Name: "{group}\Lunos Safe Mode"; Filename: "{app}\Lunos.exe"; Parameters: "--safe"
Name: "{group}\Uninstall Lunos"; Filename: "{uninstallexe}"
[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "Lunos"; Flags: uninsdeletevalue
[Run]
Filename: "{app}\Lunos.exe"; Description: "Open Lunos settings"; Flags: postinstall nowait skipifsilent unchecked
