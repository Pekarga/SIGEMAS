# SIGEMAS : cahier des charges

> Copie au 2026-12-11 du document de référence : https://claude.ai/artifact/Nmw4cPnTxpQMt1AMvJbwkZ
> En cas d'écart, le document en ligne fait foi.

SIGEMAS est une application Windows qui permet aux chargés d'étude de la Direction du Contrôle Budgétaire de projeter la masse salariale N+1 des quelque 143 EPN, de la saisie des mouvements jusqu'à la fiche budgétaire, la synthèse par ministère et le respect du cadrage, sans liens Excel ni copier-coller.

## 1. Contexte et objectifs

Chaque année, la DCB (Ministère de l'Économie, des Finances et du Budget, Côte d'Ivoire) élabore la masse salariale N+1 des EPN et assimilés. Aujourd'hui le travail repose sur 7 classeurs Excel par EPN, reliés par des liens externes, puis sur un tableau récapitulatif de 143 EPN répartis en une quarantaine de sections ministérielles, et sur un courrier Word de « mesures nouvelles » adressé à chaque EPN.

Objectifs de SIGEMAS :

1. Saisir une seule fois chaque mouvement (entrée ou sortie) et calculer automatiquement son coût par compte budgétaire.
2. Produire sans copier-coller la fiche budgétaire de chaque EPN, la synthèse par ministère et le tableau récapitulatif national.
3. Contrôler le projet global par rapport au cadrage transmis.
4. Centraliser les paramètres (point d'indice, taux, grilles, nomenclature) au lieu de les répéter dans les formules.
5. Conserver chaque campagne et comparer les années entre elles.
6. Tracer qui a saisi ou modifié quoi, et rattacher chaque montant à sa pièce justificative.

## 2. Utilisateurs et droits

Seuls les agents de la DCB utilisent SIGEMAS. Les EPN n'y accèdent pas : leurs données arrivent sous forme de pièces que le chargé d'étude saisit ou importe.

| Profil | Peut faire |
| --- | --- |
| Chargé d'étude | Saisir et modifier les mouvements des EPN qui lui sont affectés, lancer les calculs, éditer la fiche EPN et le courrier de mesures nouvelles |
| Chef d'équipe | Tout ce que fait le chargé d'étude pour les EPN de son équipe, valider ou renvoyer une fiche, saisir les ajustements et observations |
| Administrateur | Gérer les comptes, les affectations EPN, les paramètres, ouvrir et clôturer une campagne |

Une fiche validée est verrouillée ; seule une réouverture par le chef d'équipe permet de la modifier.

## 3. Fonctionnalités, module par module

| N° | Module | Fonctions attendues |
| --- | --- | --- |
| M1 | Référentiels | Ministères (sections) et programmes ; EPN (sigle, code, nom, type EPA/EPIC, section, programme, chargé d'étude) ; nomenclature des comptes avec sous-totaux, distinguant permanents et contractuels ; grilles indiciaires (statut général 2018 et grilles particulières) ; catalogue des primes et indemnités avec leur compte. |
| M2 | Paramètres de campagne | Exercice N+1, dates de référence (31/12/N, 31/12/N+1), valeur du point d'indice, taux (résidence 15 %, CGRAE 16,67 % et 8,33 %, impôt patronal 1,2 %, TA 0,4 %, TFPC 1,2 %), montants forfaitaires (ex. prime de tenue 125 000 puis 65 000). Une campagne copie les paramètres de la précédente. |
| M3 | Agents | Fiche agent par EPN : nom, matricule, emploi, catégorie/grade, indice, solde de base, ITS et brut imposable du bulletin, indemnités mensuelles. Réutilisable d'un mouvement à l'autre et d'une année à l'autre. |
| M4 | Entrées | Glissements catégoriels ; avancements ; transferts de solde positifs ; spécialité médicale ; prime exceptionnelle N+1 ; recrutements (fonctionnaires et contractuels) ; primes et indemnités par thème (recherche, encadrement, académique, émoluments hospitaliers, logement, transport, fonction, risque, intéressement, etc.) ; capital décès ; frais d'obsèques ; arriérés fiscaux et sociaux ; régularisations. Chaque mouvement est scindé en rappel N et encours N+1. |
| M5 | Sorties | Retraites ; décès ; mises à disponibilité ; transferts de solde négatifs ; avantages hors bulletin ; mesures ponctuelles de N venant en diminution (rappels, rallonges, prime exceptionnelle N, arriérés). |
| M6 | Imports | Données de la Solde et situation d'exécution SIGOBE à partir de fichiers Excel et PDF, avec écran de contrôle avant intégration. Import des budgets voté et actuel N. |
| M7 | Calcul et consolidation | Calcul automatique de chaque mouvement, ventilation par compte, totaux entrées et sorties par EPN, projection, ajustements, projet N+1. Recalcul immédiat à chaque modification. |
| M8 | Fiche budgétaire EPN | Budget voté N, budget actuel N, exécution au 30/06, sorties, entrées, projection, ajustements, projet N+1, demande de l'EPN, observations ; historique d'exécution sur 5 ans ; synthèse des entrées et sorties ; financement sur ressources propres. |
| M9 | Mesures nouvelles et observations | Génération du courrier de mesures nouvelles par EPN (tableaux nominatifs par mesure), commentaires et « prise en compte des observations DCB ». |
| M10 | Synthèses et cadrage | Récapitulatif par ministère et national (143 EPN) : budget voté, actuel, consommation, demande, projet, ressources propres, subvention, variation. Suivi du cadrage transmis et de ses composantes (mesures nouvelles, transferts de solde, sorties de carrière). |
| M11 | Historique et comparaison | Conservation des campagnes clôturées en lecture seule ; comparaison d'un EPN, d'un ministère ou d'un compte d'une année à l'autre. |
| M12 | Pièces justificatives et traçabilité | Pièce jointe (décision, arrêté, état de paie) par mouvement ; journal de qui a créé, modifié ou validé quoi et quand. |

## 4. Règles de gestion et de calcul

Tous les taux et valeurs cités viennent des paramètres de campagne (M2), jamais d'une valeur codée en dur.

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
- **RG-11 Campagne clôturée** : plus aucune modification, consultation et comparaison seulement.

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
| Comparaison pluriannuelle | EPN, ministère ou compte | Montants et variations d'une campagne à l'autre |

## 6. Exigences techniques

- **Plateforme** : application de bureau Windows 10 et 11, installée sur chaque poste des chargés d'étude, en français.
- **Données** : une base de données partagée sur un serveur du réseau de la DCB, pour que plusieurs chargés d'étude travaillent en même temps sur des EPN différents. Un mode poste unique reste possible pour une démonstration.
- **Sécurité** : connexion par identifiant et mot de passe, droits selon le profil et les EPN affectés, journal des modifications non effaçable.
- **Imports** : lecture des fichiers Excel (.xlsx) et extraction des tableaux des PDF SIGOBE ; tout import passe par un écran de vérification avant enregistrement.
- **Exports** : Excel (.xlsx) et PDF ; courrier de mesures nouvelles aussi en Word (.docx) pour signature.
- **Reprise de l'existant** : import des classeurs 2027 actuels pour initialiser la première campagne et l'historique d'exécution.
- **Performance** : recalcul d'un EPN en moins d'une seconde ; récapitulatif national en moins de 10 secondes.
- **Sauvegarde** : sauvegarde quotidienne de la base et export complet d'une campagne à la clôture.
- **Montants** : en FCFA, arrondis à l'unité, séparateur de milliers par espace.

## 7. Hypothèses retenues et points à confirmer

- Base partagée en réseau plutôt que poste unique. Combien de chargés d'étude et d'équipes en tout ? Un serveur est-il disponible à la DCB ?
- Retraites et décès : seuls les départs de l'année N sont comptés, sur 12 mois, comme aujourd'hui. Faut-il aussi les départs en cours d'année N+1 ?
- FDFP : pas de ligne séparée. Or le courrier de mesures nouvelles indique « impôt part patronale (y compris FDFP) ». Faut-il l'inclure dans l'impôt patronal (1,2 % + 1,6 %) ou l'ignorer ?
- Données de la Solde : arrivent-elles aussi en Excel ou en PDF, et sous quelle forme exacte ? Un exemple de fichier SIGOBE et de fichier Solde est nécessaire pour concevoir l'import.
- Liste des EPN : faut-il reprendre la liste des 143 EPN du récapitulatif actuel avec leur section, programme et type ?
- Profils : le chef d'équipe valide-t-il les fiches, ou chaque chargé d'étude est-il seul responsable ?
