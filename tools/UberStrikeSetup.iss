; UberStrikeSetup.exe, the download for players: installs the signed game and Easy Anti-Cheat.
; Made by the production build in SceneExporter.cs, on GitHub by unity-builds.yml

[Setup]
AppName=UberStrike
AppVersion={#Version}
DefaultDirName={autopf}\UberStrike
DisableProgramGroupPage=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\UberStrike.exe
OutputDir={#Game}\..
OutputBaseFilename=UberStrikeSetup

[Files]
Source: "{#Game}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{autoprograms}\UberStrike"; Filename: "{app}\start_protected_game.exe"; IconFilename: "{app}\UberStrike.exe"
Name: "{autodesktop}\UberStrike"; Filename: "{app}\start_protected_game.exe"; IconFilename: "{app}\UberStrike.exe"

[Run]
; once with the administrator rights of this setup, the game then starts without them
Filename: "{app}\EasyAntiCheat\EasyAntiCheat_EOS_Setup.exe"; Parameters: "install {#ProductId}"; StatusMsg: "Installing Easy Anti-Cheat..."
Filename: "{app}\start_protected_game.exe"; Description: "Start UberStrike"; Flags: postinstall nowait skipifsilent

[UninstallRun]
Filename: "{app}\EasyAntiCheat\EasyAntiCheat_EOS_Setup.exe"; Parameters: "uninstall {#ProductId}"; RunOnceId: "EasyAntiCheat"
