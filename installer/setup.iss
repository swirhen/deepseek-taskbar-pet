; build.ps1 から、版と発行済みファイルの場所を渡してコンパイルする
#ifndef AppVersion
  #error build.ps1 から実行してください
#endif
#define AppName "DeepSeek Taskbar Pet"
#define Exe "DeepSeekTaskbarPet.exe"
#define Root ".."

[Setup]
AppId={{6E0C0B52-6E0B-4C0E-9D5B-3B1C5E8E7A41}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
DefaultDirName={%USERPROFILE}\.ds-taskbar-pet
DisableDirPage=yes
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
ShowLanguageDialog=yes
LanguageDetectionMethod=uilanguage
; 動いているペットは [Code] で止める
CloseApplications=no
OutputDir={#Root}\dist
OutputBaseFilename=DeepSeekTaskbarPet-Setup-{#AppVersion}
SetupIconFile={#Root}\assets\pet.ico
UninstallDisplayIcon={app}\app\{#Exe}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "ja"; MessagesFile: "compiler:Languages\Japanese.isl"
Name: "cn"; MessagesFile: "ChineseSimplified.isl"

[CustomMessages]
ja.TaskGroup=通知を受け取るアプリ:
cn.TaskGroup=接收哪些应用的通知:
ja.TaskCodex=Codex にフックを登録する
cn.TaskCodex=在 Codex 中登记钩子
ja.TaskDsh=DeepSeek Harness にプラグインを登録する
cn.TaskDsh=在 DeepSeek Harness 中登记插件
ja.TaskOther=そのほか:
cn.TaskOther=其他:
ja.TaskStartup=Windows にサインインしたときに起動する
cn.TaskStartup=登录 Windows 时自动启动
ja.Launch=ペットを起動する
cn.Launch=启动桌宠
ja.NoteCodex=Codex でフックの確認を求められたら、承認してください。承認するまで、ペットには通知されません。
cn.NoteCodex=如果 Codex 要求确认钩子，请批准。批准之前，桌宠不会收到通知。
ja.NoteDsh=DeepSeek Harness が動いている場合は、再起動してください。
cn.NoteDsh=如果 DeepSeek Harness 正在运行，请重新启动它。
ja.FailedSettings=設定ファイルを用意できませんでした。インストール先の settings.json に書き間違いがないか確かめてください。
cn.FailedSettings=无法准备设置文件。请检查安装文件夹中的 settings.json 是否有书写错误。
ja.FailedCodex=Codex にフックを登録できませんでした。インストール先の install-hooks.ps1 を実行すると、理由を確かめられます。
cn.FailedCodex=无法在 Codex 中登记钩子。运行安装文件夹中的 install-hooks.ps1 可以查看原因。
ja.FailedDsh=DeepSeek Harness にプラグインを登録できませんでした。インストール先の install-dsh.ps1 を実行すると、理由を確かめられます。
cn.FailedDsh=无法在 DeepSeek Harness 中登记插件。运行安装文件夹中的 install-dsh.ps1 可以查看原因。
ja.DeleteSettings=設定とセリフのファイルも削除しますか？%n%n残しておくと、次にインストールしたときに同じ設定を使えます。
cn.DeleteSettings=要同时删除设置和台词文件吗？%n%n如果保留，下次安装时可以继续使用相同的设置。

[Tasks]
Name: "codex"; Description: "{cm:TaskCodex}"; GroupDescription: "{cm:TaskGroup}"; Check: CodexFound
Name: "dsh"; Description: "{cm:TaskDsh}"; GroupDescription: "{cm:TaskGroup}"; Check: DshFound
Name: "startup"; Description: "{cm:TaskStartup}"; GroupDescription: "{cm:TaskOther}"; Flags: unchecked

[InstallDelete]
; 前の版にだけあったファイルを残さない
Type: filesandordirs; Name: "{app}\app"

[Files]
Source: "{#Stage}\*"; DestDir: "{app}\app"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#Root}\dsh\taskbar-pet.mjs"; DestDir: "{app}\dsh"; Flags: ignoreversion
Source: "{#Root}\install-hooks.ps1"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Root}\install-dsh.ps1"; DestDir: "{app}"; Flags: ignoreversion
; 言語を切り替えると、書き換えたセリフがここに残る。上書きも、確認なしの削除もしない
Source: "{#Root}\settings.json_ja"; DestDir: "{app}"; Flags: onlyifdoesntexist uninsneveruninstall
Source: "{#Root}\settings.json_cn"; DestDir: "{app}"; Flags: onlyifdoesntexist uninsneveruninstall

[Icons]
Name: "{userprograms}\{#AppName}"; Filename: "{app}\app\{#Exe}"
Name: "{userstartup}\{#AppName}"; Filename: "{app}\app\{#Exe}"; Tasks: startup

[Run]
Filename: "{app}\app\{#Exe}"; Description: "{cm:Launch}"; Flags: nowait postinstall skipifsilent

[Code]
function HomeOf(const Variable, Folder: String): String;
begin
  Result := GetEnv(Variable);
  if Result = '' then Result := AddBackslash(GetEnv('USERPROFILE')) + Folder;
end;

function CodexFound: Boolean;
begin
  Result := DirExists(HomeOf('CODEX_HOME', '.codex'));
end;

function DshFound: Boolean;
begin
  Result := DirExists(HomeOf('DSH_HOME', '.dsh'));
end;

procedure StopPet;
var
  Code: Integer;
begin
  // 終わった直後は、ファイルがまだ使用中のことがある
  if Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM {#Exe}', '', SW_HIDE, ewWaitUntilTerminated, Code) and (Code = 0) then Sleep(800);
end;

function RunScript(const Name, Args: String): Boolean;
var
  Code: Integer;
begin
  Result := Exec(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'),
    '-NoProfile -ExecutionPolicy Bypass -File "' + ExpandConstant('{app}\') + Name + '" ' + Args,
    '', SW_HIDE, ewWaitUntilTerminated, Code) and (Code = 0);
end;

procedure Warn(const Name: String);
begin
  SuppressibleMsgBox(CustomMessage(Name), mbError, MB_OK, IDOK);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  StopPet;
  Result := '';
end;

// 初めてなら選んだ言語の設定を settings.json にコピーし、すでにあれば位置などを引き継いで言語だけを切り替える
function PrepareSettings: Boolean;
var
  Code: Integer;
begin
  if not FileExists(ExpandConstant('{app}\settings.json')) then
    Result := CopyFile(ExpandConstant('{app}\settings.json_{language}'), ExpandConstant('{app}\settings.json'), True)
  else
    Result := Exec(ExpandConstant('{app}\app\{#Exe}'), '--language ' + ActiveLanguage, '', SW_HIDE, ewWaitUntilTerminated, Code) and (Code = 0);
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep <> ssPostInstall then Exit;
  if not PrepareSettings then Warn('FailedSettings');
  if WizardIsTaskSelected('codex') and not RunScript('install-hooks.ps1', '') then Warn('FailedCodex');
  if WizardIsTaskSelected('dsh') and not RunScript('install-dsh.ps1', '') then Warn('FailedDsh');
end;

procedure CurPageChanged(CurPageID: Integer);
var
  Note: String;
begin
  if CurPageID <> wpFinished then Exit;
  Note := '';
  if WizardIsTaskSelected('codex') then Note := Note + #13#10#13#10 + CustomMessage('NoteCodex');
  if WizardIsTaskSelected('dsh') then Note := Note + #13#10#13#10 + CustomMessage('NoteDsh');
  if Note = '' then Exit;
  WizardForm.FinishedLabel.Caption := WizardForm.FinishedLabel.Caption + Note;
  WizardForm.FinishedLabel.AdjustHeight;
  WizardForm.RunList.Top := WizardForm.FinishedLabel.Top + WizardForm.FinishedLabel.Height + ScaleY(12);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep <> usUninstall then Exit;
  StopPet;
  if CodexFound then RunScript('install-hooks.ps1', '-Remove');
  if DshFound then RunScript('install-dsh.ps1', '-Remove');
  if SuppressibleMsgBox(CustomMessage('DeleteSettings'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2, IDNO) = IDYES then
  begin
    DeleteFile(ExpandConstant('{app}\settings.json'));
    DeleteFile(ExpandConstant('{app}\settings.json_ja'));
    DeleteFile(ExpandConstant('{app}\settings.json_cn'));
  end;
end;
