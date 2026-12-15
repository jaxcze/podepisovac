; Instalační program Podepisovače (Inno Setup 6).
; Sestavení:  ISCC.exe /DVerze=2026.12.15 /DZdroj=C:\cesta\Podepisovac-261215 /DVystup=C:\cesta\vystup Podepisovac.iss
; Obvykle se spouští skriptem ..\vydani.ps1.
;
; Výchozí je instalace jen pro přihlášeného uživatele do %LOCALAPPDATA%\Programs\Podepisovac, bez práv správce.
; Na úvodní otázce lze zvolit instalaci pro všechny uživatele do Program Files (Windows se zeptají na souhlas správce).

#ifndef Verze
  #define Verze "0.0.0"
#endif
#ifndef Zdroj
  #define Zdroj "..\Podepisovac-vydani"
#endif
#ifndef Vystup
  #define Vystup "."
#endif

[Setup]
; Identifikátor aplikace se nikdy nemění, podle něj se nová verze nainstaluje přes starou.
AppId={{6F1C2B7A-3D54-4E8B-9A1F-5C0E7D2B8A41}
AppName=Podepisovač
AppVersion={#Verze}
AppVerName=Podepisovač {#Verze}
AppPublisher=Jan Balák
AppPublisherURL=https://github.com/jaxcze/podepisovac
AppSupportURL=https://www.janbalak.name/kontakt/
AppUpdatesURL=https://github.com/jaxcze/podepisovac/releases/latest
VersionInfoVersion={#Verze}.0
DefaultDirName={autopf}\Podepisovac
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir={#Vystup}
OutputBaseFilename=Podepisovac-Setup
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\Podepisovac.exe
UninstallDisplayName=Podepisovač
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "czech"; MessagesFile: "compiler:Languages\Czech.isl"

[Tasks]
Name: "desktopicon"; Description: "Vytvořit zástupce na &ploše"; Flags: unchecked

[Files]
Source: "{#Zdroj}\Podepisovac.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Zdroj}\pyhanko-standalone.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Zdroj}\pyhanko-list-certs.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Zdroj}\README.txt"; DestDir: "{app}"; Flags: ignoreversion isreadme
Source: "{#Zdroj}\LICENSE.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Zdroj}\THIRD-PARTY-NOTICES.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Zdroj}\ca\*"; DestDir: "{app}\ca"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\Podepisovač"; Filename: "{app}\Podepisovac.exe"
Name: "{autoprograms}\Podepisovač, nápověda (README)"; Filename: "{app}\README.txt"
Name: "{autodesktop}\Podepisovač"; Filename: "{app}\Podepisovac.exe"; Tasks: desktopicon

[Run]
; Po ruční instalaci nabídne spuštění. Při tiché aktualizaci z aplikace spustí novou verzi sám a ohlásí ji.
Filename: "{app}\Podepisovac.exe"; Description: "&Spustit Podepisovač"; Flags: nowait postinstall skipifsilent
Filename: "{app}\Podepisovac.exe"; Parameters: "--aktualizovano {#Verze}"; Flags: nowait runasoriginaluser; Check: JeTichaAktualizace

[Code]
var
  BylaNainstalovana: Boolean;

function InitializeSetup(): Boolean;
begin
  // klíč odinstalátoru: AppId (se složenými závorkami) a přípona _is1
  BylaNainstalovana :=
    RegKeyExists(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{6F1C2B7A-3D54-4E8B-9A1F-5C0E7D2B8A41}_is1') or
    RegKeyExists(HKLM, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{6F1C2B7A-3D54-4E8B-9A1F-5C0E7D2B8A41}_is1');
  Result := True;
end;

function JeTichaAktualizace: Boolean;
begin
  Result := WizardSilent and BylaNainstalovana;
end;
