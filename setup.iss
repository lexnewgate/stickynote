#ifndef ProductName
  #define ProductName "StickyNote"
#endif
#ifndef InstanceName
  #define InstanceName "StickyNote_Desktop_1"
#endif

[Setup]
AppId=lexnewgate.{#ProductName}
AppName={#ProductName}
AppVersion={#AppVersion}
AppPublisher=lexnewgate
AppPublisherURL=https://github.com/lexnewgate/stickynote
AppUpdatesURL=https://github.com/lexnewgate/stickynote/releases
VersionInfoVersion={#AppVersion}.0
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
DefaultDirName={localappdata}\Programs\{#ProductName}
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableWelcomePage=yes
DisableReadyPage=yes
DisableFinishedPage=yes
WizardStyle=modern dynamic
ShowLanguageDialog=no
UninstallDisplayIcon={app}\StickyNote.exe
SetupIconFile=src\StickyNote.ico
AppMutex=Local\{#InstanceName}
SetupMutex=Local\{#InstanceName}_Setup
CloseApplications=no
RestartApplications=no
OutputDir=artifacts
OutputBaseFilename=StickyNote-Setup
Compression=lzma2/fast
SolidCompression=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "chinese"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"

[CustomMessages]
english.Startup=Start when I sign in to Windows
chinese.Startup=登录 Windows 时自动启动
english.ChangeDir=Change folder...
chinese.ChangeDir=更改目录…
english.Location=Install for this user
chinese.Location=安装到当前用户的目录

[Messages]
english.SetupAppRunningError=%1 is running. Choose Quit from its system tray menu, then click OK.
chinese.SetupAppRunningError=%1 正在运行。请右键单击系统托盘中的便签图标，选择“退出”，然后点击“确定”。
english.UninstallAppRunningError=%1 is running. Choose Quit from its system tray menu, then click OK.
chinese.UninstallAppRunningError=%1 正在运行。请右键单击系统托盘中的便签图标，选择“退出”，然后点击“确定”。

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"
Name: "startup"; Description: "{cm:Startup}"; Flags: unchecked

[Files]
Source: "{#Dist}\StickyNote.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Dist}\tools\gh.exe"; DestDir: "{app}\tools"; Flags: ignoreversion
Source: "{#Dist}\licenses\*"; DestDir: "{app}\licenses"; Flags: ignoreversion
Source: "{#Dist}\LICENSE"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{userprograms}\{#ProductName}"; Filename: "{app}\StickyNote.exe"
Name: "{userdesktop}\{#ProductName}"; Filename: "{app}\StickyNote.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\StickyNote.exe"; WorkingDir: "{app}"; Flags: nowait; Check: LaunchAfterSetup

[Code]
const
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';
  RunName = '{#ProductName}';

var
  Destination: TNewStaticText;

function Updating: Boolean;
begin
  Result := ExpandConstant('{param:UPDATE|0}') = '1';
end;

function LaunchAfterSetup: Boolean;
begin
  Result := Updating or not WizardSilent;
end;

function InitializeSetup: Boolean;
var
  I: Integer;
begin
  Result := True;
  if Updating then
    for I := 1 to 150 do begin
      if not CheckForMutexes('Local\{#InstanceName}') then Break;
      Sleep(100);
    end;
end;

procedure ChangeDir(Sender: TObject);
var
  Dir: String;
begin
  Dir := WizardForm.DirEdit.Text;
  if BrowseForFolder(ExpandConstant('{cm:Location}'), Dir, True) then begin
    Dir := AddBackslash(Dir) + '{#ProductName}';
    WizardForm.DirEdit.Text := Dir;
    Destination.Caption := Dir;
  end;
end;

procedure InitializeWizard;
var
  Button: TNewButton;
begin
  if RegValueExists(HKCU, RunKey, RunName) then
    WizardSelectTasks('startup')
  else
    WizardSelectTasks('!startup');

  WizardForm.TasksList.Height := ScaleY(90);
  Button := TNewButton.Create(WizardForm);
  Button.Parent := WizardForm.SelectTasksPage;
  Button.Caption := ExpandConstant('{cm:ChangeDir}');
  Button.SetBounds(WizardForm.TasksList.Left, WizardForm.TasksList.Top + ScaleY(105), ScaleX(128), ScaleY(25));
  Button.OnClick := @ChangeDir;
  Button.Enabled := WizardForm.PrevAppDir = '';

  Destination := TNewStaticText.Create(WizardForm);
  Destination.Parent := WizardForm.SelectTasksPage;
  Destination.AutoSize := False;
  Destination.WordWrap := True;
  Destination.SetBounds(Button.Left, Button.Top + ScaleY(32), WizardForm.TasksList.Width, ScaleY(48));
  Destination.Caption := WizardForm.DirEdit.Text;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep <> ssPostInstall then Exit;
  if (Updating and RegValueExists(HKCU, RunKey, RunName)) or
     (not Updating and WizardIsTaskSelected('startup')) then
    RegWriteStringValue(HKCU, RunKey, RunName, '"' + ExpandConstant('{app}\StickyNote.exe') + '"')
  else if not Updating then
    RegDeleteValue(HKCU, RunKey, RunName);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Current: String;
begin
  if (CurUninstallStep = usUninstall) and RegQueryStringValue(HKCU, RunKey, RunName, Current) and
    (CompareText(Current, '"' + ExpandConstant('{app}\StickyNote.exe') + '"') = 0) then
    RegDeleteValue(HKCU, RunKey, RunName);
end;
