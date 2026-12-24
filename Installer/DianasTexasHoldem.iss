; Put the Windows build of the game in ..\Build and compile Start.cs there as PlayHoldem.exe
; (csc /target:winexe /win32icon:DianasTexasHoldem.ico), then compile this with Inno Setup 6.
[Setup]
AppId={{6E1B7C2A-3F4D-4B8E-9C51-2A7D90E4B1F3}
AppName=Diana's Texas Hold'em
AppVersion=1.2.1
SetupIconFile=DianasTexasHoldem.ico
UninstallDisplayIcon={app}\DianasTexasHoldem.ico
AppPublisher=WilBrown Creative
AppPublisherURL=https://wilbrown.net/dianastexasholdem/
DefaultDirName={autopf}\Diana's Texas Hold'em
DefaultGroupName=Diana's Texas Hold'em
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\Build-release
OutputBaseFilename=DianasTexasHoldem-Setup
Compression=lzma2
SolidCompression=yes

[Files]
Source: "..\Build\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion; Excludes: "*DoNotShip*,*DontShip*"
Source: "DianasTexasHoldem.ico"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\Diana's Texas Hold'em"; Filename: "{app}\PlayHoldem.exe"; IconFilename: "{app}\DianasTexasHoldem.ico"
Name: "{autodesktop}\Diana's Texas Hold'em"; Filename: "{app}\PlayHoldem.exe"; IconFilename: "{app}\DianasTexasHoldem.ico"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: unchecked

[Run]
Filename: "{app}\DianasTexasHoldem.exe"; Description: "Play Diana's Texas Hold'em"; Flags: nowait postinstall skipifsilent
