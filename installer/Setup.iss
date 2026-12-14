; Claude Profiles - Inno Setup 6 installer script
; Built by the GitHub release workflow, or locally with:  build.bat installer
; Command line:  ISCC.exe installer\Setup.iss   (needs dist\ClaudeProfiles.exe first)
; The version is read from the exe, so the only place to change it is <Version> in the .csproj.
; CI can override it with /DAppVersion=1.2.3

#define AppName "Claude Profiles"
#define AppExe "ClaudeProfiles.exe"
#define SourceExe "..\dist\ClaudeProfiles.exe"
#ifndef AppVersion
  #define FullVersion GetVersionNumbersString(SourceExe)
  #define AppVersion Copy(FullVersion, 1, RPos(".", FullVersion) - 1)
#endif

[Setup]
; Keep this GUID: it is how Windows recognises an upgrade of the same app.
AppId={{6F2B8C1E-4D7A-4B35-9E0C-A1D83F5C7B92}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=Claude Profiles (community project)
AppPublisherURL=https://github.com/Defineci/claude-profiles
AppSupportURL=https://github.com/Defineci/claude-profiles/issues
AppUpdatesURL=https://github.com/Defineci/claude-profiles/releases
DefaultDirName={autopf}\ClaudeProfiles
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
OutputDir=..\installer-out
OutputBaseFilename=ClaudeProfiles-Setup
SetupIconFile=..\src\ClaudeLauncher\Assets\app.ico
UninstallDisplayIcon={app}\{#AppExe}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
#if FileExists(CompilerPath + "Languages\Turkish.isl")
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"
#endif
#if FileExists(CompilerPath + "Languages\Spanish.isl")
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"
#endif
#if FileExists(CompilerPath + "Languages\German.isl")
Name: "german"; MessagesFile: "compiler:Languages\German.isl"
#endif
#if FileExists(CompilerPath + "Languages\French.isl")
Name: "french"; MessagesFile: "compiler:Languages\French.isl"
#endif
#if FileExists(CompilerPath + "Languages\BrazilianPortuguese.isl")
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
#endif
#if FileExists(CompilerPath + "Languages\Italian.isl")
Name: "italian"; MessagesFile: "compiler:Languages\Italian.isl"
#endif
#if FileExists(CompilerPath + "Languages\Russian.isl")
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"
#endif
#if FileExists(CompilerPath + "Languages\Japanese.isl")
Name: "japanese"; MessagesFile: "compiler:Languages\Japanese.isl"
#endif

[CustomMessages]
english.DesktopIcon=Create a desktop shortcut
english.StartWithWindows=Start with Windows (in the background, in the system tray)
english.LaunchApp=Start Claude Profiles now
english.LangCode=en
#if FileExists(CompilerPath + "Languages\Turkish.isl")
[CustomMessages]
turkish.DesktopIcon=Masaüstüne kısayol ekle
turkish.StartWithWindows=Windows ile birlikte başlat (arka planda, görev çubuğunda)
turkish.LaunchApp=Claude Profiles'ı şimdi başlat
turkish.LangCode=tr
#endif
#if FileExists(CompilerPath + "Languages\Spanish.isl")
[CustomMessages]
spanish.DesktopIcon=Crear un acceso directo en el escritorio
spanish.StartWithWindows=Iniciar con Windows (en segundo plano, en la bandeja del sistema)
spanish.LaunchApp=Iniciar Claude Profiles ahora
spanish.LangCode=es
#endif
#if FileExists(CompilerPath + "Languages\German.isl")
[CustomMessages]
german.DesktopIcon=Desktop-Verknüpfung erstellen
german.StartWithWindows=Mit Windows starten (im Hintergrund, im Infobereich der Taskleiste)
german.LaunchApp=Claude Profiles jetzt starten
german.LangCode=de
#endif
#if FileExists(CompilerPath + "Languages\French.isl")
[CustomMessages]
french.DesktopIcon=Créer un raccourci sur le Bureau
french.StartWithWindows=Démarrer avec Windows (en arrière-plan, dans la zone de notification)
french.LaunchApp=Lancer Claude Profiles maintenant
french.LangCode=fr
#endif
#if FileExists(CompilerPath + "Languages\BrazilianPortuguese.isl")
[CustomMessages]
brazilianportuguese.DesktopIcon=Criar um atalho na área de trabalho
brazilianportuguese.StartWithWindows=Iniciar com o Windows (em segundo plano, na bandeja do sistema)
brazilianportuguese.LaunchApp=Iniciar o Claude Profiles agora
brazilianportuguese.LangCode=pt
#endif
#if FileExists(CompilerPath + "Languages\Italian.isl")
[CustomMessages]
italian.DesktopIcon=Crea un collegamento sul desktop
italian.StartWithWindows=Avvia con Windows (in background, nell'area di notifica)
italian.LaunchApp=Avvia Claude Profiles ora
italian.LangCode=it
#endif
#if FileExists(CompilerPath + "Languages\Russian.isl")
[CustomMessages]
russian.DesktopIcon=Создать ярлык на рабочем столе
russian.StartWithWindows=Запускать вместе с Windows (в фоне, в области уведомлений)
russian.LaunchApp=Запустить Claude Profiles сейчас
russian.LangCode=ru
#endif
#if FileExists(CompilerPath + "Languages\Japanese.isl")
[CustomMessages]
japanese.DesktopIcon=デスクトップにショートカットを作成する
japanese.StartWithWindows=Windows の起動時に開始する（バックグラウンド、通知領域）
japanese.LaunchApp=今すぐ Claude Profiles を起動する
japanese.LangCode=ja
#endif

[Tasks]
Name: "desktopicon"; Description: "{cm:DesktopIcon}"; Flags: unchecked
Name: "startup"; Description: "{cm:StartWithWindows}"; Flags: unchecked

[Files]
Source: "{#SourceExe}"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
; An update must not delete and re-create the shortcuts (the desktop icon would vanish and come back): they are only created
; when missing. They point at the same exe path, so an existing shortcut keeps working as it is.
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"; Check: StartMenuShortcutMissing
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon; Check: DesktopShortcutMissing

[Registry]
; The language picked in this setup becomes the app's language (the app reads it on its next start; the
; Settings page can still change it later). A silent update keeps whatever the person chose in the app.
Root: HKCU; Subkey: "Software\ClaudeProfiles"; ValueType: string; ValueName: "InstallLanguage"; ValueData: "{cm:LangCode}"; Flags: uninsdeletekey; Check: not WizardSilent
; Same entry the app's own "Start with Windows" switch writes (same value name and format).
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "ClaudeProfiles"; ValueData: """{app}\{#AppExe}"" --minimized"; Tasks: startup

[Run]
; Normal install: the usual "start now" checkbox on the last page.
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchApp}"; Flags: nowait postinstall skipifsilent
; Update started from inside the app (silent): start the new version again.
Filename: "{app}\{#AppExe}"; Parameters: "--restart"; Flags: nowait runasoriginaluser; Check: RelaunchRequested

[UninstallRun]
; 1) remove the skill bridge entry from the profiles' settings  2) close running copies  3) remove the startup entry
Filename: "{app}\{#AppExe}"; Parameters: "--cleanup"; Flags: runhidden waituntilterminated; RunOnceId: "RemoveBridge"
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM {#AppExe}"; Flags: runhidden waituntilterminated; RunOnceId: "CloseApp"
Filename: "{sys}\reg.exe"; Parameters: "delete ""HKCU\Software\Microsoft\Windows\CurrentVersion\Run"" /v ClaudeProfiles /f"; Flags: runhidden waituntilterminated; RunOnceId: "RemoveStartup"
Filename: "{sys}\reg.exe"; Parameters: "delete ""HKCU\Software\Microsoft\Windows\CurrentVersion\Run"" /v ClaudeProfilleri /f"; Flags: runhidden waituntilterminated; RunOnceId: "RemoveOldStartup"

[Code]
// Before installing or updating, close running copies (the tray app and the --mcp bridge processes
// that Claude started); otherwise the exe is "in use" and cannot be replaced.
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  ResultCode: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM {#AppExe}', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Result := '';
end;

function StartMenuShortcutMissing: Boolean;
begin
  Result := not FileExists(ExpandConstant('{autoprograms}\{#AppName}.lnk'));
end;

function DesktopShortcutMissing: Boolean;
begin
  Result := not FileExists(ExpandConstant('{autodesktop}\{#AppName}.lnk'));
end;

function RelaunchRequested: Boolean;
begin
  Result := ExpandConstant('{param:RELAUNCH|0}') = '1';
end;
