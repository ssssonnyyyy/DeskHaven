; Per-user installer, no administrator rights needed. Build with installer\build.ps1
#ifndef Version
  #define Version "0.1.0"
#endif

[Setup]
AppId={{7D0B1C0E-5C1B-4C4E-9B8A-3E2F6A1D9C47}
AppName=DeskHaven
AppVersion={#Version}
AppPublisher=DeskHaven
DefaultDirName={localappdata}\Programs\DeskHaven
DisableProgramGroupPage=yes
DisableDirPage=auto
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir=..\dist
OutputBaseFilename=DeskHaven-Setup-{#Version}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
SetupIconFile=..\Assets\DeskHaven.ico
WizardImageFile=..\Assets\wizard-large.png
WizardSmallImageFile=..\Assets\wizard-small.png
DisableWelcomePage=no
UninstallDisplayIcon={app}\DeskHaven.exe
; same name as the app's single-instance mutex: setup asks to close a running DeskHaven
AppMutex=Local\DeskHaven.SingleInstance

[Languages]
Name: "de"; MessagesFile: "compiler:Languages\German.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
de.Autostart=DeskHaven beim Anmelden in Windows automatisch starten
en.Autostart=Start DeskHaven automatically when you sign in to Windows

[Tasks]
Name: "autostart"; Description: "{cm:Autostart}"

[Files]
Source: "..\dist\app\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\DeskHaven"; Filename: "{app}\DeskHaven.exe"

[Registry]
; the same value the app's own settings window uses
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "DeskHaven"; ValueData: """{app}\DeskHaven.exe"""; Tasks: autostart
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "DeskHaven"; Flags: deletevalue; Tasks: not autostart
; remove the entry on uninstall, even if it was switched on later inside the app
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "DeskHaven"; Flags: dontcreatekey uninsdeletevalue

[Run]
Filename: "{app}\DeskHaven.exe"; Description: "{cm:LaunchProgram,DeskHaven}"; Flags: nowait postinstall skipifsilent

; Settings (%APPDATA%\DeskHaven) and the files in %USERPROFILE%\DeskHaven are never removed.
