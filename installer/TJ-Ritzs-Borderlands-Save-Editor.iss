; TJ Ritz's Borderlands Save Editor — Inno Setup installer.
; Per-user install (no admin rights needed), so the built-in
; auto-updater keeps working exactly like the portable zip:
; it swaps the exe in place, and installed copies skip the
; folder/exe version renames (unins000.exe marks them).
;
; Built by CI on tag builds:
;   ISCC /DMyAppVersion=1.0.18 /DSourceExe="out\TJ Ritzs Borderlands Save Editor.exe" installer\TJ-Ritzs-Borderlands-Save-Editor.iss

#ifndef MyAppVersion
  #define MyAppVersion "0.0.0"
#endif
#ifndef SourceExe
  #define SourceExe "..\out\TJ Ritzs Borderlands Save Editor.exe"
#endif

#define MyAppName "TJ Ritz's Borderlands Save Editor"
#define MyAppExeName "TJ Ritzs Borderlands Save Editor.exe"
#define MyAppPublisher "TJ Ritz"
#define MyAppURL "https://github.com/TJRitz/Gibbed.Borderlands2"

[Setup]
AppId={{8F3A2C41-6D5E-4B9A-A1C7-2E4F9B0D3A65}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}/releases
AppUpdatesURL={#MyAppURL}/releases
DefaultDirName={localappdata}\Programs\TJ Ritzs Borderlands Save Editor
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
OutputBaseFilename=TJ-Ritzs-Borderlands-Save-Editor-Setup-v{#MyAppVersion}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
LicenseFile=..\LICENSE.txt
UninstallDisplayIcon={app}\{#MyAppExeName}
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: checkedonce

[Files]
Source: "{#SourceExe}"; DestDir: "{app}"; DestName: "{#MyAppExeName}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent
