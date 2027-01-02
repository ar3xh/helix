; Inno Setup script for the Helix Windows setup.
;
; This .iss file is a build script, not the setup itself. ISCC compiles it into the setup
; program that users download:
;   ISCC.exe /DMyAppVersion=1.2.0 installer\helix.iss
; Publish the window app to publish\gui first (see docs/building.md). The result is
; dist\Helix-Setup-<version>.exe.
;
; The setup lets the user pick the install folder, the Start menu folder (or none) and a
; desktop shortcut. The built-in Helix updater downloads the release asset
; Helix-Setup-<version>.exe and runs it with /SILENT, so keep that asset name in the
; release workflow. The [Run] entry starts Helix again after that silent update.

#ifndef MyAppVersion
  #define MyAppVersion "1.2.0"
#endif

#define MyAppName "Helix"
#define MyAppPublisher "Helix contributors"
#define MyAppURL "https://github.com/ar3xh/helix"
#define MyAppExeName "Helix.exe"

[Setup]
AppId={{8E6F3F1E-6C7B-4E2A-9E2B-5D9A5C3B7A11}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}/releases
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
AllowNoIcons=yes
DisableProgramGroupPage=no
DisableDirPage=no
DisableWelcomePage=no
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
OutputDir=..\dist
OutputBaseFilename=Helix-Setup-{#MyAppVersion}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
UninstallDisplayName={#MyAppName}
UninstallDisplayIcon={app}\{#MyAppExeName}
CloseApplications=yes
SetupLogging=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "..\publish\gui\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\Uninstall {#MyAppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
; "postinstall" without "skipifsilent" starts Helix again after a silent in-app update.
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#MyAppName}}"; Flags: nowait postinstall
