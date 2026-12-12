# Lot L4 : imports (budget et exécution SIGOBE, données de la Solde, grilles indiciaires) — plan d'implémentation

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:executing-plans. Étapes en `- [ ]`.

**Goal:** le chargé d'étude importe, depuis un fichier Excel ou PDF, le budget voté et actuel N, l'exécution SIGOBE et les données de la Solde d'un EPN, après un écran de vérification ; l'administrateur importe la grille indiciaire du statut général, qui sert au contrôle CI-02.

**Architecture:** nouveau projet `Sigemas.Imports` (ClosedXML, PdfPig). Un lecteur unique transforme un fichier (.xlsx ou .pdf) en lignes « code de compte + libellé + montants par colonne ». Une analyse (sans écriture) rapproche ces lignes de la nomenclature selon le type d'import et la correspondance de colonnes choisie ; l'écran l'affiche ; l'intégration rejoue la même analyse et écrit.

**Tech Stack:** .NET 10, EF Core + SQLite, ClosedXML 0.105, PdfPig 0.1.16 (Apache 2.0), xUnit.

**Spec:** `docs/specs/2026-12-11-cahier-des-charges.md` (M1 grilles, M6 imports, CI-02, CI-06, CI-07, §7.2 journal). Modèles : onglets `OIPR_BP_2027` (fiche) et `DONNEES DE LA SOLDE` du classeur « Autres avantages », onglet `Grille (statut général)` du classeur des grilles.

## Décisions (tranchées par Claude, réversibles, notées dans la PR)

Aucun fichier SIGOBE ni fichier de la Solde réel n'a été fourni (§8 du cahier des charges). L'import est donc **générique et paramétrable** :
- Une ligne utile est une ligne dont une cellule (Excel) ou un mot (PDF) est un code de compte à 6 chiffres, suffixe `-1` toléré (convention des classeurs : `663300-1` = permanent). Les montants sont les nombres de la ligne, rangés par colonne.
- Population : bloc « personnel sous contrat / contractuel / non permanent » → Contractuel, sinon Permanent (détection sur les lignes de titre qui précèdent).
- L'utilisateur choisit l'onglet (Excel) et, pour chaque donnée attendue, la colonne qui la contient ; des correspondances par défaut reprennent les modèles d'ABDEL (fiche : C voté, D actuel, E exécution ; Solde : C transfert de solde, D avancement, E prime exceptionnelle, F spécialité médicale, G autre avantage).
- Données de la Solde : chaque montant non nul devient un mouvement `MontantForfaitaire` en entrée, période encours, date d'effet 01/01/N+1, avec le fichier importé comme pièce justificative, donc validé et compté dans la fiche. CI-01 n'exige plus d'agent pour un montant forfaitaire (montant global communiqué par la Solde).
- Budget/exécution : met à jour voté, actuel et/ou exécution des lignes de budget, sans toucher demande, ajustement ni observation.
- Grilles : import de l'onglet « Grille (statut général) » (grades A7…D1 en ligne d'en-tête, indices en dessous). CI-02 : nouvel indice absent de la grille de la catégorie → **alerte** (et non bloquant) tant que les grilles particulières (enseignants, santé, magistrats…) ne sont pas chargées ; sans grille chargée, pas de contrôle.

## Global Constraints

- CI-06 (bloquant) : l'écran montre le nombre de lignes lues, retenues et rejetées, et les totaux par colonne du fichier et des lignes retenues ; compte inconnu de la nomenclature → ligne rejetée avec le motif ; l'intégration recalcule l'analyse et refuse si les totaux diffèrent de ceux affichés.
- CI-07 (alerte) : fichier dont l'empreinte SHA-256 a déjà été importée pour le même EPN et le même type → avertissement « Ce fichier a déjà été importé le {date} par {utilisateur}. », l'utilisateur peut confirmer.
- Chaque intégration écrit `ActionJournal.Import` (type, fichier, empreinte, nombre de lignes) ; les écritures de données sont journalisées comme toute saisie.
- Droits : budget et Solde = `ExigerSaisie` sur l'EPN ; grilles = administrateur. Fiche validée ou exercice clos → refus habituels.
- Taille maximale d'un fichier importé : 20 Mo.

## Review Focus

1. Montants au format français dans un PDF (« 1 234 567 », « -50 000 ») découpés en plusieurs mots : un montant ne doit pas être lu comme trois nombres, ni deux colonnes voisines fusionnées.
2. Cellules Excel contenant des formules, du texte (« - », vide) ou des nombres stockés en texte : lues sans exception.
3. Fichier ni Excel ni PDF, PDF scanné sans texte, onglet sans aucun code de compte : message clair, rien n'est écrit.
4. Même compte présent deux fois dans le fichier : montants cumulés, signalé dans l'écran.
5. Import relancé après une première intégration (Solde) : les mouvements du premier import sont annulés puis remplacés, pas additionnés.

---

### Task 1 : lecteur de tableaux

**Files:** Create `src/Sigemas.Imports/Sigemas.Imports.csproj`, `LecteurTableaux.cs` ; Test `tests/Sigemas.Imports.Tests/LecteurTableauxTests.cs` (classeur et PDF fabriqués dans le test : ClosedXML et PDFsharp).

**Produces:** `record LigneLue(int Numero, string Code, Population Population, string Libelle, IReadOnlyDictionary<int, decimal> Montants)` (clé = n° de colonne 1-based pour Excel, n° d'ordre de colonne pour PDF) ; `record TableauLu(IReadOnlyList<string> Onglets, string Onglet, IReadOnlyList<string> EntetesColonnes, IReadOnlyList<LigneLue> Lignes)` ; `static TableauLu LecteurTableaux.Lire(string nomFichier, byte[] contenu, string? onglet = null)` ; `ErreurMetier` : « Format de fichier non pris en charge : utilisez un classeur Excel (.xlsx) ou un PDF. », « Aucun texte lisible dans ce PDF (document scanné ?). », « Aucun code de compte trouvé dans l'onglet {x}. ».
- [ ] Tests : `Excel_ModeleFiche_LitCodesEtColonnes` (code 661100 → {3:900, 4:1000, 5:400}) ; `Excel_SuffixeMoinsUn_Permanent` ; `Excel_BlocSousContrat_Contractuel` ; `Excel_FormulesEtTexte_SansErreur` ; `Pdf_MontantsFrancaisMultiMots_UnSeulNombreParColonne` ; `Pdf_ColonnesAlignees_MemeNumeroDeColonne` ; `Fichier_FormatInconnu_Refuse` ; `Excel_SansCode_Refuse`.

### Task 2 : analyse et intégration (budget, exécution, Solde), CI-06, CI-07

**Files:** Create `src/Sigemas.Imports/ServiceImports.cs`, `src/Sigemas.Donnees/Entites/FichierImporte.cs` (+ DbSet, migration `Imports`) ; Modify `ServiceControles.ControlerAjout` (agent non exigé pour `MontantForfaitaire`) ; Test `tests/Sigemas.Imports.Tests/ServiceImportsTests.cs`.

**Produces:**
- `enum TypeImport { Budget, Solde }` ; `enum Donnee { Vote, Actuel, Execution, TransfertSolde, Avancement, PrimeExceptionnelle, SpecialiteMedicale, AutreAvantage }` ; `static IReadOnlyDictionary<Donnee,int> Correspondances.ParDefaut(TypeImport)`.
- `record LigneAnalysee(int Numero, string Code, Population Population, string Libelle, IReadOnlyDictionary<Donnee, decimal> Montants, string? Rejet)` ; `record AnalyseImport(TypeImport Type, string NomFichier, string Empreinte, int LignesLues, IReadOnlyList<LigneAnalysee> Lignes, IReadOnlyDictionary<Donnee, decimal> TotauxFichier, IReadOnlyDictionary<Donnee, decimal> TotauxRetenus, string? DejaImporte, IReadOnlyList<string> Remarques)`.
- `FichierImporte : IAppartientAExercice { Id, ExerciceId, EpnId, TypeImport Type, NomFichier, Empreinte, DateTime Le, string Utilisateur, int Lignes }`.
- `ServiceImports(SigemasContext db)` : `AnalyseImport Analyser(int exerciceId, int epnId, TypeImport type, string nomFichier, byte[] contenu, string? onglet, IReadOnlyDictionary<Donnee,int> colonnes)` ; `void Integrer(int exerciceId, int epnId, AnalyseImport vue, byte[] contenu, string? onglet, IReadOnlyDictionary<Donnee,int> colonnes)` (CI-06 : réanalyse, totaux identiques sinon `ErreurMetier("Le fichier a changé depuis la vérification : relancez l'analyse.")`).
- [ ] Tests : `Analyser_Budget_TotauxEtRejets` (compte 999999 rejeté « Compte inconnu de la nomenclature ») ; `Analyser_CompteEnDouble_CumuleEtSignale` ; `Integrer_Budget_MetAJourSansToucherAjustement` ; `Integrer_Solde_MouvementsValidesAvecPiece` (fiche : entrées 661100 = montant) ; `Integrer_Solde_DeuxiemeImport_RemplaceLePremier` ; `Analyser_MemeFichier_DejaImporte` ; `Integrer_ContenuDifferent_Refuse` ; `Integrer_Journalise` ; `Integrer_EpnNonAffecte_Refuse` ; `Analyser_FichierTropGros_Refuse`.

### Task 3 : grilles indiciaires et CI-02

**Files:** Create `src/Sigemas.Donnees/Entites/Grille.cs` (`IndiceGrille { Id, string Grille, string Grade, int Indice }`, unique (Grille, Grade, Indice)), `src/Sigemas.Imports/ImportGrille.cs` ; Modify `ServiceControles` (CI-02) ; Test `tests/Sigemas.Imports.Tests/GrilleTests.cs`.

**Produces:** `static IReadOnlyList<(string Grade, int Indice)> ImportGrille.Lire(byte[] xlsx, string onglet)` (ligne d'en-tête = ligne contenant au moins 3 grades `^[A-D]\d$`) ; `ServiceImports.ImporterGrille(string nomGrille, byte[] xlsx, string onglet)` (administrateur, remplace la grille du même nom, journalisé) ; CI-02 dans `ControlerMouvements` : `ChangementIndice` dont le nouvel indice n'est dans aucun grade de la lettre de sa catégorie → alerte `CI-02` « Indice {n} absent de la grille de la catégorie {c}. » (aucune grille chargée → pas d'alerte).
- [ ] Tests : `Lire_GrilleStatutGeneral_GradesEtIndices` (A7 → 1960 … ; C3 présent) ; `ImporterGrille_ChargeEtude_Refuse` ; `ImporterGrille_DeuxFois_Remplace` ; `Ci02_IndiceHorsGrille_Alerte` ; `Ci02_IndiceDansLaGrille_RienASignaler` ; `Ci02_SansGrille_RienASignaler`.

### Task 4 : écrans

**Files:** Create `src/Sigemas.Presentation/ViewModels/ImportViewModel.cs`, `src/Sigemas.App/Vues/ImportVue.xaml(.cs)` ; Modify `EspaceEpnViewModel` (onglet « Imports »), `EspaceEpnVue.xaml`, `AccueilViewModel`/`AccueilVue` (bouton administrateur « Importer la grille indiciaire… ») ; Test `tests/Sigemas.Presentation.Tests/ImportViewModelTests.cs`.

**Produces:** `ImportViewModel(FabriqueContexte, IDialogues, int exerciceId, int epnId)` : `TypeImport Type`, `ChoisirFichierCommand`, `ObservableCollection<string> Onglets`, `string? Onglet`, `ObservableCollection<ChoixColonne> Colonnes` (`ChoixColonne { Donnee, string Libelle, int? Colonne }`), `IReadOnlyList<string> ColonnesDisponibles`, `AnalyserCommand`, `AnalyseImport? Analyse`, `IntegrerCommand` (confirmation si `DejaImporte`), `string? Information`.
- [ ] Tests : `ChoisirFichier_AnalyseAutomatique_AvecCorrespondancesParDefaut` ; `Integrer_SansAnalyse_Erreur` ; `Integrer_DejaImporte_DemandeConfirmation` ; `Integrer_Ok_MessageEtFicheMiseAJour` ; `AccueilAdmin_ImporterGrille`.

### Task 5 : revue finale, CI, PR
