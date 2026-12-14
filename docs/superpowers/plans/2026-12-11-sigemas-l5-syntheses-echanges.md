# SIGEMAS L5 : synthèses, paquets d'échange et courrier — plan d'implémentation

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Produire la synthèse par ministère et le récapitulatif national (M10, CI-10) avec le suivi du cadrage, l'état « Anomalies » national, le courrier Word de mesures nouvelles par EPN (M9), et les paquets d'échange EPN (fichier + SHA-256, ADR-002) qui permettent de consolider des bases locales.

**Architecture:** calcul pur du récapitulatif dans `Sigemas.Noyau` ; lecture de la base et droits dans `Sigemas.Donnees` (`ServiceSyntheses`, `ServicePaquets`) ; mise en forme Excel/PDF/Word dans `Sigemas.Etats` ; écrans dans `Sigemas.Presentation` + `Sigemas.App`.

**Tech Stack:** .NET 10, EF Core 10 + SQLite, ClosedXML 0.105.1, PDFsharp-MigraDoc 6.2.4, DocumentFormat.OpenXml (déjà tiré par ClosedXML), System.IO.Compression, xUnit.

**Spec:** `docs/specs/2026-12-11-cahier-des-charges.md` §3 (M9, M10), §5 (états), §7.1 (CI-10), §7.2 ; ADR-002 (base locale, consolidation par paquets d'échange).

## Conception (brainstorming tranché par Claude, consigne d'ABDEL « ne t'arrête pas »)

Modèles de référence : `Récap_Comtaire_2027` (upload fcacc846) et le courrier Word « mesures nouvelles » (upload 42641b13).

| Sujet | Choix | Pourquoi | Coût si faux |
| --- | --- | --- | --- |
| Périmètre du récapitulatif | Les EPN que l'utilisateur peut traiter : tous pour l'administrateur (national), son équipe pour le chef, les siens pour le chargé d'étude ; le titre dit « national » seulement si tous les EPN de l'exercice y sont | Droits existants (`Session.PeutSaisir`) ; chaque poste a sa base | Un filtre à changer |
| Synthèse par ministère | Même état filtré sur une section | Une seule mise en forme | Faible |
| Colonnes | N°, sigle, voté N, actuel N, exécution 30/06, estimation 31/12 (= exécution × 12/6), demande N+1, projet N+1, ressources propres N+1 (665950 + 665960), subvention (= projet − RP), variation (= projet − actuel), statut de la fiche, commentaire, prise en compte des observations DCB | Colonnes du récap d'ABDEL ; la colonne « Pages » est retirée | Ajouter une colonne |
| CI-10 | Sous-totaux et total en formules Excel ; contrôle : chaque sous-total = somme de ses EPN, total = somme des sections, et pour une fiche validée le projet figé de la version = projet recalculé (bloquant sinon) | Le calcul étant fait par le même code, le seul vrai écart possible vient d'une fiche validée dont les paramètres ont changé | Faible |
| Cadrage | Saisi par l'administrateur pour l'exercice : cadrage transmis, mesures nouvelles, transferts de solde, mesures additionnelles, sorties de carrière ; « nouveau cadrage » = somme ; écart = projet total − nouveau cadrage | Bloc « Détermination du cadrage » du récap | Faible |
| « Prise en compte des observations DCB » | Nouveau texte de la fiche (`ComplementFiche.PriseEnCompte`), saisi dans l'onglet Fiche | Colonne M du récap | Faible |
| État Anomalies national | Onglet « Anomalies » du classeur et section du PDF du récapitulatif : EPN, code, niveau, message, justification | Spec §7.1 | Faible |
| Courrier | Word seulement (.docx, Open XML) ; un tableau nominatif par nature de mouvement d'entrée validé : N°, noms et prénoms, matricule, rémunération (solde + indemnités), cotisations retraite part patronale, part salariale, impôt part patronale (y compris taxes), part salariale, total ; ligne de total ; puis le commentaire et la prise en compte des observations | Courrier d'ABDEL ; « pour signature » ; Word imprime en PDF | Ajouter un PDF |
| Ventilation vers les colonnes du courrier | Impôt patronal : 629131, 629132, 629133, 629139 ; impôt salarial : 629134 ; retraite patronale : 648120, 648210, 664200, 664300, 664320, 664900 ; retraite salariale : 648110, 648220, 664310 ; le reste en rémunération | Nomenclature | Table à ajuster |
| Paquet d'échange | Fichier zip `.sgp` : `paquet.json` (EPN, section, programme, agents, mouvements, pièces, budget, historique, compléments, commentaires d'alerte, versions de fiche, fichiers importés, extrait du journal de l'EPN) + `manifeste.json` (format, exercice, EPN, émetteur, poste, date, SHA-256 de `paquet.json`) | ADR-002 | Format versionné |
| Import d'un paquet | Vérifie l'empreinte (refus si altéré), l'exercice (même N+1, ouvert), le droit sur l'EPN ; remplace toutes les données de l'EPN dans une transaction ; refusé si la fiche locale est validée (garde existante) ; utilisateurs rapprochés par identifiant, un identifiant inconnu devient un compte désactivé ; le paquet lui-même est gardé (`TypeImport.Paquet`) et l'import est journalisé avec l'empreinte | Le chef consolide les bases de ses chargés d'étude | Faible ; tout est en transaction |

## Global Constraints

- Français partout, terme « exercice ».
- TreatWarningsAsErrors, Nullable ; pas de nouveau paquet NuGet hors DocumentFormat.OpenXml (déjà présent).
- Montants en francs, format Excel `#,##0;-#,##0;"-"`, police Arial ; PDF Liberation Sans.
- Chaque export est journalisé (ActionJournal.Export), chaque import (ActionJournal.Import).

## Review Focus

1. Paquet altéré d'un octet → refusé avec un message clair, rien d'écrit.
2. Paquet importé deux fois → même résultat, pas de doublon.
3. Paquet d'un EPN dont la fiche locale est validée → refus, base intacte.
4. Récap sans aucun EPN ou section vide → état vide mais valide.
5. Courrier d'un EPN sans mouvement d'entrée → courrier avec la mention « Aucune mesure nouvelle ».

---

### Task 1 : récapitulatif pur et CI-10 (Noyau)

**Files:** Create `src/Sigemas.Noyau/Fiches/Recapitulatif.cs` ; Test `tests/Sigemas.Noyau.Tests/RecapitulatifTests.cs`.

**Interfaces — Produces:**
- `record TotauxEpn(decimal Vote, decimal Actuel, decimal Execution, decimal Demande, decimal Projet, decimal RessourcesPropres)` avec `Estimation => Execution * 12 / 6`, `Subvention => Projet - RessourcesPropres`, `Variation => Projet - Actuel`, `operator +`, `Zero`.
- `record LigneRecap(int Numero, string CodeEpn, string Sigle, string Statut, TotauxEpn Totaux, string? Commentaire, string? PriseEnCompte, decimal? ProjetFige)`.
- `record SectionRecap(string Code, string Libelle, IReadOnlyList<LigneRecap> Lignes, TotauxEpn SousTotal)`.
- `record Recap(IReadOnlyList<SectionRecap> Sections, TotauxEpn Total)`.
- `static class ConstructeurRecap { Recap Construire(IEnumerable<(string CodeSection, string LibelleSection, LigneRecap Ligne)>) ; IReadOnlyList<Anomalie> Controler(Recap) }` ; sections triées par code, EPN par sigle, numéros 1..n.

- [ ] Tests : sous-totaux et total ; estimation, subvention, variation ; CI-10 bloquant quand `ProjetFige` ≠ `Projet` ; CI-10 bloquant quand un sous-total ne correspond pas (recap fabriqué à la main) ; aucun EPN → total zéro.
- [ ] Implémenter, tests verts, commit `feat(noyau): récapitulatif par section et contrôle CI-10`.

### Task 2 : données des synthèses (Donnees)

**Files:** Create `src/Sigemas.Donnees/Entites/Cadrage.cs`, `src/Sigemas.Donnees/Services/ServiceSyntheses.cs` ; Modify `ComplementsFiche.cs` (+ `PriseEnCompte`), `SigemasContext.cs`, `ServiceBudget.EnregistrerComplement` (+ paramètre `priseEnCompte`) ; migration `Syntheses` ; Test `tests/Sigemas.Donnees.Tests/ServiceSynthesesTests.cs`.

**Interfaces — Produces:**
- `class Cadrage : IAppartientAExercice { Id, ExerciceId, CadrageTransmis, MesuresNouvelles, TransfertsSolde, MesuresAdditionnelles, SortiesCarriere }` ; `NouveauCadrage` calculé.
- `record DonneesRecap(int ExerciceN1, bool National, Recap Recap, IReadOnlyList<(string CodeEpn, Anomalie Anomalie, string? Justification)> Anomalies, Cadrage? Cadrage)`.
- `ServiceSyntheses.Recapitulatif(int exerciceId, int? sectionId) : DonneesRecap` ; `Cadrage(int exerciceId) : Cadrage?` ; `EnregistrerCadrage(int exerciceId, decimal transmis, decimal mesures, decimal transferts, decimal additionnelles, decimal sorties)` (administrateur) ; `JournaliserExport(int exerciceId, string fichier)`.

- [ ] Tests : admin voit tous les EPN, `National` vrai ; chargé d'étude limité aux siens, `National` faux ; filtre section ; ressources propres = projet 665950 + 665960 ; fiche validée puis paramètre changé → CI-10 ; cadrage réservé à l'administrateur ; prise en compte enregistrée.
- [ ] Implémenter, migration, tests verts, commit `feat(donnees): synthèses, cadrage et prise en compte des observations`.

### Task 3 : états du récapitulatif (Etats)

**Files:** Create `src/Sigemas.Etats/RecapExcel.cs`, `RecapPdf.cs` ; Modify `NomsFichiers.cs` (`Recap(n1, section?)`) ; Test `tests/Sigemas.Etats.Tests/RecapTests.cs`.

**Interfaces — Produces:** `RecapExcel.Ecrire(DonneesRecap, Identification, Stream)` ; `RecapPdf.Ecrire(DonneesRecap, Identification, Stream)`.

- [ ] Tests : formules SUM des sous-totaux et du total, J = H − I, K = H − D, F = E*12/6 ; onglet « Anomalies » ; bloc cadrage avec formule du nouveau cadrage ; PDF lisible par PdfPig contenant le total et « RÉCAPITULATIF ».
- [ ] Implémenter, recalcul LibreOffice sans erreur, commit `feat(etats): récapitulatif et synthèse par ministère en Excel et PDF`.

### Task 4 : courrier Word des mesures nouvelles (Etats)

**Files:** Create `src/Sigemas.Etats/Courrier.cs` (modèle + constructeur pur), `CourrierWord.cs` ; Modify `ServiceEtats` (`Courrier(exerciceId, epnId)`) ; Test `tests/Sigemas.Etats.Tests/CourrierTests.cs`.

**Interfaces — Produces:** `record LigneCourrier(string Nom, string Matricule, decimal Remuneration, decimal RetraitePatronale, decimal RetraiteSalariale, decimal ImpotPatronal, decimal ImpotSalarial)` + `Total` ; `record MesureCourrier(string Titre, IReadOnlyList<LigneCourrier> Lignes)` ; `record EtatCourrier(EnTete, IReadOnlyList<MesureCourrier>, string? Commentaire, string? PriseEnCompte, Identification)` ; `CourrierWord.Ecrire(EtatCourrier, Stream)`.

- [ ] Tests : répartition par colonnes selon la table de ventilation ; regroupement par nature, brouillons et sorties exclus ; total par mesure ; docx ouvrable par OpenXml, contient destinataire, objet, titres et totaux ; EPN sans entrée → « Aucune mesure nouvelle ».
- [ ] Implémenter, commit `feat(etats): courrier Word des mesures nouvelles`.

### Task 5 : paquets d'échange (Donnees)

**Files:** Create `src/Sigemas.Donnees/Echanges/Paquet.cs` (DTO), `ServicePaquets.cs` ; Modify `FichierImporte.cs` (`TypeImport.Paquet`) ; Test `tests/Sigemas.Donnees.Tests/ServicePaquetsTests.cs`.

**Interfaces — Produces:** `ServicePaquets.Exporter(int exerciceId, int epnId) : (byte[] Contenu, string Empreinte)` ; `Lire(byte[]) : ResumePaquet(string CodeEpn, string Sigle, int ExerciceN1, string Emetteur, DateTime Le, string Empreinte, int Agents, int Mouvements)` ; `Importer(byte[]) : ResumePaquet`.

- [ ] Tests : aller-retour entre deux bases (fiche recalculée identique, pièces et versions présentes) ; octet modifié → refus ; double import → pas de doublon ; fiche validée localement → refus, base intacte ; exercice absent → refus ; utilisateur inconnu → compte désactivé ; journal contient l'import avec l'empreinte.
- [ ] Implémenter, commit `feat(donnees): paquets d'échange EPN avec empreinte SHA-256`.

### Task 6 : écrans

**Files:** Create `src/Sigemas.Presentation/ViewModels/SynthesesViewModel.cs`, `src/Sigemas.App/Vues/SynthesesVue.xaml(.cs)` ; Modify `AccueilViewModel` (import de paquet, onglet Synthèses), `FicheViewModel` (prise en compte, courrier Word, export de paquet), vues correspondantes ; Test `tests/Sigemas.Presentation.Tests/SynthesesViewModelTests.cs`.

- [ ] Tests VM : export Excel/PDF du récap vers l'emplacement choisi et journalisé ; cadrage (admin) ; courrier enregistré ; paquet exporté puis importé, avec confirmation qui montre l'empreinte.
- [ ] Implémenter, build Windows en CI, commit `feat(app): écrans des synthèses, du courrier et des paquets`.

### Task 7 : relecture finale et PR

- [ ] Relecture indépendante (opus) ; points critiques et importants corrigés en TDD ; PR #1 mise à jour.
