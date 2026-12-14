# Historique des versions de SIGEMAS

Chaque version a son numéro (affiché dans l'application et dans l'installateur) et la liste de ce qui a changé.
Le téléchargement de chaque version reste disponible sur la page des versions du dépôt.

## Version 1.3.0 (14/12/2026)

- Les deux versions communiquent par la messagerie (Outlook) :
  - **chargé d'étude** : sur la fiche, « Envoyer au chef d'équipe… » prépare un message avec le paquet de l'EPN en pièce jointe ;
  - **chef d'équipe** : à l'accueil, « Envoyer le retour… » prépare pour le chargé d'étude de l'EPN choisi un fichier de retour : décision sur chaque fiche (validée ou à revoir, avec le motif), cadrage de l'exercice et EPN qui lui sont affectés.
  - SIGEMAS n'envoie rien lui-même : l'utilisateur relit le message puis clique sur Envoyer.
- Double-cliquer sur la pièce jointe reçue ouvre SIGEMAS et l'intègre après la connexion (paquets avec la version chef d'équipe, retours avec la version chargé d'étude). Le bouton « Fichiers reçus… » de l'accueil fait de même.
- La fiche du chargé d'étude affiche la dernière décision du chef d'équipe.
- Adresses de messagerie : demandées une seule fois puis gardées (adresse du chef sur le poste du chargé, adresse de chaque chargé sur le poste du chef).
- Chaque fichier échangé reste contrôlé par son empreinte SHA-256.

## Version 1.2.0 (14/12/2026)

- Deux versions de SIGEMAS, chacune avec son installateur :
  - **chargé d'étude** (`SIGEMAS-ChargeEtude-Installation`) : calcul de la masse salariale de ses EPN ; n'accepte que les comptes chargé d'étude et ne contient pas les écrans du chef d'équipe ;
  - **chef d'équipe** (`SIGEMAS-ChefEquipe-Installation`) : version complète (comptes et affectations, validation, consolidation des paquets, cadrage, clôture).
- L'écran de connexion et la barre latérale indiquent la version et l'édition (par exemple « Version 1.2.0 · chargé d'étude »).
- Les deux versions peuvent être installées sur le même poste ; elles partagent la base du poste.

## Version 1.1.0 (14/12/2026)

- Installateur Windows `SIGEMAS-Installation-1.1.0.exe` : installation sans droits d'administrateur, raccourcis dans le menu Démarrer et sur le Bureau, désinstallation depuis « Applications installées » de Windows.
- Les mises à jour s'installent par-dessus la version précédente : la base de données du poste et les comptes sont conservés.
- Le numéro de version est affiché à l'écran de connexion et en bas de la barre latérale.
- Historique des versions (ce fichier), repris dans les notes de chaque téléchargement.

## Version 1.0.0 (14/12/2026)

Première version complète, livrée en programme à décompresser.

- Deux profils : chargé d'étude (calcule la masse salariale de ses EPN) et chef d'équipe (comptes, validation, consolidation, cadrage, clôture).
- Référentiel des EPN : reprise de la liste des 143 EPN et du référentiel SIGOBE (code SIGOBE gardé à part), ajout et modification par l'utilisateur, prise en charge des EPN par le chargé d'étude.
- Saisie des agents, des entrées (recrutements, glissements catégoriels, avancements, contractuels avec charges CNPS) et des sorties (retraites et décès de l'année N, autres sorties), pièces justificatives et validation.
- Imports : budget et exécution SIGOBE (Excel et PDF, partie personnel, engagements visés CF), recettes recouvrées et prime d'intéressement, données de la Solde, grilles indiciaires, projet de masse salariale de l'EPN (Excel, PDF ou Word).
- Fiche EPN : projet N+1 par compte, projet de l'EPN et écart, estimation au 31/12 selon le mois de référence, contrôles internes et alertes à justifier ; exports Excel et PDF, courrier Word des mesures nouvelles.
- Consolidation : paquets d'échange avec empreinte SHA-256, récapitulatif et synthèse par ministère en Excel et PDF, cadrage.
- Clôture de l'exercice et comparaison des exercices (par EPN, ministère et compte, avec le pont de l'écart).
- Journal des actions chaîné et non effaçable.
