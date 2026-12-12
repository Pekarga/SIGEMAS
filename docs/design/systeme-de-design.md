# SIGEMAS : système de design de l'interface

Choisi avec UI/UX Pro Max (palette « Government/Public Service », style « Data-Dense Dashboard », guides WPF).
Le thème est dans `src/Sigemas.App/Theme/Theme.xaml` ; les vues n'écrivent aucune couleur en dur.

## Partis pris
- Fond clair : postes de bureau, journées de saisie, états imprimés. Le mode sombre proposé par défaut par l'outil a été écarté.
- Police système **Segoe UI** 13 px (pas de police à installer sur les postes hors ligne) ; chiffres tabulaires dans les montants.
- Densité forte : lignes de tableau de 28 px, marges de 8 à 16 px, adaptées aux fiches de 60 comptes.
- Animations : aucune, hors survol des boutons.

## Couleurs (contraste sur blanc)
| Rôle | Pinceau | Valeur | Contraste |
|---|---|---|---|
| Bandeau, texte principal | `Marine`, `Texte` | #0F172A | 17:1 |
| Action principale, onglet actif | `Accent` | #0369A1 | 5,9:1 |
| Texte secondaire | `TexteSecondaire` | #475569 | 7,6:1 |
| Fond / surfaces | `Fond`, `Surface`, `SurfaceDiscrete` | #F8FAFC, #FFFFFF, #F1F5F9 | |
| Bordure des champs | `BordureChamp` | #94A3B8 | 2,6:1 (contour, doublé par le fond blanc) |
| Erreur, action sensible | `Danger` | #B91C1C | 6,5:1 |
| Confirmation | `TexteSucces` | #15803D | 5,0:1 |
| Avertissement | `TexteAvertissement` | #B45309 | 5,0:1 |
| Ligne en dépassement | `FondAlerte` | #FEF3C7 | |

## Styles à utiliser dans les vues
- Boutons : par défaut (secondaire), `BoutonPrincipal` (une action principale par zone : enregistrer, valider, ouvrir), `BoutonDanger` (supprimer, clôturer, annuler un mouvement, désactiver), `BoutonDiscret` (retour).
- Textes : `Titre`, `SousTitre`, `Discret`, `Erreur`, `Succes`, `Avertissement`, `ChiffreCle` (total du projet N+1).
- Colonnes de montants : `ElementStyle="{StaticResource CelluleMontant}"` (alignées à droite), `CelluleMontantFort` pour le projet N+1, `CelluleRejet` pour les rejets d'import.
- Les GroupBox s'affichent en cartes ; les onglets sont soulignés ; le focus clavier garde un anneau bleu visible.
