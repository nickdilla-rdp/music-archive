#define AppVersion "0.2.0"
[Setup]
AppId={{84F4CB05-FE72-48E7-84E3-05D0A6A8CDF9}
AppName=Music Archive
AppVersion={#AppVersion}
AppPublisher=Music Archive
AppPublisherURL=https://github.com/nickdilla-rdp/music-archive
AppUpdatesURL=https://github.com/nickdilla-rdp/music-archive/releases/latest
DefaultDirName={localappdata}\Programs\MusicArchive
DefaultGroupName=Music Archive
DisableProgramGroupPage=yes
DisableDirPage=auto
PrivilegesRequired=lowest
WizardStyle=modern
Compression=lzma2
SolidCompression=yes
OutputDir=dist
OutputBaseFilename=MusicArchive-Setup
UninstallDisplayIcon={app}\MusicArchive.exe
CloseApplications=yes
RestartApplications=no
SetupIconFile=app.ico
VersionInfoVersion={#AppVersion}
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
[Languages]
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"
[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
[Files]
Source: "dist\MusicArchive.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "dist\fingerprint\*"; DestDir: "{app}\fingerprint"; Flags: ignoreversion recursesubdirs createallsubdirs
[Icons]
Name: "{autoprograms}\Music Archive"; Filename: "{app}\MusicArchive.exe"
Name: "{autodesktop}\Music Archive"; Filename: "{app}\MusicArchive.exe"; Tasks: desktopicon
[Run]
Filename: "{app}\MusicArchive.exe"; Description: "{cm:LaunchProgram,Music Archive}"; Flags: nowait postinstall skipifsilent
[InstallDelete]
Type: files; Name: "{app}\MusicArchive.exe.old"
Type: files; Name: "{app}\MusicArchive-Setup.exe"
[Code]
procedure CurStepChanged(CurStep: TSetupStep);
var OldDir, NewDir: String;
begin
  if CurStep = ssPostInstall then begin
    OldDir := ExpandConstant('{localappdata}\Programs\MusicArchive');
    NewDir := ExpandConstant('{app}');
    if RegKeyExists(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\MusicArchive') then begin
      if CompareText(OldDir, NewDir) <> 0 then begin
        DeleteFile(OldDir + '\MusicArchive.exe');
        DeleteFile(OldDir + '\MusicArchive.exe.old');
        DeleteFile(OldDir + '\MusicArchive-Setup.exe');
      end;
      RegDeleteKeyIncludingSubkeys(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\MusicArchive');
    end;
  end;
end;
