; Installateur Windows de SIGEMAS (Inno Setup 6).
; Construit par la CI : ISCC /DVersionSigemas=1.1.0 /DPublication=<dossier du programme publié> installateur\SIGEMAS.iss
; Installation pour l'utilisateur courant, sans droits d'administrateur (postes verrouillés de l'administration).
; La base de données reste dans %LOCALAPPDATA%\SIGEMAS : ni la mise à jour ni la désinstallation n'y touchent.

#ifndef VersionSigemas
  #define VersionSigemas "0.0.0"
#endif
#ifndef Publication
  #define Publication "..\publication"
#endif

[Setup]
; Identifiant fixe : chaque nouvelle version remplace la précédente au lieu de s'installer à côté.
AppId={{C7BDC3AC-08AD-41BB-8A3E-D10CD13DA577}
AppName=SIGEMAS
AppVersion={#VersionSigemas}
AppVerName=SIGEMAS {#VersionSigemas}
AppPublisher=Direction du Contrôle Budgétaire
AppComments=Projection de la masse salariale des EPN
VersionInfoVersion={#VersionSigemas}
VersionInfoDescription=Installation de SIGEMAS {#VersionSigemas}
PrivilegesRequired=lowest
DefaultDirName={autopf}\SIGEMAS
DisableDirPage=yes
DefaultGroupName=SIGEMAS
DisableProgramGroupPage=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\sortie
OutputBaseFilename=SIGEMAS-Installation-{#VersionSigemas}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
UninstallDisplayName=SIGEMAS {#VersionSigemas}
UninstallDisplayIcon={app}\SIGEMAS.exe

[Languages]
Name: "francais"; MessagesFile: "compiler:Languages\French.isl"

[Tasks]
Name: "bureau"; Description: "Créer un raccourci sur le Bureau"; GroupDescription: "Raccourcis :"

[Files]
Source: "{#Publication}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\HISTORIQUE-DES-VERSIONS.md"; DestDir: "{app}"; DestName: "Historique des versions.txt"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\SIGEMAS"; Filename: "{app}\SIGEMAS.exe"; Comment: "Projection de la masse salariale des EPN"
Name: "{autoprograms}\Historique des versions de SIGEMAS"; Filename: "{app}\Historique des versions.txt"
Name: "{autodesktop}\SIGEMAS"; Filename: "{app}\SIGEMAS.exe"; Tasks: bureau

[Run]
Filename: "{app}\SIGEMAS.exe"; Description: "Lancer SIGEMAS"; Flags: nowait postinstall skipifsilent
