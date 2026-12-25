; Makes CrystalFolders-Setup.exe. Use tools\release.ps1, which passes Version, Source and Output.
#ifndef Version
  #error Use tools\release.ps1
#endif
#define Name "Crystal Folders"
#define Exe "CrystalFolders.exe"
#define Site "https://github.com/Diagoo1/Crystal-Folders"

[Setup]
AppId={{3D5B0C2E-94F1-4B7A-8E62-7C1A5F0D9B34}
AppName={#Name}
AppVersion={#Version}
AppVerName={#Name} {#Version}
AppPublisher=Tarek Sadek
AppPublisherURL={#Site}
AppSupportURL={#Site}/issues
AppUpdatesURL={#Site}/releases
VersionInfoVersion={#Version}
VersionInfoProductTextVersion={#Version}
; For this user only, so that Windows does not ask for an administrator
PrivilegesRequired=lowest
DefaultDirName={autopf}\{#Name}
DisableProgramGroupPage=yes
DisableWelcomePage=no
MinVersion=6.1sp1
SetupIconFile=..\src\Assets\icon.ico
UninstallDisplayIcon={app}\{#Exe}
UninstallDisplayName={#Name}
WizardStyle=modern dynamic
WizardImageFile=side.png
WizardSmallImageFile=small.png
WizardImageFileDynamicDark=side.png
WizardSmallImageFileDynamicDark=small.png
ShowLanguageDialog=auto
Compression=lzma2/ultra64
SolidCompression=yes
CloseApplications=force
RestartApplications=no
OutputDir={#Output}
OutputBaseFilename=CrystalFolders-Setup

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "ar"; MessagesFile: "compiler:Languages\Arabic.isl"
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "fr"; MessagesFile: "compiler:Languages\French.isl"
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"

[CustomMessages]
en.NeedsNet=Crystal Folders needs .NET Framework 4.8, a free part of Windows by Microsoft that is missing on this computer.%n%nOpen its download page? Install it, then start this setup again.
ar.NeedsNet=البرنامج محتاج ‎.NET Framework 4.8‎، وهو جزء مجاني من مايكروسوفت مش موجود على الجهاز ده.%n%nنفتح صفحة التحميل؟ ثبّته، وبعدها شغّل ملف التثبيت ده تاني.
es.NeedsNet=Crystal Folders necesita .NET Framework 4.8, un componente gratuito de Microsoft que falta en este equipo.%n%n¿Abrir su página de descarga? Instálelo y vuelva a iniciar este instalador.
fr.NeedsNet=Crystal Folders a besoin de .NET Framework 4.8, un composant gratuit de Microsoft absent de cet ordinateur.%n%nOuvrir sa page de téléchargement ? Installez-le, puis relancez cette installation.
ru.NeedsNet=Для Crystal Folders нужен .NET Framework 4.8 — бесплатный компонент Microsoft, которого нет на этом компьютере.%n%nОткрыть страницу загрузки? Установите его и запустите эту установку снова.
en.CloseFirst=Crystal Folders is open. Close it, then press OK.
ar.CloseFirst=البرنامج مفتوح. اقفله، وبعدها دوس موافق.
es.CloseFirst=Crystal Folders está abierto. Ciérrelo y pulse Aceptar.
fr.CloseFirst=Crystal Folders est ouvert. Fermez-le, puis appuyez sur OK.
ru.CloseFirst=Программа Crystal Folders открыта. Закройте её и нажмите «ОК».
en.DeleteData=Also delete your icon library, history and settings?%n%nFolders whose icon is kept in the program and not inside the folder would lose it. If you are not sure, choose No.
ar.DeleteData=نمسح كمان مكتبة أيقوناتك والسجل والإعدادات؟%n%nالفولدرات اللي أيقونتها محفوظة في البرنامج مش جوه الفولدر هتفقدها. لو مش متأكد، اختار لا.
es.DeleteData=¿Eliminar también su biblioteca de iconos, el historial y los ajustes?%n%nLas carpetas cuyo icono se guarda en el programa y no dentro de la carpeta lo perderían. Si no está seguro, elija No.
fr.DeleteData=Supprimer aussi votre bibliothèque d’icônes, l’historique et les paramètres ?%n%nLes dossiers dont l’icône est gardée dans le programme et non dans le dossier la perdraient. En cas de doute, choisissez Non.
ru.DeleteData=Удалить также библиотеку значков, историю и настройки?%n%nПапки, значок которых хранится в программе, а не внутри папки, потеряют его. Если не уверены, выберите «Нет».

[Files]
Source: "{#Source}\{#Exe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\THIRD-PARTY.txt"; DestDir: "{app}"; Flags: ignoreversion

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked

[Icons]
Name: "{autoprograms}\{#Name}"; Filename: "{app}\{#Exe}"
Name: "{autodesktop}\{#Name}"; Filename: "{app}\{#Exe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#Exe}"; Description: "{cm:LaunchProgram,{#Name}}"; Flags: nowait postinstall skipifsilent
; After an update from inside the program: back to work
Filename: "{app}\{#Exe}"; Flags: nowait; Check: IsUpdate

[UninstallDelete]
Type: files; Name: "{app}\{#Exe}.old"

[Code]
function IsUpdate: Boolean;
begin
  Result := WizardSilent and (ExpandConstant('{param:UPDATE|0}') = '1');
end;

var
  Finished: Boolean;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssDone then Finished := True;
end;

{ An update that was stopped or did not work: the program of before comes back }
procedure DeinitializeSetup;
var
  Code: Integer;
begin
  if not Finished and (ExpandConstant('{param:UPDATE|0}') = '1') then
  try
    Exec(ExpandConstant('{app}\{#Exe}'), '', '', SW_SHOW, ewNoWait, Code);
  except
  end;
end;

function InitializeSetup: Boolean;
var
  Code: Integer;
begin
  Result := IsDotNetInstalled(net48, 0) and (ExpandConstant('{param:TESTNONET|0}') <> '1');
  if not Result then
    if SuppressibleMsgBox(CustomMessage('NeedsNet'), mbConfirmation, MB_YESNO, IDNO) = IDYES then
      ShellExec('open', 'https://dotnet.microsoft.com/download/dotnet-framework/net48', '', '', SW_SHOW, ewNoWait, Code);
end;

function InitializeUninstall: Boolean;
begin
  Result := True;
  while Result and CheckForMutexes('CrystalFolders-Open') do
    Result := SuppressibleMsgBox(CustomMessage('CloseFirst'), mbInformation, MB_OKCANCEL, IDCANCEL) = IDOK;
end;

{ The entries in the right-click menu, made by the program itself; those of a portable copy stay }
procedure RemoveEntry(Key: String);
var
  Command: String;
begin
  Key := 'Software\Classes\' + Key;
  if RegQueryStringValue(HKCU, Key + '\command', '', Command) and (Pos(Lowercase(ExpandConstant('{app}\{#Exe}')), Lowercase(Command)) > 0) then
    RegDeleteKeyIncludingSubkeys(HKCU, Key);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Types: TArrayOfString;
  I: Integer;
  Command, Data: String;
begin
  if CurUninstallStep = usUninstall then
  begin
    RemoveEntry('Directory\shell\CrystalFolders');
    RemoveEntry('Drive\shell\CrystalFolders');
    { The list of looks has no command of its own, but its last entry has }
    if RegQueryStringValue(HKCU, 'Software\Classes\Directory\shell\CrystalFoldersLooks\shell\99\command', '', Command) and (Pos(Lowercase(ExpandConstant('{app}\{#Exe}')), Lowercase(Command)) > 0) then
      RegDeleteKeyIncludingSubkeys(HKCU, 'Software\Classes\Directory\shell\CrystalFoldersLooks');
    Types := ['.png', '.jpg', '.jpeg', '.bmp', '.gif', '.tif', '.tiff'];
    for I := 0 to GetArrayLength(Types) - 1 do
      RemoveEntry('SystemFileAssociations\' + Types[I] + '\shell\CrystalFoldersConvert');
  end;
  if CurUninstallStep = usPostUninstall then
  begin
    Data := ExpandConstant('{localappdata}\{#Name}');
    if DirExists(Data) then
      if SuppressibleMsgBox(CustomMessage('DeleteData'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2, IDNO) = IDYES then
        DelTree(Data, True, True, True);
  end;
end;
