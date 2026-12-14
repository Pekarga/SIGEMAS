; Installateur Windows de SIGEMAS (Inno Setup 6).
; Construit par la CI pour chaque édition :
;   ISCC /DVersionSigemas=1.2.0 /DEdition=ChargeEtude /DPublication=<dossier du programme publié> installateur\SIGEMAS.iss
;   ISCC /DVersionSigemas=1.2.0 /DEdition=ChefEquipe  /DPublication=<dossier du programme publié> installateur\SIGEMAS.iss
; Installation pour l'utilisateur courant, sans droits d'administrateur (postes verrouillés de l'administration).
; La base de données reste dans %LOCALAPPDATA%\SIGEMAS : ni la mise à jour ni la désinstallation n'y touchent.

#ifndef VersionSigemas
  #define VersionSigemas "0.0.0"
#endif
#ifndef Edition
  #define Edition "ChefEquipe"
#endif
#if Edition == "ChargeEtude"
  #define NomEdition "Chargé d'étude"
  ; Les deux éditions peuvent cohabiter sur un poste : identifiants et dossiers distincts.
  #define IdApplication "{{5E0D2C41-7B3A-4F86-9C2E-8A1F3D6B4C97}"
  #define Dossier "SIGEMAS Charge etude"
  ; Le chargé d'étude reçoit les retours du chef d'équipe.
  #define ExtensionRecue ".sgr"
  #define TypeRecu "SIGEMAS.Retour"
  #define LibelleRecu "Retour du chef d'équipe SIGEMAS"
#else
  #define NomEdition "Chef d'équipe"
  ; Même identifiant que l'installateur 1.1.0 : la version chef d'équipe le remplace.
  #define IdApplication "{{C7BDC3AC-08AD-41BB-8A3E-D10CD13DA577}"
  #define Dossier "SIGEMAS Chef equipe"
  ; Le chef d'équipe reçoit les paquets des EPN de son équipe.
  #define ExtensionRecue ".sgp"
  #define TypeRecu "SIGEMAS.Paquet"
  #define LibelleRecu "Paquet d'EPN SIGEMAS"
#endif
#ifndef Publication
  #define Publication "..\publication"
#endif

[Setup]
; Identifiant fixe : chaque nouvelle version remplace la précédente au lieu de s'installer à côté.
AppId={#IdApplication}
AppName=SIGEMAS - {#NomEdition}
AppVersion={#VersionSigemas}
AppVerName=SIGEMAS - {#NomEdition} {#VersionSigemas}
AppPublisher=Direction du Contrôle Budgétaire
AppComments=Projection de la masse salariale des EPN
VersionInfoVersion={#VersionSigemas}
VersionInfoDescription=Installation de SIGEMAS {#VersionSigemas} - {#NomEdition}
PrivilegesRequired=lowest
DefaultDirName={autopf}\{#Dossier}
DisableDirPage=yes
DefaultGroupName=SIGEMAS - {#NomEdition}
DisableProgramGroupPage=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\sortie
OutputBaseFilename=SIGEMAS-{#Edition}-Installation-{#VersionSigemas}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
; Double-clic sur la pièce jointe reçue par la messagerie : SIGEMAS s'ouvre et l'intègre (associations dans HKCU, sans droits administrateur).
ChangesAssociations=yes
UninstallDisplayName=SIGEMAS - {#NomEdition} {#VersionSigemas}
UninstallDisplayIcon={app}\SIGEMAS.exe

[Languages]
Name: "francais"; MessagesFile: "compiler:Languages\French.isl"

[Tasks]
Name: "bureau"; Description: "Créer un raccourci sur le Bureau"; GroupDescription: "Raccourcis :"

[Files]
Source: "{#Publication}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\HISTORIQUE-DES-VERSIONS.md"; DestDir: "{app}"; DestName: "Historique des versions.txt"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\SIGEMAS - {#NomEdition}"; Filename: "{app}\SIGEMAS.exe"; Comment: "Projection de la masse salariale des EPN"
Name: "{autoprograms}\SIGEMAS - {#NomEdition} - historique des versions"; Filename: "{app}\Historique des versions.txt"
Name: "{autodesktop}\SIGEMAS - {#NomEdition}"; Filename: "{app}\SIGEMAS.exe"; Tasks: bureau

[Registry]
Root: HKA; Subkey: "Software\Classes\{#ExtensionRecue}"; ValueType: string; ValueName: ""; ValueData: "{#TypeRecu}"; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\{#ExtensionRecue}\OpenWithProgids"; ValueType: string; ValueName: "{#TypeRecu}"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\{#TypeRecu}"; ValueType: string; ValueName: ""; ValueData: "{#LibelleRecu}"; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\Classes\{#TypeRecu}\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\SIGEMAS.exe,0"
Root: HKA; Subkey: "Software\Classes\{#TypeRecu}\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\SIGEMAS.exe"" ""%1"""

[Run]
Filename: "{app}\SIGEMAS.exe"; Description: "Lancer SIGEMAS ({#NomEdition})"; Flags: nowait postinstall skipifsilent
