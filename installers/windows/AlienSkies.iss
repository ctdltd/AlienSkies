; Alien Skies installer for Windows (Inno Setup 6).
;
; Puts AlienSkies.scr in C:\Windows\System32, where Screen Saver Settings lists it, adds Start menu entries and an
; uninstaller, and at the end offers to make it the screen saver (the same thing as right-click > Install on a .scr).
;
; Built by installers/windows/build-installer.ps1, which publishes the self-contained .scr first:
;   ISCC.exe /DAppVersion=26331.0718 /DScrFile=..\..\artifacts\AlienSkies.scr /DOutDir=..\..\artifacts\installers AlienSkies.iss

#ifndef AppVersion
  #define AppVersion "1.0"
#endif
#ifndef FileVersion
  #define FileVersion "1.0.0.0"
#endif
#ifndef ScrFile
  #define ScrFile "..\..\artifacts\AlienSkies.scr"
#endif
#ifndef OutDir
  #define OutDir "..\..\artifacts\installers"
#endif

[Setup]
; Never change AppId: it is how a new version finds and replaces the old one.
AppId={{5D3C2B8E-4F6A-4C1E-9B7D-A11E5C1E5001}
AppName=Alien Skies
AppVersion={#AppVersion}
AppVerName=Alien Skies {#AppVersion}
AppPublisher=Certification Tool and Die Ltd. Co.
AppPublisherURL=https://github.com/ctdltd/AlienSkies
AppSupportURL=https://github.com/ctdltd/AlienSkies/issues
AppUpdatesURL=https://github.com/ctdltd/AlienSkies/releases
AppCopyright=Copyright (C) 2026 Certification Tool and Die Ltd. Co.
VersionInfoVersion={#FileVersion}
VersionInfoProductTextVersion={#AppVersion}
DefaultDirName={autopf}\Alien Skies
DefaultGroupName=Alien Skies
DisableProgramGroupPage=yes
DisableDirPage=yes
; System32 needs administrator rights, and is the only place Screen Saver Settings looks.
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
SetupIconFile=AlienSkies.ico
UninstallDisplayIcon={sys}\AlienSkies.scr
UninstallDisplayName=Alien Skies screen saver
WizardStyle=modern
WizardSmallImageFile=WizardSmall.bmp
OutputDir={#OutDir}
OutputBaseFilename=AlienSkies-{#AppVersion}-windows-setup
Compression=lzma2/max
SolidCompression=yes
CloseApplications=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Messages]
WelcomeLabel2=This will install the Alien Skies screen saver, which shows the night sky from a real exoplanet.%n%nWhen it's done you can pick Alien Skies in Screen Saver Settings, or let Setup do that for you.

[Files]
Source: "{#ScrFile}"; DestDir: "{sys}"; DestName: "AlienSkies.scr"; Flags: ignoreversion
Source: "..\..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion
Source: "..\..\THIRD-PARTY-NOTICES.md"; DestDir: "{app}"; DestName: "THIRD-PARTY-NOTICES.txt"; Flags: ignoreversion

[Icons]
Name: "{group}\Alien Skies"; Filename: "{sys}\AlienSkies.scr"; Parameters: "/s"; Comment: "Start the screen saver now"
Name: "{group}\Alien Skies Settings"; Filename: "{sys}\AlienSkies.scr"; Parameters: "/c"; Comment: "Choose the planet, tour and everything else"
Name: "{group}\Screen Saver Settings"; Filename: "{sys}\control.exe"; Parameters: "desk.cpl,,@screensaver"; Comment: "Pick the screen saver and how long to wait"
Name: "{group}\Uninstall Alien Skies"; Filename: "{uninstallexe}"

[Run]
; desk.cpl's InstallScreenSaver is what right-click > Install runs: it selects the saver for the signed-in user and
; opens Screen Saver Settings on it. runasoriginaluser, so it is that user's choice, not the administrator's.
Filename: "{sys}\rundll32.exe"; Parameters: "desk.cpl,InstallScreenSaver ""{sys}\AlienSkies.scr"""; \
  Description: "Make Alien Skies my screen saver and open Screen Saver Settings"; \
  Flags: postinstall runasoriginaluser nowait skipifsilent

[UninstallDelete]
Type: dirifempty; Name: "{app}"
