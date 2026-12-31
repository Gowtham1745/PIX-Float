#define MyAppName "PIX Float"
#define MyAppVersion "0.4.0"
#define MyAppPublisher "PIX Float"
#define MyAppURL "https://github.com/Gowtham1745/PIX-Float"
#define MyAppExeName "PIX Float.exe"

[Setup]
AppId={{9C85D8B3-0D6B-4B67-9B7B-0200A11F10A0}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}/issues
AppUpdatesURL={#MyAppURL}/releases
DefaultDirName={autopf}\PIX Float
DefaultGroupName=PIX Float
DisableProgramGroupPage=yes
OutputDir=..\artifacts
OutputBaseFilename=PIX-Float-Setup-{#MyAppVersion}-x64
SetupIconFile=..\pix-float-logo.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
ArchitecturesInstallIn64BitMode=x64
ArchitecturesAllowed=x64
PrivilegesRequired=admin
WizardStyle=modern
Compression=lzma2
SolidCompression=yes
Uninstallable=yes
VersionInfoVersion={#MyAppVersion}.0
VersionInfoProductName=PIX Float
VersionInfoDescription=PIX Float Windows media player setup

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional shortcuts:"; Flags: unchecked

[Files]
Source: "..\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\PIX Float"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"
Name: "{group}\Uninstall PIX Float"; Filename: "{uninstallexe}"
Name: "{autodesktop}\PIX Float"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Launch PIX Float"; Flags: nowait postinstall skipifsilent
