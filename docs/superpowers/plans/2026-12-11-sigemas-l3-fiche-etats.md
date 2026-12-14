# Lot L3 : fiche budgétaire EPN et états Excel/PDF — plan d'implémentation

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:executing-plans. Étapes en `- [ ]`.

**Goal:** le chargé d'étude saisit le budget de l'EPN par compte et les compléments de la fiche, puis exporte la fiche budgétaire (avec l'état « Anomalies ») en Excel et en PDF, au format de son modèle « OIPR_BP_2027 ».

**Architecture:** nouveau projet `Sigemas.Etats` (net10.0, sans WPF) : un modèle d'état indépendant du format (`EtatFiche`) construit depuis la base, puis deux rédacteurs (`FicheExcel` avec ClosedXML, `FichePdf` avec PDFsharp-MigraDoc). Les compléments (budget par compte, historique d'exécution, évènements, commentaire) sont saisis dans l'onglet Fiche.

**Tech Stack:** .NET 10, EF Core 10 + SQLite, ClosedXML 0.105.x (MIT), PDFsharp-MigraDoc 6.2.x (MIT), polices Liberation Sans embarquées (SIL OFL 1.1), xUnit.

**Spec:** `docs/specs/2026-12-11-cahier-des-charges.md` (§3 M8, §5, §7.1 état Anomalies, §7.2 « États identifiés »). Modèle de mise en page : onglet `OIPR_BP_2027` du classeur Entrées/Sorties d'ABDEL.

## Décisions (ABDEL et coordinateur, 11/12)

- Mise en page = onglet `OIPR_BP_2027` : en-tête (section, EPN, programme, type), colonnes (a) voté N, (b) actuel N, (c) exécution au 30/06/N, (d) sorties, (e) entrées, (f)=b−d+e projection, (g) ajustements, (h)=f+g projet N+1, (i) demande de l'EPN, (j) observations ; sous-totaux par rubrique, totaux de groupe, total général ; puis synthèse entrées/sorties, synthèse des ajustements, financement sur ressources propres, historique d'exécution sur 5 ans, évènements majeurs, commentaire général.
- Historique d'exécution, évènements et commentaire : saisis à la main dans l'onglet Fiche en attendant l'import SIGOBE (L4).
- Le tableur contient des valeurs calculées par SIGEMAS, pas de formules liées.
- Choix tranchés par Claude (réversibles, notés dans la PR) : budget par compte saisi dans l'onglet Fiche (voté, actuel, exécution, demande par le chargé d'étude ; ajustement et observation réservés à qui peut valider, §2) ; état « Anomalies » de l'EPN = 2ᵉ onglet du classeur et dernière page du PDF (l'état national viendra en L5) ; chaque export est journalisé (`ActionJournal.Export`).

## Global Constraints

- Montants en FCFA arrondis à l'unité, format `# ##0` ; dates `dd/MM/yyyy` ; textes en français.
- En-tête de chaque état : « RÉPUBLIQUE DE CÔTE D'IVOIRE », « Ministère de l'Économie, des Finances et du Budget », « Direction du Contrôle Budgétaire ».
- Pied identifiant (§7.2) : « Édité le {date heure} par {utilisateur} · Fiche {statut}{, version n} ». Statut ≠ Validée → titre suivi de « PROVISOIRE » (Excel et PDF).
- Groupes de totaux (modèle) : « Charges fiscales et sociales » = Taxes et impôts directs + Pensions + Cotisations sociales ; « Salaires et accessoires du personnel permanent » = autres rubriques Permanent ; « Salaires et accessoires du personnel sous contrat » = rubriques Contractuel ; « Total général charges de personnel ».
- Financement sur ressources propres = projet N+1 des comptes 665950 (Primes d'intéressement) et 665960 (Indemnités de performance), toutes populations.
- Seule une fiche non validée accepte budget et compléments (garde `GardeFicheValidee` étendue).

## Review Focus

1. EPN sans aucun budget ni mouvement : l'export produit une fiche à zéro, sans exception.
2. Libellés longs, apostrophes et accents (« Pensions de retraite… CGRAE / Part Employeur ») : pas de coupure illisible ni de caractère perdu dans le PDF.
3. Fichier de destination ouvert dans Excel (verrouillé) : message clair, pas de plantage.
4. Montant négatif (ajustement en baisse) : signe affiché et totaux corrects.
5. Fiche validée puis export : pas de mention « PROVISOIRE », numéro de version présent.

---

### Task 1 : budget par compte et compléments de fiche (données)

**Files:** Create `src/Sigemas.Donnees/Entites/ComplementsFiche.cs`, `src/Sigemas.Donnees/Services/ServiceBudget.cs`, migration `ComplementsFiche` ; Modify `SigemasContext.cs`, `GardeFicheValidee.cs` ; Test `tests/Sigemas.Donnees.Tests/BudgetTests.cs`.

**Produces:**
- `ExecutionAnterieure : IAppartientAExercice { Id, ExerciceId, EpnId, int Annee, decimal BudgetFinal, decimal Execution }`, unique `(ExerciceId, EpnId, Annee)`.
- `ComplementFiche : IAppartientAExercice { Id, ExerciceId, EpnId, string? Evenements, string? Commentaire }`, unique `(ExerciceId, EpnId)`.
- `ServiceBudget(SigemasContext db)` :
  - `void EnregistrerLigne(int exerciceId, int epnId, CleCompte cle, decimal vote, decimal actuel, decimal execution, decimal demande, decimal ajustement, string? observation)` — `Droits.ExigerSaisie` ; compte inconnu → `ErreurMetier("Compte {code} inconnu.")` ; montant négatif sur voté/actuel/exécution/demande → `ErreurMetier("Les montants voté, actuel, exécution et demande ne peuvent pas être négatifs.")` ; ajustement ou observation modifiés sans `PeutValider` → `AccesRefuse("Ajustements et observations réservés au chef d'équipe.")`.
  - `void EnregistrerHistorique(int exerciceId, int epnId, IReadOnlyList<(int Annee, decimal BudgetFinal, decimal Execution)> annees)` — remplace les lignes ; années hors `[N−5, N−1]` (N = exercice N+1 − 1… soit `ExerciceN1−6 .. ExerciceN1−2`) refusées.
  - `void EnregistrerComplement(int exerciceId, int epnId, string? evenements, string? commentaire)`.
  - `(IReadOnlyList<ExecutionAnterieure> Historique, ComplementFiche? Complement) Complements(int exerciceId, int epnId)`.
- `GardeFicheValidee` couvre aussi `ExecutionAnterieure` et `ComplementFiche`.

- [ ] Tests (rouge) : `EnregistrerLigne_PuisFiche_ColonnesRemplies` (actuel 1 000 000, ajustement −50 000 par admin → ligne fiche Actuel 1 000 000, Projet 950 000) ; `EnregistrerLigne_MontantNegatif_Refuse` ; `EnregistrerLigne_AjustementParChargeEtude_Refuse` ; `EnregistrerLigne_ChargeEtude_SansAjustement_Accepte` ; `EnregistrerLigne_FicheValidee_Refuse` ; `EnregistrerHistorique_RemplaceLesAnnees` ; `EnregistrerHistorique_AnneeHorsPlage_Refuse` (2027 : plage 2021–2025) ; `EnregistrerComplement_RelectureIdentique`.
- [ ] Implémenter, migration `dotnet tool run dotnet-ef migrations add ComplementsFiche -p src/Sigemas.Donnees -o Migrations`, tests verts, commit.

### Task 2 : modèle d'état `EtatFiche`

**Files:** Create `src/Sigemas.Etats/Sigemas.Etats.csproj`, `EtatFiche.cs`, `ConstructeurEtatFiche.cs` ; Test `tests/Sigemas.Etats.Tests/ConstructeurEtatFicheTests.cs` (+ ajout à `SIGEMAS.slnx`).

**Produces:**
- `record EnTete(string Section, string CodeEpn, string SigleEpn, string NomEpn, string? Programme, string TypeEpn, int ExerciceN1)`.
- `record LigneEtat(GenreLigne Genre, string Code, string Libelle, decimal Vote, decimal Actuel, decimal Execution, decimal Sorties, decimal Entrees, decimal Projection, decimal Ajustement, decimal Projet, decimal Demande, string? Observation)` ; `enum GenreLigne { Compte, SousTotal, Groupe, TotalGeneral }`.
- `record PosteSynthese(string Libelle, decimal Montant)` ; `record EtatFiche(EnTete EnTete, IReadOnlyList<LigneEtat> Lignes, IReadOnlyList<PosteSynthese> EntreesEncours, IReadOnlyList<PosteSynthese> EntreesRappels, IReadOnlyList<PosteSynthese> Sorties, decimal AjustementsEnHausse, decimal AjustementsEnBaisse, IReadOnlyList<PosteSynthese> RessourcesPropres, IReadOnlyList<ExecutionAnneeEtat> Historique, string? Evenements, string? Commentaire, IReadOnlyList<AnomalieEtat> Anomalies, Identification Identification)` ; `record ExecutionAnneeEtat(int Annee, decimal BudgetFinal, decimal Execution)` (Disponible calculé) ; `record AnomalieEtat(string Code, string Niveau, string Message, string? Justification)` ; `record Identification(DateTime EditeLe, string Utilisateur, string Statut, int? Version, bool Provisoire)`.
- `static EtatFiche ConstructeurEtatFiche.Construire(EnTete, FicheBudgetaire, IReadOnlyList<ResultatMouvement>, …compléments, anomalies, identification)` — pur. Ordre des lignes : groupe « Charges fiscales et sociales » puis ses rubriques (lignes puis sous-total), groupe permanent, groupe sous contrat, total général. Libellés des types de mouvement : `LibellesMouvement.De(TypeMouvement)`.
- `ServiceEtats(SigemasContext db).Fiche(int exerciceId, int epnId) : EtatFiche` dans Sigemas.Donnees ? Non : dans `Sigemas.Etats` (référence Donnees), journalise `Export` par `ServiceEtats.JournaliserExport(epn, format)`.

- [ ] Tests : `Construire_GroupesEtTotaux_CommeLeModele` (vérifie l'ordre Groupe→Compte…→SousTotal et que le total du groupe « Charges fiscales et sociales » = somme de ses 3 sous-totaux) ; `Construire_SyntheseEntreesSorties_ParNatureEtPeriode` ; `Construire_RessourcesPropres_665950Et665960` ; `Construire_Ajustements_HausseEtBaisse` ; `Construire_FicheNonValidee_Provisoire` ; `ServiceEtats_Fiche_EpnVide_ToutAZero` ; `ServiceEtats_Fiche_JournaliseLExport`.

### Task 3 : export Excel

**Files:** Create `src/Sigemas.Etats/FicheExcel.cs` ; Test `tests/Sigemas.Etats.Tests/FicheExcelTests.cs`.

**Produces:** `static void FicheExcel.Ecrire(EtatFiche etat, Stream sortie)` — onglet « Fiche {code} {N+1} » paysage A4 ajusté à 1 page de large, onglet « Anomalies ».
- [ ] Tests (relecture du classeur avec ClosedXML) : en-têtes de colonnes (a)…(j) à la ligne attendue ; ligne du compte 661100 avec les montants ; total général ; titre contient « PROVISOIRE » si provisoire, pas sinon ; onglet « Anomalies » liste les anomalies ; pied d'identification présent ; format numérique `# ##0`.

### Task 4 : export PDF

**Files:** Create `src/Sigemas.Etats/FichePdf.cs`, `src/Sigemas.Etats/Polices/*` (LiberationSans Regular/Bold + licence), `ResolveurPolices.cs` ; Test `tests/Sigemas.Etats.Tests/FichePdfTests.cs`.

**Produces:** `static void FichePdf.Ecrire(EtatFiche etat, Stream sortie)` (A4 paysage).
- [ ] Tests : le flux commence par `%PDF` ; le texte extrait (PdfPig en test seulement) contient le nom de l'EPN, « Total général », un montant formaté, « PROVISOIRE » si provisoire ; libellés accentués intacts ; EPN vide → PDF valide.

### Task 5 : écran Fiche (budget, compléments, exports)

**Files:** Modify `FicheViewModel.cs`, `IDialogues.cs` (+ `string? ChoisirEmplacement(string filtre, string nomPropose)`), `DialoguesWpf.cs`, `FicheVue.xaml`, `BaseEcran.cs` ; Test `tests/Sigemas.Presentation.Tests/FicheExportTests.cs`.

**Produces:** `FicheViewModel` : `LigneFiche? LigneChoisie` + formulaire budget (`Vote, Actuel, Execution, Demande, Ajustement : string`, `Observation`) et `EnregistrerBudgetCommand` ; `ObservableCollection<LigneHistorique> Historique` (5 années pré-remplies) ; `Evenements`, `Commentaire`, `EnregistrerComplementsCommand` ; `ExporterExcelCommand`, `ExporterPdfCommand` (nom proposé `Fiche_{code}_{N+1}.xlsx|.pdf` ; fichier verrouillé → `Erreur` = « Impossible d'écrire le fichier : il est peut-être ouvert dans un autre programme. »).
- [ ] Tests : `EnregistrerBudget_MetAJourLaFiche` ; `EnregistrerBudget_MontantIllisible_Erreur` ; `Historique_CinqAnneesProposees` ; `ExporterExcel_EcritLeFichier` ; `ExporterPdf_AnnulationDuDialogue_RienNEstEcrit` ; `Exporter_FichierVerrouille_MessageClair`.

### Task 6 : revue finale, CI, PR

- [ ] `dotnet build SIGEMAS.slnx -warnaserror`, `dotnet test SIGEMAS.slnx`, revue de branche par un relecteur neuf, corrections, push, CI Windows verte, PR mise à jour.
