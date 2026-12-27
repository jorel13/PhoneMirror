; Build with installer\build.ps1, which passes AppVersion and SourceDir.
; scrcpy is downloaded during setup instead of bundled. See Docs\Licensing.md.
#define ScrcpyVersion "5.2"
#define ScrcpyFolder "scrcpy-win64-v" + ScrcpyVersion
#define ScrcpySha256 "f5f70ed1f7fa09577f1b6d79743623bfd52f325c5e4d3c37eec6771d8234e0fa"
; Test builds can override the address to check what happens when the download fails.
#ifndef ScrcpyUrl
  #define ScrcpyUrl "https://github.com/Genymobile/scrcpy/releases/download/v" + ScrcpyVersion + "/" + ScrcpyFolder + ".zip"
#endif

[Setup]
AppId={{6E0B4C52-7B0E-4B57-9A53-2E1D6C0F8A41}
AppName=PhoneMirror
AppVersion={#AppVersion}
AppVerName=PhoneMirror {#AppVersion}
AppPublisher=jorel13
VersionInfoVersion={#AppVersion}
DefaultDirName={localappdata}\Programs\PhoneMirror
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
; Same mutex as Program.cs, so setup and uninstall ask the user to exit the app first.
AppMutex=PhoneMirror
ArchiveExtraction=full
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
SetupIconFile=..\src\PhoneMirror.App\PhoneMirror.ico
UninstallDisplayIcon={app}\PhoneMirror.exe
OutputDir=..\dist
OutputBaseFilename=PhoneMirror-Setup-{#AppVersion}

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs
Source: "{#ScrcpyUrl}"; DestDir: "{app}\scrcpy"; DestName: "{#ScrcpyFolder}.zip"; ExternalSize: 27130459; Hash: "{#ScrcpySha256}"; Flags: external download extractarchive recursesubdirs ignoreversion; Check: ScrcpyNeeded

[Icons]
Name: "{autoprograms}\PhoneMirror"; Filename: "{app}\PhoneMirror.exe"

[Registry]
; The app writes this value when "Start PhoneMirror when I sign in" is on.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "PhoneMirror"; Flags: uninsdeletevalue dontcreatekey

[Run]
Filename: "{app}\PhoneMirror.exe"; Description: "Start PhoneMirror"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: filesandordirs; Name: "{app}\scrcpy"

[Code]
function ScrcpyNeeded: Boolean;
var
  Folder: String;
begin
  Folder := ExpandConstant('{app}\scrcpy\{#ScrcpyFolder}');
  Result := not (FileExists(Folder + '\scrcpy.exe') and FileExists(Folder + '\adb.exe') and FileExists(Folder + '\scrcpy-server'));
end;

function UpdateReadyMemo(Space, NewLine, MemoUserInfoInfo, MemoDirInfo, MemoTypeInfo, MemoComponentsInfo, MemoGroupInfo, MemoTasksInfo: String): String;
begin
  Result := MemoDirInfo;
  if ScrcpyNeeded then
    Result := Result + NewLine + NewLine + 'Download from github.com/Genymobile/scrcpy:' + NewLine +
      Space + 'scrcpy {#ScrcpyVersion} (12 MB), which shows the phone''s screen';
end;

{ Stops only programs running from our own scrcpy folder. An adb that belongs to another tool is left alone. }
procedure StopOwnTools;
var
  Locator, Service, Found, Item: Variant;
  I: Integer;
  Prefix, Path: String;
begin
  Prefix := Lowercase(ExpandConstant('{app}\scrcpy\'));
  try
    Locator := CreateOleObject('WbemScripting.SWbemLocator');
    Service := Locator.ConnectServer('.', 'root\cimv2');
    Found := Service.ExecQuery('SELECT * FROM Win32_Process WHERE Name = ''adb.exe'' OR Name = ''scrcpy.exe''');
    for I := 0 to Found.Count - 1 do
    begin
      Item := Found.ItemIndex(I);
      if not VarIsNull(Item.ExecutablePath) then
      begin
        Path := Item.ExecutablePath;
        if Pos(Prefix, Lowercase(Path)) = 1 then
        begin
          Log('Stopping ' + Path);
          Item.Terminate();
        end;
      end;
    end;
    Sleep(500);
  except
    Log('Could not check running tools: ' + GetExceptionMessage);
  end;
end;

procedure RemoveOldScrcpy;
var
  Entry: TFindRec;
  Root: String;
begin
  Root := ExpandConstant('{app}\scrcpy\');
  if FindFirst(Root + 'scrcpy-win64-*', Entry) then
  try
    repeat
      if CompareText(Entry.Name, '{#ScrcpyFolder}') <> 0 then
      begin
        StopOwnTools;
        DelTree(Root + Entry.Name, True, True, True);
      end;
    until not FindNext(Entry);
  finally
    FindClose(Entry);
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then RemoveOldScrcpy;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then StopOwnTools;
end;
