; The Vader5 Hub installer. Built by Build.Vader.ps1 at the repository root.
#ifndef AppVersion
  #define AppVersion "1.1.0"
#endif
#ifndef PackageDir
  #define PackageDir "..\artifacts\vader\package"
#endif
#ifndef DesktopRuntime
  #error Pass /DDesktopRuntime=<path to windowsdesktop-runtime-10.x-win-x64.exe> (Build.Vader.ps1 does this).
#endif
#define AppName "Vader5 Hub"
#define AppExe "Vader5Hub.exe"
#define ServiceName "Vader5Hub"
#define DataFolder "Vader5 Hub"
#define HidHideInstaller "HidHide_1.5.230_x64.exe"
#define RuntimeInstaller "windowsdesktop-runtime-win-x64.exe"

[Setup]
AppId={{C006514F-3A28-4E4E-8DB9-07C8E096348D}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=Rayekkk
AppPublisherURL=https://github.com/Rayekkk/Vader5Hub
AppSupportURL=https://github.com/Rayekkk/Vader5Hub/issues
AppUpdatesURL=https://github.com/Rayekkk/Vader5Hub/releases
LicenseFile=..\LICENSE
DefaultDirName={autopf}\{#AppName}
UsePreviousAppDir=no
DisableDirPage=yes
DisableProgramGroupPage=yes
DefaultGroupName={#AppName}
ArchitecturesAllowed=x64os
ArchitecturesInstallIn64BitMode=x64os
MinVersion=10.0.19045
PrivilegesRequired=admin
OutputDir=..\artifacts\vader\installer
OutputBaseFilename=Vader5Hub-{#AppVersion}-Setup-x64
SetupIconFile=..\assets\Vader5Hub.ico
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
CloseApplications=yes
RestartApplications=no
SetupLogging=yes
ShowLanguageDialog=no
LanguageDetectionMethod=uilanguage
UsePreviousLanguage=no
VersionInfoVersion={#AppVersion}.0
VersionInfoCompany=Rayekkk
VersionInfoProductName={#AppName}
VersionInfoDescription={#AppName} Setup

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "polish"; MessagesFile: "compiler:Languages\Polish.isl"
Name: "german"; MessagesFile: "compiler:Languages\German.isl"
Name: "french"; MessagesFile: "compiler:Languages\French.isl"
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
Name: "italian"; MessagesFile: "compiler:Languages\Italian.isl"
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"

[CustomMessages]
english.DesktopShortcut=Create a desktop shortcut
polish.DesktopShortcut=Utwórz skrót na pulpicie
english.Launch=Open {#AppName}
polish.Launch=Uruchom {#AppName}
english.Components=Installs {#AppName}: its controller service, its tray icon (started at every sign-in) and the HidHide driver (it hides the controller's duplicate XInput pad from Steam). The .NET 10 Desktop Runtime is installed only if it is missing. A driver installation may briefly reconnect USB devices. Restart Windows if requested. The controller firmware is not changed.
polish.Components=Instaluje {#AppName}: usługę kontrolera, ikonę w zasobniku (uruchamianą przy każdym logowaniu) oraz sterownik HidHide (ukrywa przed Steamem zdublowany pad XInput). Środowisko .NET 10 Desktop Runtime jest instalowane tylko wtedy, gdy go brakuje. Podczas instalacji sterownika urządzenia USB mogą się na chwilę rozłączyć. Uruchom ponownie Windows, jeśli pojawi się taka prośba. Firmware pada nie jest zmieniany.
english.ReplacesOld=The previous version (Vader InputBridge) is removed first. Its settings and profile backups are kept and move to {#AppName}.
polish.ReplacesOld=Najpierw zostanie usunięta poprzednia wersja (Vader InputBridge). Jej ustawienia i kopie profili zostaną zachowane i przejdą do {#AppName}.
english.Preparing=Removing the previous version and stopping the controller service...
polish.Preparing=Usuwanie poprzedniej wersji i zatrzymywanie usługi kontrolera...
english.Configuring=Installing HidHide and configuring {#AppName}. This may take a minute...
polish.Configuring=Instalowanie HidHide i konfigurowanie {#AppName}. To może chwilę potrwać...
english.Failed={#AppName} setup could not complete (%1, code %2). Restart Windows if a driver installation is pending, then run this installer again.
polish.Failed=Nie udało się dokończyć instalacji {#AppName} (%1, kod %2). Jeśli instalacja sterownika czeka na restart, uruchom ponownie Windows i jeszcze raz ten instalator.
english.CloseOld=Exit the previous version (Vader InputBridge) from its system tray menu and close its window before continuing.
polish.CloseOld=Zamknij poprzednią wersję (Vader InputBridge) z menu w zasobniku systemowym i zamknij jej okno, zanim przejdziesz dalej.
english.OldRemovalFailed=The previous version (Vader InputBridge) could not be removed (code %1). Uninstall it from Settings > Apps, then run this installer again.
polish.OldRemovalFailed=Nie udało się usunąć poprzedniej wersji (Vader InputBridge) (kod %1). Odinstaluj ją w Ustawieniach > Aplikacje, a potem jeszcze raz uruchom ten instalator.
english.ServiceTaken=Another service is installed under the name {#ServiceName} (%1). It will not be modified. Remove it, then run this installer again.
polish.ServiceTaken=Pod nazwą {#ServiceName} jest zainstalowana inna usługa (%1). Nie zostanie zmieniona. Usuń ją, a potem jeszcze raz uruchom ten instalator.
english.RemovalFailed=The controller service or its device-hiding rule could not be removed (code %1). Files have been kept. See %2.
polish.RemovalFailed=Nie udało się usunąć usługi kontrolera albo jej reguły ukrywania urządzeń (kod %1). Pliki zostały zachowane. Zobacz %2.
german.DesktopShortcut=Desktopverknüpfung erstellen
german.Launch={#AppName} öffnen
german.Components=Installiert {#AppName}: den Controller-Dienst, das Symbol im Infobereich (startet bei jeder Anmeldung) und den HidHide-Treiber (er verbirgt den doppelten XInput-Controller vor Steam). Die .NET 10 Desktop Runtime wird nur installiert, wenn sie fehlt. Bei der Treiberinstallation können USB-Geräte kurz neu verbunden werden. Starten Sie Windows neu, wenn Sie dazu aufgefordert werden. Die Firmware des Controllers wird nicht verändert.
german.ReplacesOld=Zuerst wird die vorherige Version (Vader InputBridge) entfernt. Ihre Einstellungen und Profilsicherungen bleiben erhalten und gehen an {#AppName} über.
german.Preparing=Die vorherige Version wird entfernt und der Controller-Dienst wird beendet...
german.Configuring=HidHide wird installiert und {#AppName} wird eingerichtet. Dies kann eine Minute dauern...
german.Failed=Die Einrichtung von {#AppName} konnte nicht abgeschlossen werden (%1, Code %2). Starten Sie Windows neu, falls eine Treiberinstallation aussteht, und führen Sie dieses Installationsprogramm dann erneut aus.
german.CloseOld=Beenden Sie die vorherige Version (Vader InputBridge) über ihr Menü im Infobereich und schließen Sie ihr Fenster, bevor Sie fortfahren.
german.OldRemovalFailed=Die vorherige Version (Vader InputBridge) konnte nicht entfernt werden (Code %1). Deinstallieren Sie sie unter Einstellungen > Apps und führen Sie dieses Installationsprogramm dann erneut aus.
german.ServiceTaken=Unter dem Namen {#ServiceName} ist ein anderer Dienst installiert (%1). Er wird nicht verändert. Entfernen Sie ihn und führen Sie dieses Installationsprogramm dann erneut aus.
german.RemovalFailed=Der Controller-Dienst oder seine Regel zum Ausblenden von Geräten konnte nicht entfernt werden (Code %1). Die Dateien wurden behalten. Siehe %2.
french.DesktopShortcut=Créer un raccourci sur le Bureau
french.Launch=Ouvrir {#AppName}
french.Components=Installe {#AppName} : son service de manette, son icône dans la zone de notification (lancée à chaque ouverture de session) et le pilote HidHide (il masque à Steam la manette XInput que la manette déclare en double). Le .NET 10 Desktop Runtime n’est installé que s’il est absent. L’installation d’un pilote peut reconnecter brièvement les périphériques USB. Redémarrez Windows si cela vous est demandé. Le firmware de la manette n’est pas modifié.
french.ReplacesOld=La version précédente (Vader InputBridge) est d’abord supprimée. Ses réglages et ses sauvegardes de profils sont conservés et passent dans {#AppName}.
french.Preparing=Suppression de la version précédente et arrêt du service de la manette...
french.Configuring=Installation de HidHide et configuration de {#AppName}. Cela peut prendre une minute...
french.Failed=L’installation de {#AppName} n’a pas pu se terminer (%1, code %2). Si l’installation d’un pilote attend un redémarrage, redémarrez Windows, puis relancez ce programme d’installation.
french.CloseOld=Quittez la version précédente (Vader InputBridge) depuis son menu dans la zone de notification et fermez sa fenêtre avant de continuer.
french.OldRemovalFailed=Impossible de supprimer la version précédente (Vader InputBridge) (code %1). Désinstallez-la depuis Paramètres > Applications, puis relancez ce programme d’installation.
french.ServiceTaken=Un autre service est installé sous le nom {#ServiceName} (%1). Il ne sera pas modifié. Supprimez-le, puis relancez ce programme d’installation.
french.RemovalFailed=Impossible de supprimer le service de la manette ou sa règle de masquage des périphériques (code %1). Les fichiers ont été conservés. Voir %2.
spanish.DesktopShortcut=Crear un acceso directo en el escritorio
spanish.Launch=Abrir {#AppName}
spanish.Components=Instala {#AppName}: su servicio del mando, su icono en la bandeja del sistema (que se inicia en cada inicio de sesión) y el controlador HidHide (oculta a Steam el mando XInput duplicado que anuncia el dispositivo). .NET 10 Desktop Runtime solo se instala si falta. La instalación de un controlador puede reconectar brevemente los dispositivos USB. Reinicia Windows si se te pide. El firmware del mando no se modifica.
spanish.ReplacesOld=Primero se quita la versión anterior (Vader InputBridge). Su configuración y sus copias de seguridad de perfiles se conservan y pasan a {#AppName}.
spanish.Preparing=Quitando la versión anterior y deteniendo el servicio del mando...
spanish.Configuring=Instalando HidHide y configurando {#AppName}. Puede tardar un minuto...
spanish.Failed=No se ha podido completar la instalación de {#AppName} (%1, código %2). Reinicia Windows si hay pendiente la instalación de un controlador y vuelve a ejecutar este instalador.
spanish.CloseOld=Sal de la versión anterior (Vader InputBridge) desde su menú de la bandeja del sistema y cierra su ventana antes de continuar.
spanish.OldRemovalFailed=No se ha podido quitar la versión anterior (Vader InputBridge) (código %1). Desinstálala desde Configuración > Aplicaciones y vuelve a ejecutar este instalador.
spanish.ServiceTaken=Hay otro servicio instalado con el nombre {#ServiceName} (%1). No se modificará. Quítalo y vuelve a ejecutar este instalador.
spanish.RemovalFailed=No se ha podido quitar el servicio del mando o su regla de ocultación de dispositivos (código %1). Se han conservado los archivos. Consulta %2.
brazilianportuguese.DesktopShortcut=Criar um atalho na área de trabalho
brazilianportuguese.Launch=Abrir o {#AppName}
brazilianportuguese.Components=Instala o {#AppName}: o serviço do controle, o ícone na bandeja (iniciado a cada login) e o driver HidHide (que oculta do Steam o controle XInput duplicado). O .NET 10 Desktop Runtime só é instalado se estiver faltando. A instalação de um driver pode reconectar os dispositivos USB por um instante. Reinicie o Windows se for solicitado. O firmware do controle não é alterado.
brazilianportuguese.ReplacesOld=A versão anterior (Vader InputBridge) é removida primeiro. As configurações e os backups de perfis dela são mantidos e passam para o {#AppName}.
brazilianportuguese.Preparing=Removendo a versão anterior e parando o serviço do controle...
brazilianportuguese.Configuring=Instalando o HidHide e configurando o {#AppName}. Isso pode levar um minuto...
brazilianportuguese.Failed=Não foi possível concluir a instalação do {#AppName} (%1, código %2). Reinicie o Windows se a instalação de um driver estiver pendente e execute este instalador de novo.
brazilianportuguese.CloseOld=Saia da versão anterior (Vader InputBridge) pelo menu dela na bandeja do sistema e feche a janela dela antes de continuar.
brazilianportuguese.OldRemovalFailed=Não foi possível remover a versão anterior (Vader InputBridge) (código %1). Desinstale-a em Configurações > Aplicativos e execute este instalador de novo.
brazilianportuguese.ServiceTaken=Outro serviço está instalado com o nome {#ServiceName} (%1). Ele não será modificado. Remova-o e execute este instalador de novo.
brazilianportuguese.RemovalFailed=Não foi possível remover o serviço do controle ou a regra dele de ocultar dispositivos (código %1). Os arquivos foram mantidos. Veja %2.
italian.DesktopShortcut=Crea un collegamento sul desktop
italian.Launch=Apri {#AppName}
italian.Components=Installa {#AppName}: il servizio del controller, l'icona nell'area di notifica (avviata a ogni accesso) e il driver HidHide (nasconde a Steam il controller XInput duplicato). .NET 10 Desktop Runtime viene installato solo se manca. L'installazione di un driver può ricollegare per qualche istante i dispositivi USB. Riavvia Windows se richiesto. Il firmware del controller non viene modificato.
italian.ReplacesOld=Prima viene rimossa la versione precedente (Vader InputBridge). Le sue impostazioni e i backup dei profili vengono conservati e passano a {#AppName}.
italian.Preparing=Rimozione della versione precedente e arresto del servizio del controller...
italian.Configuring=Installazione di HidHide e configurazione di {#AppName}. Potrebbe richiedere un minuto...
italian.Failed=Impossibile completare l'installazione di {#AppName} (%1, codice %2). Se l'installazione di un driver è in sospeso, riavvia Windows, poi esegui di nuovo questo programma di installazione.
italian.CloseOld=Chiudi la versione precedente (Vader InputBridge) dal suo menu nell'area di notifica e chiudi la sua finestra prima di continuare.
italian.OldRemovalFailed=Impossibile rimuovere la versione precedente (Vader InputBridge) (codice %1). Disinstallala da Impostazioni > App, poi esegui di nuovo questo programma di installazione.
italian.ServiceTaken=Un altro servizio è installato con il nome {#ServiceName} (%1). Non verrà modificato. Rimuovilo, poi esegui di nuovo questo programma di installazione.
italian.RemovalFailed=Impossibile rimuovere il servizio del controller o la sua regola per nascondere i dispositivi (codice %1). I file sono stati conservati. Vedi %2.
russian.DesktopShortcut=Создать ярлык на рабочем столе
russian.Launch=Открыть {#AppName}
russian.Components=Устанавливает {#AppName}: службу контроллера, значок в области уведомлений (запускается при каждом входе в систему) и драйвер HidHide (скрывает от Steam дублирующий геймпад XInput контроллера). .NET 10 Desktop Runtime устанавливается, только если его нет. Во время установки драйвера USB-устройства могут ненадолго переподключиться. Перезагрузите Windows, если появится такой запрос. Прошивка контроллера не изменяется.
russian.ReplacesOld=Сначала будет удалена предыдущая версия (Vader InputBridge). Ее настройки и резервные копии профилей сохранятся и перейдут в {#AppName}.
russian.Preparing=Удаление предыдущей версии и остановка службы контроллера...
russian.Configuring=Установка HidHide и настройка {#AppName}. Это может занять минуту...
russian.Failed=Не удалось завершить установку {#AppName} (%1, код %2). Если установка драйвера ожидает перезагрузки, перезагрузите Windows и снова запустите этот установщик.
russian.CloseOld=Прежде чем продолжить, завершите предыдущую версию (Vader InputBridge) через ее меню в области уведомлений и закройте ее окно.
russian.OldRemovalFailed=Не удалось удалить предыдущую версию (Vader InputBridge) (код %1). Удалите ее в разделе «Параметры > Приложения», затем снова запустите этот установщик.
russian.ServiceTaken=Под именем {#ServiceName} уже установлена другая служба (%1). Она не будет изменена. Удалите ее, затем снова запустите этот установщик.
russian.RemovalFailed=Не удалось удалить службу контроллера или ее правило скрытия устройств (код %1). Файлы сохранены. См. %2.

[Tasks]
Name: "desktopicon"; Description: "{cm:DesktopShortcut}"

[Files]
Source: "..\vendor\drivers\{#HidHideInstaller}"; Flags: dontcopy
Source: "{#DesktopRuntime}"; DestName: "{#RuntimeInstaller}"; Flags: dontcopy
Source: "{#PackageDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
; Every bundled component's licence text, as NOTICE lists them.
Source: "..\vendor\licenses\*.txt"; DestDir: "{app}\licenses"; Flags: ignoreversion

[Dirs]
; Settings, logs and profile backups outlive the app.
Name: "{commonappdata}\{#DataFolder}"; Flags: uninsneveruninstall

[Registry]
; One machine-wide entry starts the tray agent for every user at sign-in.
Root: HKLM; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "{#AppName}"; ValueData: """{app}\Vader5HubAgent.exe"""; Flags: uninsdeletevalue

[Icons]
Name: "{commonprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"; WorkingDir: "{app}"
Name: "{commondesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:Launch}"; Flags: postinstall nowait skipifsilent runasoriginaluser; Check: CanLaunch
; The window's own update (Vader.App AppUpdates) runs Setup silently with /RELAUNCH=1 and closes; this opens it again.
Filename: "{app}\{#AppExe}"; Flags: nowait runasoriginaluser; Check: Relaunch

[Code]
const
  // Earlier installs this one replaces, with the mutexes of their windows: the legacy build (installer/VaderBridge.iss)
  // and this build before its rename (Vader InputBridge 0.1.0). Their own uninstallers stop and delete their services
  // and lift their hiding rules; their data folders stay (the service and tray move them, Vader.Device AppFolders).
  LegacyUninstallKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{ABBFC2DE-5212-4406-AA7A-C06296426FFB}_is1';
  LegacyMutex = 'Local\VaderInputBridge';
  RenamedUninstallKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{58C03703-754A-4778-BDAE-2F6A973A5478}_is1';
  RenamedMutex = 'Local\VaderInputBridge.Window';
  ServiceKey = 'SYSTEM\CurrentControlSet\Services\{#ServiceName}';
  HidHideKey = 'SYSTEM\CurrentControlSet\Services\HidHide';
  // The signed HidHide 1.5.230 release, pinned as in the old build.
  HidHideSha256 = 'f4bbbcb82e6258641b887c74bc81c4c5f66e4aa811808dfc304347687b7605f6';
  ErrorServiceAlreadyRunning = 1056;
  RestartPending = 3010;

var
  RestartNeeded: Boolean;

function ServiceExe: String;
begin
  Result := ExpandConstant('{app}\Vader5HubService.exe');
end;

function AgentExe: String;
begin
  Result := ExpandConstant('{app}\Vader5HubAgent.exe');
end;

function CleanupLog: String;
begin
  Result := ExpandConstant('{commonappdata}\{#DataFolder}\setup.log');
end;

function CanLaunch: Boolean;
begin
  Result := not RestartNeeded;
end;

function Relaunch: Boolean;
begin
  Result := WizardSilent and CanLaunch and (ExpandConstant('{param:RELAUNCH|0}') = '1');
end;

function NeedRestart: Boolean;
begin
  Result := RestartNeeded;
end;

// Returns the exit code, or -1 when the program could not be started.
function Run(const FileName, Params: String): Integer;
begin
  Log('Run: ' + FileName + ' ' + Params);
  if not Exec(FileName, Params, '', SW_HIDE, ewWaitUntilTerminated, Result) then
  begin
    Log('Could not start it, Windows error ' + IntToStr(Result));
    Result := -1;
  end
  else
    Log('Exit code ' + IntToStr(Result));
end;

function Sc(const Params: String): Integer;
begin
  Result := Run(ExpandConstant('{sys}\sc.exe'), Params);
end;

procedure Fail(const Step: String; Code: Integer);
begin
  RaiseException(FmtMessage(CustomMessage('Failed'), [Step, IntToStr(Code)]));
end;

function ServiceImage(var Image: String): Boolean;
begin
  Result := RegQueryStringValue(HKLM64, ServiceKey, 'ImagePath', Image);
end;

function OwnService(const Image: String): Boolean;
begin
  Result := CompareText(Image, '"' + ServiceExe + '"') = 0;
end;

procedure StopAgents;
begin
  if FileExists(AgentExe) then
  begin
    // The agent's own exit removes its tray icon; give it a moment before the forced stop.
    Run(AgentExe, '--exit');
    Sleep(1000);
  end;
  // Agents of other signed-in users cannot be reached through this session's windows.
  Run(ExpandConstant('{sys}\taskkill.exe'), '/F /IM Vader5HubAgent.exe');
end;

procedure StopService;
begin
  // net stop waits until the service has stopped; code 2 means it was not running.
  Run(ExpandConstant('{sys}\net.exe'), 'stop {#ServiceName}');
end;

// An earlier install's own uninstaller lifts its hiding rule and deletes its service; the legacy one also gives Space
// Station its autostart back. Their data folders are not touched by them.
function RemoveOld(const UninstallKey, Mutex: String): String;
var
  Uninstaller: String;
  Code: Integer;
begin
  Result := '';
  if not RegQueryStringValue(HKLM64, UninstallKey, 'UninstallString', Uninstaller) then
    Exit;
  if CheckForMutexes(Mutex) then
  begin
    Result := CustomMessage('CloseOld');
    Exit;
  end;
  Code := Run(RemoveQuotes(Uninstaller), '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART');
  if (Code <> 0) or RegKeyExists(HKLM64, UninstallKey) then
    Result := FmtMessage(CustomMessage('OldRemovalFailed'), [IntToStr(Code)]);
end;

function RemoveOldBuilds: String;
begin
  Result := RemoveOld(LegacyUninstallKey, LegacyMutex);
  if Result = '' then
    Result := RemoveOld(RenamedUninstallKey, RenamedMutex);
end;

function ReplacesOld: Boolean;
begin
  Result := RegKeyExists(HKLM64, LegacyUninstallKey) or RegKeyExists(HKLM64, RenamedUninstallKey);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Image: String;
begin
  WizardForm.StatusLabel.Caption := CustomMessage('Preparing');
  Result := RemoveOldBuilds;
  if Result <> '' then
    Exit;
  StopAgents;
  if ServiceImage(Image) then
  begin
    if not OwnService(Image) then
    begin
      Result := FmtMessage(CustomMessage('ServiceTaken'), [Image]);
      Exit;
    end;
    StopService;
  end;
end;

procedure InstallHidHide;
var
  Installer: String;
  Code: Integer;
begin
  if RegKeyExists(HKLM64, HidHideKey) then
    Exit;
  ExtractTemporaryFile('{#HidHideInstaller}');
  Installer := ExpandConstant('{tmp}\{#HidHideInstaller}');
  if CompareText(GetSHA256OfFile(Installer), HidHideSha256) <> 0 then
    Fail('HidHide SHA-256', 0);
  Code := Run(Installer, '/exenoui /qn /norestart');
  if (Code <> 0) and (Code <> RestartPending) then
    Fail('HidHide', Code);
  RestartNeeded := RestartNeeded or (Code = RestartPending);
end;

// The settings window is framework-dependent; any 10.x Desktop Runtime runs it (patch roll-forward).
procedure InstallDesktopRuntime;
var
  Found: TFindRec;
  Code: Integer;
begin
  if FindFirst(ExpandConstant('{commonpf64}\dotnet\shared\Microsoft.WindowsDesktop.App\10.*'), Found) then
  begin
    FindClose(Found);
    Exit;
  end;
  ExtractTemporaryFile('{#RuntimeInstaller}');
  Code := Run(ExpandConstant('{tmp}\{#RuntimeInstaller}'), '/install /quiet /norestart');
  if (Code <> 0) and (Code <> RestartPending) then
    Fail('.NET Desktop Runtime', Code);
  RestartNeeded := RestartNeeded or (Code = RestartPending);
end;

// The LocalSystem service writes here; users may read (logs, backups) but not plant files.
procedure SecureDataFolder;
var
  Code: Integer;
begin
  Code := Run(ExpandConstant('{sys}\icacls.exe'), '"' + ExpandConstant('{commonappdata}\{#DataFolder}') +
    '" /inheritance:r /grant:r *S-1-5-18:(OI)(CI)F *S-1-5-32-544:(OI)(CI)F *S-1-5-32-545:(OI)(CI)RX');
  if Code <> 0 then
    Fail('icacls', Code);
end;

// Creates the service, or updates it on an upgrade; it restarts after a crash.
procedure ConfigureService;
var
  Image, Verb: String;
  Code: Integer;
begin
  Verb := 'create';
  if ServiceImage(Image) then
    Verb := 'config';
  // On demand: the tray icon starts it at sign-in and its Exit stops it, so the program runs exactly while the icon
  // does.
  Code := Sc(Verb + ' {#ServiceName} binPath= "\"' + ServiceExe + '\"" start= demand obj= LocalSystem DisplayName= "{#AppName} Controller Service"');
  if Code <> 0 then
    Fail('sc ' + Verb, Code);
  Code := Sc('description {#ServiceName} "Keeps the Flydigi Vader 5 Pro working in Steam Input. Part of {#AppName}."');
  if Code <> 0 then
    Fail('sc description', Code);
  Code := Sc('failure {#ServiceName} reset= 86400 actions= restart/5000/restart/30000/restart/60000');
  if Code <> 0 then
    Fail('sc failure', Code);
  // A stop with a non-zero exit code also counts as a failure.
  Code := Sc('failureflag {#ServiceName} 1');
  if Code <> 0 then
    Fail('sc failureflag', Code);
  // Windows' default rights, plus start (RP) for interactive users (IU): the tray starts the service as the user.
  // Stopping stays with administrators; the tray asks the service itself to end.
  Code := Sc('sdset {#ServiceName} D:(A;;CCLCSWRPWPDTLOCRRC;;;SY)(A;;CCDCLCSWRPWPDTLOCRSDRCWDWO;;;BA)(A;;CCLCSWRPLOCRRC;;;IU)(A;;CCLCSWLOCRRC;;;SU)');
  if Code <> 0 then
    Fail('sc sdset', Code);
end;

procedure StartService;
var
  Code: Integer;
begin
  Code := Sc('start {#ServiceName}');
  if (Code <> 0) and (Code <> ErrorServiceAlreadyRunning) then
    Fail('sc start', Code);
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Code: Integer;
begin
  if CurStep <> ssPostInstall then
    Exit;
  WizardForm.StatusLabel.Caption := CustomMessage('Configuring');
  InstallHidHide;
  InstallDesktopRuntime;
  SecureDataFolder;
  ConfigureService;
  // After a pending driver restart the service starts with Windows instead.
  if not RestartNeeded then
    StartService;
  ExecAsOriginalUser(AgentExe, '', '', SW_SHOWNORMAL, ewNoWait, Code);
end;

function UpdateReadyMemo(Space, NewLine, MemoUserInfoInfo, MemoDirInfo, MemoTypeInfo, MemoComponentsInfo, MemoGroupInfo, MemoTasksInfo: String): String;
begin
  Result := CustomMessage('Components');
  if ReplacesOld then
    Result := Result + NewLine + NewLine + CustomMessage('ReplacesOld');
  Result := Result + NewLine + NewLine + MemoDirInfo + NewLine + MemoTasksInfo;
end;

// Runs after the user's confirmation, before Inno deletes any file. HidHide itself stays installed (other
// programs may use it) and the data folder is kept.
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Image: String;
  Code: Integer;
begin
  if CurUninstallStep <> usUninstall then
    Exit;
  StopAgents;
  if ServiceImage(Image) and OwnService(Image) then
    StopService;
  if FileExists(ServiceExe) then
  begin
    Code := Run(ServiceExe, '--uninstall-cleanup');
    if Code <> 0 then
      RaiseException(FmtMessage(CustomMessage('RemovalFailed'), [IntToStr(Code), CleanupLog]));
  end;
  if ServiceImage(Image) and OwnService(Image) then
  begin
    Code := Sc('delete {#ServiceName}');
    if Code <> 0 then
      RaiseException(FmtMessage(CustomMessage('RemovalFailed'), [IntToStr(Code), CleanupLog]));
  end;
end;
