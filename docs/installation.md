# Installer SIGEMAS sur un poste Windows

## Pour l'utilisateur

1. Télécharger l'installateur de la dernière version qui correspond à votre profil :
   - chargé d'étude : https://github.com/Pekarga/SIGEMAS/releases/download/derniere-version/SIGEMAS-Installation-ChargeEtude.exe
   - chef d'équipe : https://github.com/Pekarga/SIGEMAS/releases/download/derniere-version/SIGEMAS-Installation-ChefEquipe.exe

   La version chargé d'étude n'accepte que les comptes chargé d'étude et ne contient pas les écrans du chef d'équipe.
   La version chef d'équipe est complète.
2. Le lancer et suivre les écrans (en français). Aucun droit d'administrateur n'est demandé :
   SIGEMAS s'installe pour l'utilisateur de la session, dans `%LOCALAPPDATA%\Programs\SIGEMAS Charge etude` ou `SIGEMAS Chef equipe`.
3. SIGEMAS apparaît dans le menu Démarrer et, si la case est cochée, sur le Bureau.

Windows SmartScreen peut afficher « Windows a protégé votre ordinateur » car l'installateur n'est pas signé :
cliquer sur « Informations complémentaires » puis « Exécuter quand même ».

## Mettre à jour

Lancer l'installateur de la nouvelle version : il remplace l'ancienne. La base de données du poste
(`%LOCALAPPDATA%\SIGEMAS\sigemas.db`), les comptes et les saisies sont conservés.
Le numéro de version est affiché à l'écran de connexion et en bas de la barre latérale ;
ce qui change à chaque version est décrit dans `HISTORIQUE-DES-VERSIONS.md` et dans les notes de chaque version
(https://github.com/Pekarga/SIGEMAS/releases).

## Désinstaller

Paramètres Windows > Applications > Applications installées > SIGEMAS > Désinstaller.
La désinstallation laisse la base du poste (`%LOCALAPPDATA%\SIGEMAS`) : la supprimer à la main seulement si
les données ne servent plus.

## Pour le service informatique

Installation silencieuse : `SIGEMAS-ChargeEtude-Installation-1.2.0.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART`
Désinstallation silencieuse : `"%LOCALAPPDATA%\Programs\SIGEMAS Charge etude\unins000.exe" /VERYSILENT`

## Publier une nouvelle version (développeurs)

1. Relever `<Version>` dans `Directory.Build.props`.
2. Ajouter en tête de `HISTORIQUE-DES-VERSIONS.md` une section `## Version X.Y.Z (date)` (un test le vérifie).
3. À la fusion dans main, la CI construit les deux installateurs (`-p:Edition=ChargeEtude` et `ChefEquipe`), l'essaie (installation, mise à jour, désinstallation),
   publie la release `vX.Y.Z` et met à jour `derniere-version`.

## Échanges entre le chargé d'étude et le chef d'équipe (messagerie)

- Chargé d'étude : fiche de l'EPN > « Envoyer au chef d'équipe… ». SIGEMAS demande une fois l'adresse du chef,
  puis ouvre un message prêt dans la messagerie (Outlook) avec le paquet en pièce jointe : relire puis cliquer sur Envoyer.
- Chef d'équipe : un double-clic sur la pièce jointe `.sgp` ouvre SIGEMAS (version chef d'équipe), qui l'intègre après la connexion.
  Pour répondre : accueil > choisir l'EPN > « Envoyer le retour… » (décisions, cadrage, EPN affectés au chargé d'étude).
- Chargé d'étude : un double-clic sur la pièce jointe `.sgr` ouvre SIGEMAS (version chargé d'étude), qui l'intègre ;
  la décision du chef s'affiche sur la fiche.
- Sans double-clic : enregistrer la pièce jointe puis accueil > « Fichiers reçus… ».
