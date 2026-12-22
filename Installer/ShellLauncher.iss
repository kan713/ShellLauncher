; ShellLauncher - Inno Setup script
;
; Build (on Windows):
;   1. Run ..\build_setup.ps1 from the repository root
;      (it publishes the self-contained single-file exe and then calls ISCC).
;   2. Or compile manually after publishing:
;        ISCC.exe /DMyAppVersion=2.0.0 ShellLauncher.iss
;
; The published exe is expected in ..\publish\win-x64\WinFormsApp1.exe
; (self-contained win-x64 single file, so no .NET runtime is required).
; Output: ..\dist\ShellLauncher-Setup-<version>.exe
;
; NOTE: The exe name must stay "WinFormsApp1.exe". The app registers itself
; as the Windows shell using the hard-coded path
; C:\Windows\ShellLauncher\WinFormsApp1.exe (see WinFormsApp1\Form1.cs),
; so the default install folder is {win}\ShellLauncher and must not be
; changed casually.

#define MyAppName "ShellLauncher"
#define MyAppExeName "WinFormsApp1.exe"
#define MyAppPublisher "ykfred_699"
#ifndef MyAppVersion
  #define MyAppVersion "2.0.0"
#endif

[Setup]
; Fixed AppId for the Inno Setup installer. This is intentionally different
; from the MSI UpgradeCode in Installer.vdproj: the Inno and MSI installers
; are separate products, so uninstall one before installing the other.
AppId={{9F1BE893-DF16-498F-AB6F-E762E724803D}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={win}\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
; Installing into C:\Windows\ShellLauncher requires administrator rights.
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\dist
OutputBaseFilename=ShellLauncher-Setup-{#MyAppVersion}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
#if FileExists(AddBackslash(CompilerPath) + "Languages\Japanese.isl")
Name: "japanese"; MessagesFile: "compiler:Languages\Japanese.isl"
#endif

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
; Self-contained single-file publish output (settings.json is handled below).
Source: "..\publish\win-x64\*"; Excludes: "settings.json"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
; Initial settings template. onlyifdoesntexist + uninsneveruninstall keep an
; existing settings.json untouched on upgrade and on uninstall, so the
; server jar path and other settings survive reinstalls.
Source: "settings.json"; DestDir: "{app}"; Flags: onlyifdoesntexist uninsneveruninstall

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; WorkingDir: "{app}"; Flags: nowait postinstall skipifsilent
