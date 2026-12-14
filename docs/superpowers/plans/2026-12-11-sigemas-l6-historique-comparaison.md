# SIGEMAS L6 : historique et comparaison des exercices — plan d'implémentation

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task.

**Goal:** Figer les montants des fiches à la clôture d'un exercice, comparer un EPN, un ministère ou un compte d'un exercice à l'autre (M11, état « Comparaison pluriannuelle »), et lever l'alerte CI-12.

**Architecture:** comparaison pure dans `Sigemas.Noyau/Fiches/Comparaison.cs` ; montants figés (`FicheFigee`) et `ServiceHistorique` dans `Sigemas.Donnees` ; CI-12 dans `ServiceControles.ControlerFiche` ; états `ComparaisonExcel` / `ComparaisonPdf` ; écran « Comparer les exercices » sur l'accueil et bouton « Clôturer l'exercice » (administrateur).

**Spec:** cahier des charges §3 (M11), §4 (RG-11), §5 (comparaison pluriannuelle), §7.1 (CI-12), §7.2 (paramètres datés) ; ADR-002 (montants figés à la clôture).

## Conception (tranchée par Claude, skills finance:variance-analysis et data:validate-data)

| Sujet | Choix | Pourquoi |
| --- | --- | --- |
| Montants figés | À la clôture, une `FicheFigee` par EPN : section, sigle, lignes par compte (voté, actuel, exécution, sorties, entrées, ajustement, projet, demande) en JSON. Écrite dans la même opération que le passage à « clos » | ADR-002 ; un exercice clos ne change plus (RG-11) |
| Source des montants | Exercice clos : montants figés ; exercice ouvert : recalcul | Comparer ce qui a été arrêté |
| Axes | EPN (par code), ministère (par code de section), compte (code + population) ; filtre facultatif sur une section ou un EPN | M11 |
| Écart | Écart = projet B − projet A ; % = écart ÷ projet A (vide si A = 0) ; dépassement si |%| > seuil de variation de l'exercice B (10 %) | Seuil existant CI-11/CI-12 |
| Pont (variance-analysis) | Projet A → projet B décomposé en Δ budget actuel, − Δ sorties, + Δ entrées, + Δ ajustements ; la somme est vérifiée égale à l'écart | Équation RG-01, décomposition exacte |
| CI-12 | Alerte sur la fiche si le projet total de l'EPN s'écarte de plus du seuil du projet de l'exercice précédent (même code d'EPN) ; rien si l'EPN n'existait pas ou valait 0 | Spec §7.1 |
| Exports | Excel (écart et % en formules, pont) et PDF | §5 |

## Tâches

1. Noyau : `Comparaison` (lignes, écart, %, dépassement, pont, contrôle de réconciliation). Tests.
2. Donnees : entité `FicheFigee` + migration ; `ServiceExercice.Cloturer` fige les fiches ; `ServiceHistorique.Montants(exerciceId)` et `Comparer(a, b, axe, filtre)` ; CI-12 dans `ControlerFiche`. Tests.
3. Etats : `ComparaisonExcel`, `ComparaisonPdf`. Tests + recalcul LibreOffice.
4. Écrans : `ComparaisonViewModel` sur l'accueil ; bouton de clôture avec confirmation. Tests VM.
5. Relecture indépendante, corrections, PR.

## Review Focus

1. Exercice précédent absent ou EPN nouveau : pas d'alerte CI-12, ligne « nouveau » dans la comparaison.
2. EPN disparu dans B : ligne avec B = 0.
3. Clôture d'un exercice déjà clos : rien ne change.
4. Comparaison d'un exercice avec lui-même : écarts nuls.
5. Utilisateur limité à ses EPN : la comparaison ne montre que son périmètre.
