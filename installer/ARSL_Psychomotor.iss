; Inno Setup script. Built by the release workflow (docs\ci\release.yml). Version comes from /DAppVersion=...
#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif

[Setup]
AppId={{BEE6983F-F166-4BE7-B2D0-FDCBD6BEC4AF}
AppName=ARSL Psychomotor Testing
AppVersion={#AppVersion}
AppPublisher=Endura Logics
DefaultDirName={autopf}\ARSL Psychomotor Testing
DefaultGroupName=ARSL Psychomotor Testing
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\package-out
OutputBaseFilename=ARSL_Psychomotor_Testing_Setup_v{#AppVersion}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
DisableProgramGroupPage=yes
UninstallDisplayIcon={app}\PsychomotorTesting.Desktop.exe
VersionInfoVersion={#AppVersion}
VersionInfoCompany=Endura Logics
VersionInfoDescription=ARSL Psychomotor Testing setup

[Files]
Source: "..\package\ARSL Psychomotor Testing\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion

[Icons]
Name: "{autoprograms}\ARSL Psychomotor Testing"; Filename: "{app}\PsychomotorTesting.Desktop.exe"
Name: "{autodesktop}\ARSL Psychomotor Testing"; Filename: "{app}\PsychomotorTesting.Desktop.exe"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: unchecked

[Run]
Filename: "{app}\PsychomotorTesting.Desktop.exe"; Description: "Start ARSL Psychomotor Testing"; Flags: nowait postinstall skipifsilent
