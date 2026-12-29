; Installer. Built by build.sh, which passes Version; with Test it installs for the current user only and touches nothing outside its folder.
#ifdef Test
  #define Id "GoogleSapiTest"
  #define Name "SAPI Link test"
  #define OldName "Google Voices test"
  #define App "..\..\out\test\app"
#else
  #define Id "GoogleSapi"
  #define Name "SAPI Link for Google TTS"
  #define OldName "Google Voices for SAPI 5"
  #define App "..\..\out\app"
#endif

[Setup]
AppId={#Id}
AppName={#Name}
AppVersion={#Version}
AppVerName={#Name} {#Version}
AppPublisher=ilyaru91
AppPublisherURL=https://github.com/ilyaru91/google-sapi
VersionInfoVersion={#Version}.0.0
UninstallDisplayName={#Name}
UninstallDisplayIcon={app}\GoogleSapi.exe
DefaultDirName={autopf}\GoogleSapi
; The place is fixed: the manager and the registration expect it.
DisableDirPage=yes
DisableProgramGroupPage=yes
UsePreviousAppDir=no
#ifdef Test
PrivilegesRequired=lowest
OutputDir=..\..\out\test
#else
PrivilegesRequired=admin
OutputDir=..\..\out\release
#endif
OutputBaseFilename=GoogleSapi-Setup-{#Version}
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
#ifdef Test
Compression=lzma2/fast
#else
Compression=lzma2/max
#endif
SolidCompression=yes
WizardStyle=modern
ShowLanguageDialog=yes
AllowCancelDuringInstall=no
; Never close or restart the screen reader that speaks with our voice. Files in use are renamed instead, see Free.
CloseApplications=no
RestartApplications=no

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"
Name: "he"; MessagesFile: "compiler:Languages\Hebrew.isl"

[Messages]
en.ConfirmUninstall=Remove %1 and all its voices?%n%nIf NVDA or another program uses Google TTS, switch to another voice first.
ru.ConfirmUninstall=Удалить %1 и все голоса?%n%nЕсли Google TTS выбран в NVDA или другой программе, сначала переключитесь на другой голос.
he.ConfirmUninstall=להסיר את %1 ואת כל הקולות?%n%nאם Google TTS נבחר ב-NVDA או בתוכנה אחרת, יש לעבור קודם לקול אחר.
en.FinishedLabel=The program is installed. Choose or download a voice in the manager, then restart NVDA and other speaking programs. The voice is called Google TTS.
ru.FinishedLabel=Программа установлена. Выберите или скачайте голос в менеджере, затем перезапустите NVDA и другие говорящие программы. Голос называется Google TTS.
he.FinishedLabel=התוכנה הותקנה. יש לבחור או להוריד קול במנהל, ואז להפעיל מחדש את NVDA ותוכנות מדברות אחרות. שם הקול הוא Google TTS.

[CustomMessages]
en.OpenManager=Open the voice manager
ru.OpenManager=Открыть менеджер голосов
he.OpenManager=פתיחת מנהל הקולות
en.NotRegistered=The files are copied, but the voice could not be registered. Run the installer again.
ru.NotRegistered=Файлы скопированы, но голос не удалось зарегистрировать. Запустите установщик ещё раз.
he.NotRegistered=הקבצים הועתקו, אבל רישום הקול נכשל. יש להפעיל שוב את תוכנית ההתקנה.

[Files]
Source: "{#App}\GoogleSapi.exe"; DestDir: "{app}"; Flags: ignoreversion; BeforeInstall: Free('GoogleSapi.exe')
Source: "{#App}\GoogleSapiEngine.dll"; DestDir: "{app}"; Flags: ignoreversion; BeforeInstall: Free('GoogleSapiEngine.dll')
Source: "{#App}\node.exe"; DestDir: "{app}"; Flags: ignoreversion; BeforeInstall: Free('node.exe')
; Voices are left out: the manager downloads them from Google.
Source: "{#App}\server\*"; DestDir: "{app}\server"; Flags: ignoreversion recursesubdirs
Source: "{#App}\engine\*"; DestDir: "{app}\engine"; Flags: ignoreversion recursesubdirs
Source: "{#App}\licenses\*"; DestDir: "{app}\licenses"; Flags: ignoreversion recursesubdirs
Source: "{#App}\README.*.txt"; DestDir: "{app}"; Flags: ignoreversion

; The name was another one before 1.15.
[InstallDelete]
#ifdef Test
Type: files; Name: "{app}\..\{#OldName}.lnk"
#else
Type: files; Name: "{autoprograms}\{#OldName}.lnk"
#endif

[Icons]
#ifdef Test
Name: "{app}\..\{#Name}"; Filename: "{app}\GoogleSapi.exe"; WorkingDir: "{app}"
#else
Name: "{autoprograms}\{#Name}"; Filename: "{app}\GoogleSapi.exe"; WorkingDir: "{app}"
#endif

[Run]
Filename: "{app}\GoogleSapi.exe"; Parameters: "--first {language}"; Description: "{cm:OpenManager}"; Flags: postinstall nowait skipifsilent runasoriginaluser

[Code]
var
  Failed: Boolean;

function Manager(Exe, Parameters: String): Boolean;
var
  Code: Integer;
begin
  Result := Exec(Exe, Parameters, '', SW_HIDE, ewWaitUntilTerminated, Code) and (Code = 0);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  ExtractTemporaryFile('GoogleSapi.exe');
  Result := '';
end;

{ Moves away a file that a speaking program may be using, right before the new one is written. }
procedure Free(Name: String);
begin
  if FileExists(ExpandConstant('{app}\') + Name) then
    Manager(ExpandConstant('{tmp}\GoogleSapi.exe'), '--free "' + ExpandConstant('{app}\') + Name + '"');
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if (CurStep = ssPostInstall) and not Manager(ExpandConstant('{app}\GoogleSapi.exe'), '--register') then
  begin
    Failed := True;
    SuppressibleMsgBox(CustomMessage('NotRegistered'), mbError, MB_OK, IDOK);
  end;
end;

{ The updater in the manager looks at this. }
function GetCustomSetupExitCode: Integer;
begin
  if Failed then Result := 20 else Result := 0;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
    Manager(ExpandConstant('{app}\GoogleSapi.exe'), '--unregister');
end;
