; Mascoro — Windows-Installer (Inno Setup 6). Nicht direkt übersetzen: scripts/publish.ps1 setzt {VERSION}, {ARCH},
; {ARCHALLOWED}, {SOURCE}, {REPO} und {OUTPUT} ein und ruft ISCC auf.
; Installation pro Benutzer ohne Admin-Rechte (kein UAC). Deinstallieren entfernt die Programmdateien — die Daten (Tresor,
; Protokoll, Verlauf) nur nach ausdrücklicher Rückfrage, Voreinstellung „Nein“.

[Setup]
AppId={{5B0E6C2A-7F1D-4C8E-9A3B-2D6F4E8A1C70}
AppName=Mascoro
AppVersion={VERSION}
AppVerName=Mascoro {VERSION}
AppPublisher=Mascoro-Mitwirkende
DefaultDirName={localappdata}\Programs\Mascoro
DisableProgramGroupPage=yes
DisableDirPage=auto
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=
ArchitecturesAllowed={ARCHALLOWED}
ArchitecturesInstallIn64BitMode={ARCHALLOWED}
OutputDir={OUTPUT}
OutputBaseFilename=Mascoro-{VERSION}-windows-{ARCH}-setup
SetupIconFile={REPO}\src\Mascoro.UI\Assets\mascoro.ico
UninstallDisplayIcon={app}\Mascoro.UI.exe
UninstallDisplayName=Mascoro
LicenseFile={REPO}\LICENSE
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes

[Languages]
Name: "de"; MessagesFile: "compiler:Languages\German.isl"

[Tasks]
Name: "desktopicon"; Description: "Symbol auf dem Desktop anlegen"; Flags: unchecked

[Files]
Source: "{SOURCE}\app\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{SOURCE}\tesseract\*"; DestDir: "{app}\tesseract"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{SOURCE}\models\*"; DestDir: "{app}\models"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{REPO}\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "{REPO}\THIRD-PARTY-NOTICES.md"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\Mascoro"; Filename: "{app}\Mascoro.UI.exe"
Name: "{autodesktop}\Mascoro"; Filename: "{app}\Mascoro.UI.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\Mascoro.UI.exe"; Description: "Mascoro jetzt starten"; Flags: nowait postinstall skipifsilent

[Code]
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  DataDir: String;
begin
  if CurUninstallStep = usPostUninstall then
  begin
    DataDir := ExpandConstant('{localappdata}\Mascoro');
    if DirExists(DataDir) and not UninstallSilent then
      if MsgBox('Mascoro ist entfernt. Sollen auch deine Mascoro-Daten gelöscht werden?' + #13#10#13#10 +
                'Darin liegen die Zuordnungen, mit denen Mascoro die Antworten der KI zurückholt, außerdem Protokoll und Verlauf. ' +
                'Gelöscht sind sie für immer verloren – außer du hast eine Sicherung.' + #13#10#13#10 +
                'Im Zweifel „Nein“ wählen. Die Daten bleiben dann erhalten und Mascoro findet sie nach einer neuen Installation wieder.',
                mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
        DelTree(DataDir, True, True, True);
  end;
end;
