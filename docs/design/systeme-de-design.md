# SIGEMAS : système de design de l'interface

Choisi avec UI/UX Pro Max et unslop. Le thème est dans `src/Sigemas.App/Theme/Theme.xaml` ; les vues n'écrivent aucune couleur en dur.

## Direction
- **Produit** : SIGEMAS projette la masse salariale N+1 des EPN pour les chargés d'étude et les chefs d'équipe de la DCB.
- **Caractère** : rigoureux, posé, lisible au franc près.
- **Monde** : le bureau du contrôle budgétaire : liasses, registres, tampon « visé ».
- **Moment** : le pont de la projection sur la fiche (actuel N, sorties, entrées, ajustements, projet N+1) et le projet N+1 en grand.
- **Signature** : le cachet de statut (point + libellé encadré) partout où un statut apparaît : fiche, exercice, mouvement.

## Partis pris
- Fond graphite clair pour les longues journées de saisie ; un seul accent, l'encre de visa #23519C (action principale, sélection, projet N+1).
- La couleur vive est réservée au pont (sorties orange brûlé, entrées vertes) et aux cachets.
- Police système Segoe UI 13 px, chiffres tabulaires dans tous les montants, alignés à droite.
- Icônes Segoe Fluent Icons (Windows 11), repli Segoe MDL2 Assets (Windows 10) : une seule famille, 14 à 16 px.
- Grille de 4 px : champs 32 px, lignes de tableau 32 px, cartes 20 px de marge intérieure, rayon 8 (contrôles) et 12 (cartes).
- Pas d'animation hors survol.

## Navigation
- Barre latérale : Exercices et EPN, EPN ouvert, Comptes et affectations (chef d'équipe), utilisateur et déconnexion.
- Accueil en onglets : EPN (recherche, liste, formulaire), Synthèses et cadrage, Comparer les exercices.
- Espace EPN : Agents, Mouvements, Fiche et validation, Imports ; retour en haut à gauche.

## Styles à utiliser
- Boutons : par défaut (secondaire), `BoutonPrincipal` (une action principale par zone), `BoutonDanger`, `BoutonDiscret`, `BoutonOutil` (liste d'actions), `EntreeNavigation`. Icône : `local:Ui.Glyphe="&#xE74E;"`.
- Textes : `Titre`, `SousTitre`, `Etiquette` (libellé de champ), `Discret`, `Erreur`, `Succes`, `Avertissement`, `ChiffreCle`, `GrandChiffre`.
- Conteneurs : `Carte` (Border), GroupBox (rendu en carte), `Cachet` (ContentControl dont le contenu est le statut).
- Colonnes : `CelluleMontant`, `CelluleMontantFort` (projet N+1), `CelluleCode`, `CelluleRejet`.

## Vérification
`tests/Sigemas.App.Tests` ouvre chaque écran dans la vraie fenêtre sous Windows (job CI « windows ») et enregistre une capture PNG par écran dans l'artefact `SIGEMAS-captures-ecrans`.
