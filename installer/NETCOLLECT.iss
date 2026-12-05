; NETCOLLECT - Windows installer (Inno Setup 6)
; Per-user install, no administrator rights needed.
;   Program : %LOCALAPPDATA%\Programs\NETCOLLECT
;   Data    : %USERPROFILE%\NETCOLLECT          (created by the program; kept on uninstall unless you choose otherwise)
;   Logins  : %LOCALAPPDATA%\NETCOLLECT         (DPAPI-encrypted, removed on uninstall)
; Upgrades from "STP Topology" 1.x/2.x: data, saved logins and the start-with-Windows setting are moved over,
; and the old program is removed.
;
; Build:  ISCC.exe /DAppVer=3.0.0 installer\NETCOLLECT.iss   (tools\build.ps1 does everything)

#ifndef AppVer
  #define AppVer "0.0.0"
#endif

[Setup]
AppId={{6F1E5B7A-2C4D-4E8F-9A3B-5D7C1E2F4A60}
AppName=NETCOLLECT
AppVersion={#AppVer}
AppVerName=NETCOLLECT {#AppVer}
AppPublisher=NETCOLLECT
AppComments=Read-only network collector and topology viewer
VersionInfoVersion={#AppVer}
VersionInfoProductName=NETCOLLECT
DefaultDirName={localappdata}\Programs\NETCOLLECT
DisableDirPage=yes
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
MinVersion=10.0.17763
OutputDir=..\dist
OutputBaseFilename=NETCOLLECT-Setup-{#AppVer}
SetupIconFile=..\assets\NETCOLLECT.ico
UninstallDisplayIcon={app}\NETCOLLECT.exe
UninstallDisplayName=NETCOLLECT
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=force
RestartApplications=no

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Shortcuts:"

[Files]
Source: "..\build\NETCOLLECT.exe";         DestDir: "{app}"; Flags: ignoreversion
Source: "..\build\NETCOLLECT-Askpass.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\build\app\index.html";         DestDir: "{app}\app"; Flags: ignoreversion
Source: "..\assets\NETCOLLECT.ico";        DestDir: "{app}"; Flags: ignoreversion
Source: "..\README.md";                    DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{userprograms}\NETCOLLECT"; Filename: "{app}\NETCOLLECT.exe"; Comment: "Read-only network collector and topology viewer"
Name: "{userdesktop}\NETCOLLECT";  Filename: "{app}\NETCOLLECT.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\NETCOLLECT.exe"; Description: "Start NETCOLLECT"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM NETCOLLECT.exe"; Flags: runhidden; RunOnceId: "StopNetcollect"

[UninstallDelete]
; saved logins (DPAPI-encrypted), SSH known_hosts and the program's own Edge profile
Type: filesandordirs; Name: "{localappdata}\NETCOLLECT"

[Code]
const
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';
var
  HadOldAutostart: Boolean;

procedure Kill(const Exe: String);
var rc: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM ' + Exe, '', SW_HIDE, ewWaitUntilTerminated, rc);
end;

{ move a folder; RenameFile first (instant on the same drive), robocopy when that is not possible }
procedure MoveDir(const Src, Dst: String);
var rc: Integer;
begin
  if (not DirExists(Src)) or DirExists(Dst) then Exit;
  if RenameFile(Src, Dst) then Exit;
  Exec(ExpandConstant('{sys}\robocopy.exe'), '"' + Src + '" "' + Dst + '" /E /MOVE /R:1 /W:1 /NFL /NDL /NJH /NJS /NP', '', SW_HIDE, ewWaitUntilTerminated, rc);
end;

function OldDataDir(): String;
var s, f: AnsiString;
begin
  Result := ExpandConstant('{%USERPROFILE}\STP-Topology');
  f := ExpandConstant('{localappdata}\Programs\STP-Topology\datadir.txt');
  if FileExists(f) and LoadStringFromFile(f, s) then
  begin
    if Copy(s, 1, 3) = #$EF#$BB#$BF then Delete(s, 1, 3);
    s := Trim(s);
    if s <> '' then Result := s;
  end;
end;

{ upgrade from "STP Topology" 1.x / 2.x }
procedure MigrateFromStpTopology();
var oldProg: String;
begin
  oldProg := ExpandConstant('{localappdata}\Programs\STP-Topology');
  MoveDir(OldDataDir(), ExpandConstant('{%USERPROFILE}\NETCOLLECT'));
  MoveDir(ExpandConstant('{localappdata}\STP-Topology'), ExpandConstant('{localappdata}\NETCOLLECT'));
  HadOldAutostart := RegValueExists(HKCU, RunKey, 'STP-Topology');
  if HadOldAutostart then RegDeleteValue(HKCU, RunKey, 'STP-Topology');
  if DirExists(oldProg) then DelTree(oldProg, True, True, True);
  DelTree(ExpandConstant('{userprograms}\STP Topology'), True, True, True);
  DeleteFile(ExpandConstant('{userdesktop}\STP Topology.lnk'));
  RegDeleteKeyIncludingSubkeys(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\STP-Topology');
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Kill('NETCOLLECT.exe');
  Kill('STP-Topology.exe');
  Sleep(800);
  MigrateFromStpTopology();
  Result := '';
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if (CurStep = ssPostInstall) and HadOldAutostart then
    RegWriteStringValue(HKCU, RunKey, 'NETCOLLECT', '"' + ExpandConstant('{app}\NETCOLLECT.exe') + '" --background');
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var data: String;
begin
  if CurUninstallStep = usUninstall then
    RegDeleteValue(HKCU, RunKey, 'NETCOLLECT');
  if CurUninstallStep = usPostUninstall then
  begin
    data := ExpandConstant('{%USERPROFILE}\NETCOLLECT');
    if DirExists(data) and (not UninstallSilent()) then
      if MsgBox('Also delete your NETCOLLECT data folder?' + #13#10#13#10 + data + #13#10#13#10 +
                '(projects, collected switch output, scans, backups and logs)' + #13#10#13#10 + 'Choose No to keep it.',
                mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
        DelTree(data, True, True, True);
  end;
end;
