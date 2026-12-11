# SIGEMAS L2 : écrans de saisie — plan d'implémentation

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** donner à la DCB un programme Windows où un chargé d'étude se connecte, choisit la campagne et l'EPN, gère les agents, saisit les mouvements avec leur pièce justificative, voit les alertes, et où le chef d'équipe valide la fiche.

**Architecture:** les écrans WPF (`Sigemas.App`, net10.0-windows) ne contiennent que du XAML et des liaisons de données. Toute la logique d'écran est dans des ViewModels (`Sigemas.Presentation`, net10.0, CommunityToolkit.Mvvm) testés sous Linux, qui appellent les services de `Sigemas.Donnees` avec **un contexte neuf par opération** (règle issue du lot L0 : après un refus, le contexte est vidé). Les quelques services qui manquent (agents, référentiels, listes) sont ajoutés à `Sigemas.Donnees`.

**Tech Stack:** .NET 10, WPF, CommunityToolkit.Mvvm 8.4.*, EF Core 10 + SQLite, xUnit.

**Spec:** `docs/specs/2026-12-11-cahier-des-charges.md` (M3, M4, M5, M12, sections 2 et 7) et le Claude Doc « SIGEMAS : architecture technique (ADR) », lot L2. ABDEL a demandé de lancer directement, sans document de conception (11/12).

## Global Constraints

- Interface entièrement en français ; montants affichés en FCFA, format `N0` culture fr-FR (« 1 234 567 »).
- Base locale : `%LOCALAPPDATA%\SIGEMAS\sigemas.db`, `Database.Migrate()` au démarrage (ADR-002).
- Un `SigemasContext` neuf par opération, créé par `FabriqueContexte` qui y pose la session courante.
- Aucun calcul dans les ViewModels : l'aperçu d'un mouvement passe par `MoteurCalcul.Calculer`, la fiche par `ServiceFiche`.
- Un message d'`ErreurMetier` s'affiche tel quel dans la zone d'erreur de l'écran ; jamais de plantage du programme.
- `Sigemas.App` se compile aussi sous Linux (`EnableWindowsTargeting`) ; la CI ajoute un job `windows-latest` qui publie `SIGEMAS-win-x64.zip` (autonome, un seul exe).

## Review Focus

1. **Erreur métier pendant une saisie** (contrôle CI-01, fiche verrouillée, droits) : le message s'affiche, l'écran reste utilisable, rien n'est enregistré. Test : Task 4 `Enregistrer_ErreurMetier_MessageAfficheEtFormulaireGarde`.
2. **Chargé d'étude qui voit la liste des EPN** : seulement ses EPN (chef : ceux de son équipe ; admin : tous). Test : Task 2 `Epn_ChargeEtude_SeulementLesSiens`.
3. **Montants saisis en texte** (« 1 250 000 », « 1250000,5 ») : lus en culture fr-FR, refus clair si illisible. Test : Task 4 `Montant_SaisieFrancaise_LueCorrectement`.
4. **Pièce justificative trop lourde ou vide** : refus avant envoi en base (limite 20 Mo). Test : Task 4 `JoindrePiece_FichierTropLourd_Refuse`.
5. **Premier lancement sans utilisateur** : l'écran de création du premier administrateur apparaît au lieu de la connexion. Test : Task 2 `Demarrage_BaseVide_DemandePremierAdministrateur`.

---

### Task 1 : Services manquants (agents, référentiels, listes)

**Files:**
- Create: `src/Sigemas.Donnees/Services/ServiceAgents.cs`, `src/Sigemas.Donnees/Services/ServiceReferentiels.cs`
- Test: `tests/Sigemas.Donnees.Tests/AgentsTests.cs`, `tests/Sigemas.Donnees.Tests/ReferentielsServiceTests.cs`

**Interfaces:**
- Produces :
  - `ServiceAgents(SigemasContext db)` : `IReadOnlyList<Agent> Lister(int epnId)` (tri par nom ; `ExigerSaisie`) ; `Agent Enregistrer(Agent agent)` (Id 0 = création, sinon mise à jour des champs ; `ExigerSaisie` sur l'EPN ; matricule obligatoire et unique dans l'EPN → `"Le matricule {m} existe déjà dans cet EPN."` ; nom obligatoire ; indice > 0 ; montants ≥ 0 ; ITS ≤ brut imposable si brut > 0)
  - `ServiceReferentiels(SigemasContext db)` : `IReadOnlyList<Campagne> Campagnes()` (exercice décroissant) ; `IReadOnlyList<Epn> EpnAccessibles(int campagneId)` (filtrés par `Session.PeutSaisir`, tri par code) ; `Epn AjouterEpn(int campagneId, string codeSection, string libelleSection, string code, string sigle, string nom, TypeEpn type)` (administrateur ; section créée si absente ; code EPN unique dans la campagne → `"L'EPN {code} existe déjà dans cette campagne."`) ; `IReadOnlyList<Compte> Nomenclature()` (tri par ordre)
- [ ] **Step 1 : tests qui échouent** : `Enregistrer_Creation_PuisRelecture`, `Enregistrer_MatriculeEnDouble_Refuse`, `Enregistrer_EpnNonAffecte_Refuse`, `Enregistrer_ItsSuperieurAuBrut_Refuse`, `Lister_TriParNom`, `EpnAccessibles_ChargeEtude_SeulementLesSiens`, `AjouterEpn_CreeLaSection`, `AjouterEpn_ChargeEtude_Refuse`.
- [ ] **Step 2 :** `dotnet test SIGEMAS.slnx --filter "FullyQualifiedName~AgentsTests|FullyQualifiedName~ReferentielsServiceTests"` → échec de compilation.
- [ ] **Step 3 : implémenter.**
- [ ] **Step 4 :** `dotnet test SIGEMAS.slnx` → PASS.
- [ ] **Step 5 : commit** `feat(saisie): services des agents et des référentiels`

### Task 2 : Projets de présentation et d'application, connexion, accueil

**Files:**
- Create: `src/Sigemas.Presentation/` (csproj net10.0 + CommunityToolkit.Mvvm, `InternalsVisibleTo` tests), `FabriqueContexte.cs`, `IDialogues.cs`, `ViewModels/ConnexionViewModel.cs`, `ViewModels/AccueilViewModel.cs`, `Format.cs` ; `src/Sigemas.App/` (WPF : `App.xaml`, `MainWindow.xaml`, vues de connexion et d'accueil) ; `tests/Sigemas.Presentation.Tests/` ; `.github/workflows/ci.yml` (job Windows)
- Modify: `SIGEMAS.slnx`

**Interfaces:**
- Produces :
  - `FabriqueContexte(Func<SigemasContext> creer)` : `Session? Session { get; set; }` ; `SigemasContext Ouvrir()` (contexte neuf portant la session) ; `static FabriqueContexte PourFichier(string chemin)` (SQLite + ancre)
  - `IDialogues` : `string? ChoisirFichier(string filtre)` ; `bool Confirmer(string question)` ; `string? Demander(string question)` (texte libre, null si annulé)
  - `Format` : `static string Montant(decimal)` (fr-FR `N0`) ; `static bool LireMontant(string texte, out decimal)` (fr-FR, espaces et espaces insécables ignorés)
  - `ViewModelBase : ObservableObject` : `string? Erreur` ; `protected bool Executer(Action action)` (attrape `ErreurMetier`, met `Erreur`, renvoie false ; efface `Erreur` en cas de succès)
  - `ConnexionViewModel(FabriqueContexte f)` : `bool PremierLancement` (aucun utilisateur en base) ; `Identifiant`, `MotDePasse`, `NomComplet`, `Confirmation` ; `RelayCommand Connecter` ; `RelayCommand CreerAdministrateur` (mots de passe identiques sinon `"Les deux mots de passe diffèrent."`) ; `event Action<Session>? Connecte`
  - `AccueilViewModel(FabriqueContexte f, IDialogues d)` : `ObservableCollection<Campagne> Campagnes`, `Campagne? CampagneChoisie`, `ObservableCollection<Epn> Epns` (rechargés au changement de campagne), `Epn? EpnChoisi`, `bool EstAdministrateur`, `RelayCommand OuvrirCampagne` (exercice suivant le plus récent, ou année courante + 1), `RelayCommand AjouterEpn` (champs `NouveauCodeSection`…), `event Action<Campagne, Epn>? EpnOuvert`
  - `Sigemas.App` : base `%LOCALAPPDATA%\SIGEMAS\sigemas.db` ; poste = `Environment.MachineName` ; navigation Connexion → Accueil → espace EPN (onglets Agents, Mouvements, Fiche des tâches 3 à 5)
- [ ] **Step 1 : tests qui échouent** (ViewModels sur une base SQLite en mémoire) : `Demarrage_BaseVide_DemandePremierAdministrateur`, `CreerAdministrateur_MotsDePasseDifferents_Erreur`, `Connecter_MauvaisMotDePasse_ErreurAffichee`, `Connecter_Ok_EvenementEtSession`, `Epn_ChargeEtude_SeulementLesSiens`, `OuvrirCampagne_Administrateur_AjouteLaCampagne`, `Montant_SaisieFrancaise_LueCorrectement` (« 1 250 000 » → 1250000 ; « 12,5 » → 12.5 ; « abc » → false), `Montant_Affichage_SeparateurDeMilliers`.
- [ ] **Step 2 :** `dotnet test SIGEMAS.slnx --filter FullyQualifiedName~Sigemas.Presentation.Tests` → échec.
- [ ] **Step 3 : implémenter** ViewModels puis vues WPF ; ajouter le job CI `windows` : `dotnet publish src/Sigemas.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true`, archive téléversée en artefact `SIGEMAS-win-x64`.
- [ ] **Step 4 :** `dotnet build SIGEMAS.slnx` (y compris `Sigemas.App`) puis `dotnet test SIGEMAS.slnx` → PASS.
- [ ] **Step 5 : commit** `feat(ecrans): connexion, accueil et projet WPF`

### Task 3 : Écran des agents

**Files:** Create `src/Sigemas.Presentation/ViewModels/AgentsViewModel.cs`, vue `AgentsView.xaml` ; Test `tests/Sigemas.Presentation.Tests/AgentsViewModelTests.cs`

**Interfaces:**
- Consumes: `ServiceAgents` (Task 1).
- Produces : `AgentsViewModel(FabriqueContexte f, int campagneId, int epnId)` : `ObservableCollection<Agent> Agents` ; `Agent? AgentChoisi` ; formulaire `Matricule, Nom, Emploi, Categorie, Indice (string), SoldeBase, Its, BrutImposable (string), ObservableCollection<LigneIndemnite> Indemnites` (`LigneIndemnite { string Code; string Montant }`) ; `RelayCommand Nouveau`, `Enregistrer`, `AjouterIndemnite`, `RetirerIndemnite`
- [ ] **Step 1 : tests qui échouent** : `Charger_ListeLesAgentsDeLEpn`, `Nouveau_PuisEnregistrer_AjouteALaListe`, `Choisir_RemplitLeFormulaire`, `Enregistrer_MontantIllisible_Erreur` (« douze » → `"Montant illisible : douze"`), `Enregistrer_MatriculeEnDouble_ErreurEtListeInchangee`.
- [ ] **Step 2 → 4 :** comme ci-dessus.
- [ ] **Step 5 : commit** `feat(ecrans): agents de l'EPN`

### Task 4 : Écran des mouvements

**Files:** Create `src/Sigemas.Presentation/ViewModels/MouvementsViewModel.cs`, `FormulaireMouvement.cs`, vue `MouvementsView.xaml` ; Test `tests/Sigemas.Presentation.Tests/MouvementsViewModelTests.cs`

**Interfaces:**
- Consumes: `ServiceMouvements`, `ServiceFiche.Calculer(...).Mouvements` (détail), `ServiceAgents.Lister`, `MoteurCalcul.Calculer`, `IDialogues`.
- Produces :
  - `FormulaireMouvement` : `TypeMouvement Type` ; `Sens Sens` (déduit du type pour les types toujours d'entrée ou de sortie, choisi sinon) ; `Agent? Agent` ; `DateOnly? DateEffet` ; champs selon le genre du type : `ChangementIndice` (GlissementCategoriel, Avancement : catégorie, ancien et nouvel indice ; bulletin pris sur l'agent), `SituationAgent` (Retraite, Deces, MiseADisposition : bulletin et indemnités de l'agent), `VariationIndemnite` (PrimeIndemnite : compte, population, ancien et nouveau montant, périodicité), `MontantForfaitaire` (tous les autres types : compte, population, montant, période) ; `Mouvement Construire()` (lève `ErreurMetier` avec le champ manquant : `"Indiquez la date d'effet."`, etc.)
  - `MouvementsViewModel(FabriqueContexte f, IDialogues d, int campagneId, int epnId)` : `ObservableCollection<DetailMouvement> Mouvements` ; `FormulaireMouvement Formulaire` ; `string? Apercu` (« Rappel N : … · Encours N+1 : … · Total : … », recalculé à chaque changement du formulaire, vide si incomplet) ; `RelayCommand Enregistrer`, `JoindrePiece` (taille ≤ 20 Mo et > 0, sinon `"La pièce dépasse 20 Mo."` / `"La pièce justificative est vide."`), `ValiderMouvement`, `Annuler` (motif demandé par `IDialogues.Demander`)
- [ ] **Step 1 : tests qui échouent** : `Glissement_AgentChoisi_ApercuCalcule` (montants du test `Calculer_GlissementEtRetraite_FicheCoherente` : total 566 835), `Enregistrer_AjouteEnBrouillon`, `Enregistrer_ErreurMetier_MessageAfficheEtFormulaireGarde` (glissement sans agent → message CI-01, formulaire conservé, rien en base), `JoindrePiece_PuisValider_StatutValide`, `JoindrePiece_FichierTropLourd_Refuse`, `Annuler_MotifDemande`, `Annuler_DialogueAnnule_RienNeChange`.
- [ ] **Step 2 → 4.**
- [ ] **Step 5 : commit** `feat(ecrans): saisie des mouvements et pièces justificatives`

### Task 5 : Écran de la fiche : alertes, commentaires, validation

**Files:** Create `src/Sigemas.Presentation/ViewModels/FicheViewModel.cs`, vue `FicheView.xaml` ; Test `tests/Sigemas.Presentation.Tests/FicheViewModelTests.cs`

**Interfaces:**
- Consumes: `ServiceFiche`, `ServiceControles.ControlerFiche`, `ServiceValidation`.
- Produces : `FicheViewModel(FabriqueContexte f, IDialogues d, int campagneId, int epnId)` : `ObservableCollection<LigneFiche> Lignes` ; `TotalFiche? Total` ; `ObservableCollection<AlerteAffichee> Alertes` (`AlerteAffichee { Anomalie Anomalie; string? Commentaire }`) ; `string StatutFiche` (« Non validée », « Validée (version n) », « Rouverte », « À revoir ») ; `bool PeutValider` (session) ; `RelayCommand Actualiser`, `Commenter` (texte via `IDialogues.Demander`), `Valider`, `Rouvrir` (motif via `IDialogues.Demander`)
- [ ] **Step 1 : tests qui échouent** : `Charger_LignesEtTotal`, `Alertes_AvecCommentaireExistant`, `Commenter_PuisValider_StatutValidee`, `Valider_AlerteNonCommentee_ErreurListeLesCauses`, `Rouvrir_ChefEquipe_StatutRouverte`, `PeutValider_ChargeEtude_Faux`.
- [ ] **Step 2 → 4**, puis pousser et vérifier les deux jobs de CI (Linux et Windows) et la présence de l'artefact.
- [ ] **Step 5 : commit** `feat(ecrans): fiche, alertes et validation`
