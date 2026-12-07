; Inno Setup script for Pairadise. Built by scripts\build-release.ps1 (passes the /D defines below).
#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef SourceExe
  #define SourceExe "..\artifacts\publish\Pairadise.exe"
#endif
#ifndef OutDir
  #define OutDir "..\dist"
#endif

[Setup]
AppId={{6E1B6D0E-4C0B-4B6F-9A55-3C2D8F0A7A11}
AppName=Pairadise
AppVersion={#AppVersion}
AppVerName=Pairadise {#AppVersion}
AppPublisher=Pairadise
DefaultDirName={autopf}\Pairadise
DefaultGroupName=Pairadise
DisableProgramGroupPage=yes
OutputDir={#OutDir}
OutputBaseFilename=Pairadise-{#AppVersion}-setup-win-x64
SetupIconFile=..\Assets\pairadise.ico
UninstallDisplayIcon={app}\Pairadise.exe
UninstallDisplayName=Pairadise
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
; Per-user install by default (no admin prompt); the user can choose "all users" on the first page.
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
CloseApplications=yes
RestartApplications=no

[Tasks]
Name: "desktopicon"; Description: "Create a &desktop shortcut"; GroupDescription: "Shortcuts:"; Flags: unchecked

[Files]
Source: "{#SourceExe}"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\Pairadise"; Filename: "{app}\Pairadise.exe"
Name: "{autodesktop}\Pairadise"; Filename: "{app}\Pairadise.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\Pairadise.exe"; Description: "Launch Pairadise"; Flags: nowait postinstall skipifsilent

; Nicknames and hidden devices live in %AppData%\Pairadise and are intentionally kept on uninstall.
