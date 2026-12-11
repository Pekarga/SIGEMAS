# SIGEMAS : cahier des charges

> Copie au 2026-12-11 (section 7 ajoutée) du document de référence : https://claude.ai/artifact/Nmw4cPnTxpQMt1AMvJbwkZ
> En cas d'écart, le document en ligne fait foi.

SIGEMAS est une application Windows qui permet aux chargés d'étude de la Direction du Contrôle Budgétaire de projeter la masse salariale N+1 des quelque 143 EPN, de la saisie des mouvements jusqu'à la fiche budgétaire, la synthèse par ministère et le respect du cadrage, sans liens Excel ni copier-coller.

## 1. Contexte et objectifs

Chaque année, la DCB (Ministère de l'Économie, des Finances et du Budget, Côte d'Ivoire) élabore la masse salariale N+1 des EPN et assimilés. Aujourd'hui le travail repose sur 7 classeurs Excel par EPN, reliés par des liens externes, puis sur un tableau récapitulatif de 143 EPN répartis en une quarantaine de sections ministérielles, et sur un courrier Word de « mesures nouvelles » adressé à chaque EPN.

Objectifs de SIGEMAS :

1. Saisir une seule fois chaque mouvement (entrée ou sortie) et calculer automatiquement son coût par compte budgétaire.
2. Produire sans copier-coller la fiche budgétaire de chaque EPN, la synthèse par ministère et le tableau récapitulatif national.
3. Contrôler le projet global par rapport au cadrage transmis.
4. Centraliser les paramètres (point d'indice, taux, grilles, nomenclature) au lieu de les répéter dans les formules.
5. Conserver chaque exercice et comparer les années entre elles.
6. Tracer qui a saisi ou modifié quoi, et rattacher chaque montant à sa pièce justificative.

## 2. Utilisateurs et droits

Seuls les agents de la DCB utilisent SIGEMAS. Les EPN n'y accèdent pas : leurs données arrivent sous forme de pièces que le chargé d'étude saisit ou importe.

| Profil | Peut faire |
| --- | --- |
| Chargé d'étude | Saisir et modifier les mouvements des EPN qui lui sont affectés, lancer les calculs, éditer la fiche EPN et le courrier de mesures nouvelles |
| Chef d'équipe | Tout ce que fait le chargé d'étude pour les EPN de son équipe, valider ou renvoyer une fiche, saisir les ajustements et observations |
| Administrateur | Gérer les comptes, les affectations EPN, les paramètres, ouvrir et clôturer un exercice |

Une fiche validée est verrouillée ; seule une réouverture par le chef d'équipe permet de la modifier.

## 3. Fonctionnalités, module par module

| N° | Module | Fonctions attendues |
| --- | --- | --- |
| M1 | Référentiels | Ministères (sections) et programmes ; EPN (sigle, code, nom, type EPA/EPIC, section, programme, chargé d'étude) ; nomenclature des comptes avec sous-totaux, distinguant permanents et contractuels ; grilles indiciaires (statut général 2018 et grilles particulières) ; catalogue des primes et indemnités avec leur compte. |
| M2 | Paramètres de l'exercice | Année N+1, dates de référence (31/12/N, 31/12/N+1), valeur du point d'indice, taux (résidence 15 %, CGRAE 16,67 % et 8,33 %, impôt patronal 1,2 %, TA 0,4 %, TFPC 1,2 %), montants forfaitaires (ex. prime de tenue 125 000 puis 65 000). Un exercice copie les paramètres de la précédente. |
| M3 | Agents | Fiche agent par EPN : nom, matricule, emploi, catégorie/grade, indice, solde de base, ITS et brut imposable du bulletin, indemnités mensuelles. Réutilisable d'un mouvement à l'autre et d'une année à l'autre. |
| M4 | Entrées | Glissements catégoriels ; avancements ; transferts de solde positifs ; spécialité médicale ; prime exceptionnelle N+1 ; recrutements (fonctionnaires et contractuels) ; primes et indemnités par thème (recherche, encadrement, académique, émoluments hospitaliers, logement, transport, fonction, risque, intéressement, etc.) ; capital décès ; frais d'obsèques ; arriérés fiscaux et sociaux ; régularisations. Chaque mouvement est scindé en rappel N et encours N+1. |
| M5 | Sorties | Retraites ; décès ; mises à disponibilité ; transferts de solde négatifs ; avantages hors bulletin ; mesures ponctuelles de N venant en diminution (rappels, rallonges, prime exceptionnelle N, arriérés). |
| M6 | Imports | Données de la Solde et situation d'exécution SIGOBE à partir de fichiers Excel et PDF, avec écran de contrôle avant intégration. Import des budgets voté et actuel N. |
| M7 | Calcul et consolidation | Calcul automatique de chaque mouvement, ventilation par compte, totaux entrées et sorties par EPN, projection, ajustements, projet N+1. Recalcul immédiat à chaque modification. |
| M8 | Fiche budgétaire EPN | Budget voté N, budget actuel N, exécution au 30/06, sorties, entrées, projection, ajustements, projet N+1, demande de l'EPN, observations ; historique d'exécution sur 5 ans ; synthèse des entrées et sorties ; financement sur ressources propres. |
| M9 | Mesures nouvelles et observations | Génération du courrier de mesures nouvelles par EPN (tableaux nominatifs par mesure), commentaires et « prise en compte des observations DCB ». |
| M10 | Synthèses et cadrage | Récapitulatif par ministère et national (143 EPN) : budget voté, actuel, consommation, demande, projet, ressources propres, subvention, variation. Suivi du cadrage transmis et de ses composantes (mesures nouvelles, transferts de solde, sorties de carrière). |
| M11 | Historique et comparaison | Conservation des exercices clos en lecture seule ; comparaison d'un EPN, d'un ministère ou d'un compte d'une année à l'autre. |
| M12 | Pièces justificatives et traçabilité | Pièce jointe (décision, arrêté, état de paie) par mouvement ; journal de qui a créé, modifié ou validé quoi et quand. |

## 4. Règles de gestion et de calcul

Tous les taux et valeurs cités viennent des paramètres de l'exercice (M2), jamais d'une valeur codée en dur.

- **RG-01 Équation budgétaire** : pour chaque compte, Projection = Budget actuel N − Sorties + Entrées ; Projet N+1 = Projection + Ajustements.
- **RG-02 Ratio d'imposition** de l'agent = ITS ÷ brut imposable, lus sur son bulletin.
- **RG-03 Durée** d'un mouvement = mois entiers entre la date d'effet et la date de fin, plus les jours restants ÷ 30. Rappel : jusqu'au 31/12/N. Encours : 12 mois de N+1.
- **RG-04 Glissement catégoriel** : écart mensuel = (nouvel indice − ancien indice) × point d'indice ; G = écart × durée ; I = G × 15 % ; K = G + I. Ventilation : G × (1 − (8,33 % + ratio)) sur le compte de traitement de la catégorie (661100 à 661400) ; I × (1 − ratio) sur 663300 ; G × 16,67 % sur 648120 ; G × 8,33 % sur 648110 ; K × 1,2 % sur 629131 ; K × 0,4 % sur 629132 ; K × 1,2 % sur 629133 ; K × ratio sur 629134. Arrondi à l'unité, ligne par ligne.
- **RG-05 Retraites et décès** : même ventilation sur le solde de base × 12, plus chaque indemnité mensuelle × 12 sur son compte.
- **RG-06 Primes trimestrielles** : écart de montant × nombre de trimestres (rappel) et × 4 (encours).
- **RG-07 Pas de FDFP** : aucune ligne FDFP n'apparaît dans les calculs ni dans les états (voir point à confirmer n° 3).
- **RG-08 Compte unique** : chaque montant va sur un seul compte ; l'impôt part salariale va sur 629134 (la ligne 629139 « Autres taxes » reste disponible pour les autres cas).
- **RG-09 Pièce justificative** obligatoire pour valider un mouvement.
- **RG-10 Contrôle du cadrage** : alerte si le total national des projets dépasse le cadrage transmis.
- **RG-11 Exercice clos** : plus aucune modification, consultation et comparaison seulement.

## 5. États et exports

Chaque état s'exporte en Excel et en PDF, avec l'en-tête du Ministère et de la DCB.

| État | Niveau | Contenu |
| --- | --- | --- |
| Fiche budgétaire | EPN | Tableau par compte (voté, actuel, exécution, sorties, entrées, projection, ajustements, projet, demande, observations), synthèse des entrées et sorties, historique d'exécution |
| Détail des mouvements | EPN | Liste nominative par type de mouvement, avec rappel, encours et total |
| Courrier de mesures nouvelles | EPN | Lettre au Directeur Général avec un tableau nominatif par mesure et les observations |
| Synthèse par ministère | Section | Totaux des EPN de la section, sous-total |
| Récapitulatif national | Tous les EPN | Tableau des 143 EPN par section, avec commentaires et prise en compte des observations DCB |
| Suivi du cadrage | National | Cadrage transmis, composantes, écart avec le total des projets |
| Comparaison pluriannuelle | EPN, ministère ou compte | Montants et variations d'un exercice à l'autre |

## 6. Exigences techniques

- **Plateforme** : application de bureau Windows 10 et 11, installée sur chaque poste des chargés d'étude, en français.
- **Données** : une base de données partagée sur un serveur du réseau de la DCB, pour que plusieurs chargés d'étude travaillent en même temps sur des EPN différents. Un mode poste unique reste possible pour une démonstration.
- **Sécurité** : connexion par identifiant et mot de passe, droits selon le profil et les EPN affectés, journal des modifications non effaçable.
- **Imports** : lecture des fichiers Excel (.xlsx) et extraction des tableaux des PDF SIGOBE ; tout import passe par un écran de vérification avant enregistrement.
- **Exports** : Excel (.xlsx) et PDF ; courrier de mesures nouvelles aussi en Word (.docx) pour signature.
- **Reprise de l'existant** : import des classeurs 2027 actuels pour initialiser le premier exercice et l'historique d'exécution.
- **Performance** : recalcul d'un EPN en moins d'une seconde ; récapitulatif national en moins de 10 secondes.
- **Sauvegarde** : sauvegarde quotidienne de la base et export complet d'un exercice à la clôture.
- **Montants** : en FCFA, arrondis à l'unité, séparateur de milliers par espace.

## 7. Contrôles internes et piste d'audit

SIGEMAS contrôle chaque donnée au moment où elle entre et garde la trace de chaque action, pour qu'un contrôleur puisse refaire n'importe quel montant d'une fiche jusqu'à sa pièce justificative. Un contrôle **bloquant** empêche d'enregistrer ou de valider ; une **alerte** laisse passer mais exige un commentaire avant validation de la fiche. Les seuils cités sont des paramètres de l'exercice (M2).

### 7.1 Contrôles de cohérence

| N° | Étape | Contrôle | Type |
| --- | --- | --- | --- |
| CI-01 | Saisie | Champs obligatoires renseignés (matricule, type, date d'effet, indices ou montants) ; date d'effet antérieure à la date de fin et comprise dans N ou N+1 | Bloquant |
| CI-02 | Saisie | Indice présent dans la grille de la catégorie et du grade ; pour un glissement ou un avancement, nouvel indice supérieur à l'ancien | Bloquant |
| CI-03 | Saisie | Doublon : même agent, même type de mouvement, même date d'effet | Alerte |
| CI-04 | Saisie | Agent sorti (retraite, décès) qui reçoit une entrée après sa date de sortie | Alerte |
| CI-05 | Saisie | Ratio d'imposition (RG-02) hors de la plage paramétrée | Alerte |
| CI-06 | Import | Nombre de lignes et totaux par compte identiques entre le fichier et l'écran de vérification ; compte inconnu de la nomenclature rejeté | Bloquant |
| CI-07 | Import | Fichier déjà importé (même empreinte) | Alerte |
| CI-08 | Calcul | Somme des lignes ventilées égale au coût total recalculé du mouvement, à l'arrondi près | Bloquant |
| CI-09 | Calcul | Équation RG-01 vérifiée pour chaque compte et pour le total de l'EPN | Bloquant |
| CI-10 | Consolidation | Synthèse ministère égale à la somme de ses fiches EPN ; récapitulatif national égal à la somme des ministères | Bloquant |
| CI-11 | Analyse | Variation du projet N+1 par rapport au budget actuel N au-delà du seuil (par compte ou par EPN) | Alerte |
| CI-12 | Analyse | Écart avec le projet de l'exercice précédent au-delà du seuil | Alerte |
| CI-13 | Validation | Aucune fiche validée tant qu'il reste un contrôle bloquant, une alerte sans commentaire ou un mouvement sans pièce (RG-09) | Bloquant |
| CI-14 | Validation | La personne qui valide une fiche n'est pas celle qui a saisi ses mouvements | Bloquant |
| CI-15 | Paramètres | Modification d'un paramètre en cours d'exercice : recalcul, liste des EPN touchés, et fiches validées concernées repassées « à revoir » | Alerte |

Un état « Anomalies » liste, par EPN, les contrôles en échec et les alertes avec leur commentaire ; il s'exporte en Excel et en PDF comme les autres états.

### 7.2 Piste d'audit

- **Journal des actions** : chaque connexion, création, modification, annulation, validation, réouverture, import et export est enregistrée avec la date et l'heure, l'utilisateur, le poste, l'objet concerné, l'ancienne et la nouvelle valeur. Le journal est en ajout seul : aucun profil, administrateur compris, ne peut le modifier ni le purger.
- **Pas de suppression définitive** : un mouvement retiré passe à l'état « annulé » avec un motif obligatoire et reste visible dans le détail.
- **Remontée d'un montant** : depuis chaque case de la fiche EPN, un clic affiche les mouvements qui la composent, puis pour chacun les paramètres utilisés (point d'indice, taux, ratio) et la pièce jointe.
- **Versions de fiche** : chaque validation fige une version numérotée. La réouverture exige un motif, et un état compare deux versions compte par compte.
- **Paramètres datés** : chaque calcul garde la version des paramètres qui l'a produit, si bien qu'un exercice clos se recalcule à l'identique.
- **Fichiers importés conservés** : copie du fichier source et de son empreinte, reliée aux lignes qu'il a créées.
- **États identifiés** : chaque état exporté porte la date, l'utilisateur, la version de la fiche et son statut ; un PDF non validé porte la mention « Provisoire ».
- **Revue des accès** : la liste des comptes, profils et EPN affectés s'exporte pour revue ; un compte est désactivé, jamais supprimé.
- **Consultation du journal** : écran filtrable par EPN, utilisateur, période et type d'action, exportable en Excel, ouvert au chef d'équipe et à l'administrateur.

> Terminologie (décision d'ABDEL du 11/12/2026) : on parle d'**exercice** (budgétaire N+1), jamais de « campagne ».

## 8. Hypothèses retenues et points à confirmer

- Base partagée en réseau plutôt que poste unique. Combien de chargés d'étude et d'équipes en tout ? Un serveur est-il disponible à la DCB ?
- Retraites et décès : seuls les départs de l'année N sont comptés, sur 12 mois, comme aujourd'hui. Faut-il aussi les départs en cours d'année N+1 ?
- FDFP : pas de ligne séparée. Or le courrier de mesures nouvelles indique « impôt part patronale (y compris FDFP) ». Faut-il l'inclure dans l'impôt patronal (1,2 % + 1,6 %) ou l'ignorer ?
- Données de la Solde : arrivent-elles aussi en Excel ou en PDF, et sous quelle forme exacte ? Un exemple de fichier SIGOBE et de fichier Solde est nécessaire pour concevoir l'import.
- Liste des EPN : faut-il reprendre la liste des 143 EPN du récapitulatif actuel avec leur section, programme et type ?
- Profils : le chef d'équipe valide-t-il les fiches, ou chaque chargé d'étude est-il seul responsable ?
- Seuils d'alerte (CI-05, CI-11, CI-12) : hypothèse de 10 % de variation et d'une plage de ratio d'imposition de 0 à 35 %. Quelles valeurs la DCB retient-elle ?
- Profil contrôle : faut-il un profil en lecture seule (contrôle interne, Inspection, Cour des comptes) qui consulte fiches, états et journal sans rien modifier ?
- Séparation saisie et validation (CI-14) : applicable seulement si le chef d'équipe valide ; dans le cas contraire, la règle devient une alerte.

Décisions d'ABDEL du 11/12/2026 : base locale SQLite sur chaque poste, consolidation par paquets d'échange (ADR-002) ; primes trimestrielles en fractions de trimestre ; les mouvements sans pièce ne comptent pas dans la fiche.
