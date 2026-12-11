# SIGEMAS L0 fin du socle : comptes, droits, contrôles internes et piste d'audit — plan d'implémentation

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Ajouter au moteur existant les utilisateurs et leurs droits, le journal chaîné, l'annulation au lieu de la suppression, les contrôles internes CI-01 à CI-14 qui ne dépendent ni des imports ni des synthèses, et la validation versionnée des fiches.

**Architecture:** Tout reste dans `Sigemas.Noyau` (règles pures : contrôles, empreintes) et `Sigemas.Donnees` (entités, services, intercepteurs EF), testés sous Linux. Le contexte EF porte une `Session` (utilisateur connecté et poste) ; les services vérifient les droits à partir d'elle, et un intercepteur écrit chaque modification dans un journal dont chaque ligne contient l'empreinte SHA-256 de la précédente. Les écrans WPF (lot L2) appelleront ces services sans logique propre.

**Tech Stack:** .NET 10, C#, EF Core 10 + SQLite locale, xUnit. Mots de passe : PBKDF2-SHA256 de la bibliothèque standard (`Rfc2898DeriveBytes.Pbkdf2`), aucune dépendance ajoutée.

**Spec:** `docs/specs/2026-12-11-cahier-des-charges.md` §2 (profils), §7 (contrôles internes et piste d'audit) ; ADR https://claude.ai/artifact/Udcink7tvMFxPtg1tK7Dva (ADR-002 : base locale, journal chaîné par empreintes). Plan précédent réalisé : `docs/superpowers/plans/2026-12-11-sigemas-l1-moteur-calcul.md`.

## Place de ce plan dans les lots

| Lot | Ce plan couvre | Plus tard |
| --- | --- | --- |
| L0 Socle | Comptes, profils, affectations, connexion, journal chaîné, revue des accès (données) | Écran de connexion (L2) |
| L2 Saisie | Annulation avec motif, contrôles de saisie CI-01, CI-03, CI-04, CI-05, validation et réouverture des fiches (CI-13, CI-14), versions, paramètres datés, CI-15 | Écrans WPF, verrou d'édition |
| L3, L4, L5 | Contrôles de calcul CI-08, CI-09, CI-11 sur la fiche | CI-02 (grilles, L4), CI-06/CI-07 (imports, L4), CI-10 (synthèses, L5), CI-12 (campagne précédente, L6), état « Anomalies » (L3), paquets d'échange (L5) |

## Global Constraints

- Contraintes du plan L1 toujours valables : `net10.0`, `TreatWarningsAsErrors`, montants `decimal` arrondis à l'unité, identifiants en français sans accents, messages d'erreur en français, `dotnet test SIGEMAS.slnx` vert sous Linux.
- Base SQLite locale ; chaque changement de modèle s'accompagne d'une migration (`dotnet tool run dotnet-ef migrations add <Nom> -p src/Sigemas.Donnees -o Migrations`) ; les tests appliquent les migrations (`BaseDeTest` appelle `Database.Migrate()`).
- Profils (§2) : `ChargeEtude`, `ChefEquipe`, `Administrateur`. Hypothèse retenue (§8, point « Profils ») : le chef d'équipe valide les fiches, donc CI-14 est bloquant.
- Seuils (§8) : variation 10 % (`SeuilVariation = 0.10m`), ratio d'imposition entre 0 et 35 % (`RatioMin = 0m`, `RatioMax = 0.35m`), dans `ParametresCampagne`, avec ces valeurs par défaut pour relire les campagnes déjà enregistrées.
- Journal : SHA-256 en hexadécimal minuscule ; empreinte de la première ligne calculée avec une empreinte précédente de 64 zéros ; horodatage UTC au format ISO 8601 `O`.
- Mots de passe : 8 caractères au moins ; PBKDF2-SHA256, 600 000 itérations, sel aléatoire de 16 octets, clé de 32 octets ; comparaison en temps constant (`CryptographicOperations.FixedTimeEquals`).
- Un compte utilisateur se désactive, ne se supprime jamais ; un mouvement s'annule avec motif, ne se supprime jamais (§7.2).
- Messages d'alerte et de blocage exactement ceux écrits dans ce plan.

## Review Focus

1. **Journal falsifié dans le fichier SQLite** (ligne modifiée, supprimée ou insérée hors application) : la vérification nomme la première ligne en rupture au lieu de dire « intègre ». Test : Task 3 `Verifier_LigneSupprimeeEnSql_SignaleLaRupture`.
2. **Écriture sans session** (code qui oublie d'ouvrir une session) : refus explicite, pas d'écriture anonyme dans le journal. Test : Task 2 `Ecriture_SansSession_Refusee`.
3. **Chargé d'étude qui agit sur un EPN qui ne lui est pas affecté** : refus nommant l'EPN. Test : Task 2 `ChargeEtude_EpnNonAffecte_Refuse`.
4. **Fiche validée puis mouvement ajouté ou annulé** : refus tant que la fiche n'est pas rouverte (§2 « une fiche validée est verrouillée »). Test : Task 7 `FicheValidee_AjoutMouvement_Refuse`.
5. **Paramètres modifiés après validation** (CI-15) : les fiches validées de la campagne passent « à revoir » et la version figée garde les anciens paramètres. Test : Task 7 `ModificationParametres_FichesValideesARevoir`.

---

## Structure des fichiers

```
src/Sigemas.Noyau/
  ParametresCampagne.cs            + SeuilVariation, RatioMin, RatioMax
  Controles/Anomalie.cs            NiveauControle, Anomalie
  Controles/ControlesFiche.cs      CI-08, CI-09, CI-11
  Audit/Empreinte.cs               SHA-256 du journal
src/Sigemas.Donnees/
  Securite/MotDePasse.cs           PBKDF2
  Securite/Session.cs              Session, Droits, AccesRefuse
  Entites/Utilisateurs.cs          Utilisateur, Profil, Affectation
  Entites/Journal.cs               EntreeJournal, ActionJournal
  Entites/Validation.cs            VersionFiche, StatutFiche, CommentaireAlerte
  Entites/Saisies.cs               + StatutMouvement.Annule, MotifAnnulation, CreePar
  JournalChaine.cs                 intercepteur d'écriture du journal
  GardeFicheValidee.cs             verrou des fiches validées
  Services/ServiceComptes.cs       comptes, connexion, revue des accès
  Services/ServiceJournal.cs       écriture explicite, vérification, consultation
  Services/ServiceControles.cs     CI-01, CI-03, CI-04, CI-05 + contrôles de fiche
  Services/ServiceValidation.cs    validation, réouverture, versions, CI-13, CI-14, CI-15
tests/…                            un fichier de tests par service
```

---

### Task 1 : Comptes utilisateurs, mots de passe et connexion

**Files:**
- Create: `src/Sigemas.Donnees/Securite/MotDePasse.cs`, `src/Sigemas.Donnees/Entites/Utilisateurs.cs`, `src/Sigemas.Donnees/Services/ServiceComptes.cs`
- Modify: `src/Sigemas.Donnees/SigemasContext.cs` (DbSets, index), migration `Utilisateurs`
- Test: `tests/Sigemas.Donnees.Tests/MotDePasseTests.cs`, `tests/Sigemas.Donnees.Tests/ComptesTests.cs`

**Interfaces:**
- Produces :
  - `static class MotDePasse` : `string Hacher(string motDePasse)` (format `pbkdf2-sha256$600000$<sel base64>$<clé base64>`), `bool Verifier(string motDePasse, string hache)` ; mot de passe de moins de 8 caractères → `ErreurMetier("Le mot de passe doit contenir au moins 8 caractères.")`
  - `enum Profil { ChargeEtude, ChefEquipe, Administrateur }`
  - `Utilisateur { Id, Identifiant (unique, insensible à la casse : stocké en minuscules), NomComplet, Profil, int? ChefEquipeId, bool Actif, string HacheMotDePasse, DateTime CreeLe }`
  - `Affectation { Id, UtilisateurId, string CodeEpn }`, unique `(UtilisateurId, CodeEpn)` ; l'affectation suit le code EPN d'une campagne à l'autre
  - `ServiceComptes(SigemasContext db)` : `Utilisateur Creer(string identifiant, string nomComplet, Profil profil, string motDePasse, int? chefEquipeId = null)` ; `void Affecter(int utilisateurId, string codeEpn)` ; `void Desaffecter(int utilisateurId, string codeEpn)` ; `void Desactiver(int utilisateurId)` ; `void ChangerMotDePasse(int utilisateurId, string nouveau)` ; `Session Connecter(string identifiant, string motDePasse, string poste)` ; `IReadOnlyList<LigneRevueAcces> RevueDesAcces()` avec `record LigneRevueAcces(string Identifiant, string NomComplet, Profil Profil, bool Actif, string? ChefEquipe, IReadOnlyList<string> Epn)`
  - Connexion refusée (identifiant inconnu, mot de passe faux, compte désactivé) → même message `ErreurMetier("Identifiant ou mot de passe incorrect.")`
  - `Session` est défini en Task 2 ; en Task 1, `Connecter` renvoie `new Session(utilisateur.Id, utilisateur.Identifiant, utilisateur.Profil, poste, codesEpnAffectes, idsMembresEquipe)` — Task 2 lui ajoute ses méthodes

- [ ] **Step 1 : Écrire les tests qui échouent**

```csharp
[Fact] public void Hacher_PuisVerifier() { var h = MotDePasse.Hacher("Budget2027!"); Assert.True(MotDePasse.Verifier("Budget2027!", h)); Assert.False(MotDePasse.Verifier("budget2027!", h)); Assert.StartsWith("pbkdf2-sha256$600000$", h); }
[Fact] public void Hacher_DeuxFois_SelsDifferents();          // Hacher(x) != Hacher(x)
[Fact] public void Hacher_TropCourt_Refuse();                 // "abc" → ErreurMetier, message exact ci-dessus
[Fact] public void Creer_IdentifiantEnDouble_Refuse();        // "KONAN" puis "konan" → ErreurMetier("L'identifiant konan existe déjà.")
[Fact] public void Connecter_BonMotDePasse_SessionAvecEpnAffectes();   // affecté INPHB et ENSEA → Session.Epn == {INPHB, ENSEA}
[Fact] public void Connecter_MauvaisMotDePasse_Refuse();
[Fact] public void Connecter_CompteDesactive_Refuse();
[Fact] public void Desactiver_GardeLeCompte();               // toujours en base, Actif == false
[Fact] public void RevueDesAcces_ListeProfilsEtEpn();
```

- [ ] **Step 2 : Lancer** `dotnet test SIGEMAS.slnx --filter "FullyQualifiedName~MotDePasse|FullyQualifiedName~ComptesTests"` → échec de compilation.
- [ ] **Step 3 : Implémenter** les types, le service et la migration `Utilisateurs`.
- [ ] **Step 4 : Lancer** la même commande → PASS ; puis `dotnet test SIGEMAS.slnx` → PASS.
- [ ] **Step 5 : Commit** `git add -A && git commit -m "feat(securite): comptes utilisateurs, mots de passe et connexion"`

---

### Task 2 : Session et droits sur toutes les écritures

**Files:**
- Create: `src/Sigemas.Donnees/Securite/Session.cs`
- Modify: `src/Sigemas.Donnees/SigemasContext.cs` (propriété `Session`), `src/Sigemas.Donnees/Services/ServiceCampagne.cs`, `src/Sigemas.Donnees/Services/ServiceMouvements.cs`, `tests/Sigemas.Donnees.Tests/BaseDeTest.cs`
- Test: `tests/Sigemas.Donnees.Tests/DroitsTests.cs`

**Interfaces:**
- Consumes: `Profil`, `ServiceComptes.Connecter` (Task 1).
- Produces :
  - `sealed record Session(int UtilisateurId, string Identifiant, Profil Profil, string Poste, IReadOnlySet<string> Epn, IReadOnlySet<int> MembresEquipe)` ; `Epn` = codes EPN affectés à l'utilisateur et, pour un chef d'équipe, à ses membres
  - méthodes de `Session` : `bool PeutSaisir(string codeEpn)` (Administrateur : toujours ; sinon `Epn.Contains`) ; `bool PeutValider(string codeEpn)` (ChefEquipe avec `Epn.Contains`, ou Administrateur) ; `bool PeutAdministrer` (Administrateur)
  - `sealed class AccesRefuse(string message) : ErreurMetier(message)`
  - `SigemasContext.Session { get; set; }` (nullable)
  - Règles appliquées dans les services, avant toute écriture :
    - `ServiceCampagne.Ouvrir`, `Cloturer`, modification des paramètres → `PeutAdministrer`, sinon `AccesRefuse("Action réservée à l'administrateur.")`
    - `ServiceMouvements.Ajouter`, `JoindrePiece`, `Valider`, `Annuler` (Task 4) → `PeutSaisir(epn.Code)`, sinon `AccesRefuse($"L'EPN {code} ne vous est pas affecté.")`
    - `SigemasContext.Session == null` au moment d'un `SaveChanges` qui modifie une entité métier → `AccesRefuse("Aucune session ouverte : connectez-vous avant de modifier des données.")` (contrôlé par l'intercepteur du journal en Task 3 ; en Task 2 par un intercepteur provisoire `GardeSession` que Task 3 remplace)
    - Exception : `ChargeurNomenclature.Initialiser` et la création du premier administrateur (`ServiceComptes.CreerPremierAdministrateur(identifiant, nom, motDePasse)`, refusé s'il existe déjà un utilisateur) fonctionnent sans session
  - `BaseDeTest` : crée un administrateur `admin`, un chef `chef` et une chargée `aya` (affectée à `INPHB`, membre de l'équipe de `chef`) ; `NouveauContexte()` ouvre une session `admin` ; `NouveauContexte(string identifiant)` ouvre la session de cet utilisateur
  - `ServiceCampagne.Cloturer` sur un identifiant inconnu → `ErreurMetier($"Campagne {id} introuvable.")` ; sur une campagne déjà clôturée → retour sans erreur (mineurs différés de la relecture L1)

- [ ] **Step 1 : Écrire les tests qui échouent**

```csharp
[Fact] public void Ecriture_SansSession_Refusee();                 // contexte sans Session, Ouvrir(2027) → AccesRefuse, message exact
[Fact] public void ChargeEtude_EpnNonAffecte_Refuse();            // aya ajoute un mouvement sur ENSEA → message "L'EPN ENSEA ne vous est pas affecté."
[Fact] public void ChargeEtude_EpnAffecte_Autorise();             // aya sur INPHB
[Fact] public void ChefEquipe_EpnDeSonEquipe_PeutValider();       // chef.PeutValider("INPHB") == true, aya.PeutValider("INPHB") == false
[Fact] public void ChargeEtude_OuvrirCampagne_Refuse();           // "Action réservée à l'administrateur."
[Fact] public void PremierAdministrateur_SansSession_UneSeuleFois();
[Fact] public void Cloturer_DejaCloturee_SansErreur();
[Fact] public void Cloturer_Inconnue_ErreurMetier();
```

- [ ] **Step 2 : Lancer** `dotnet test SIGEMAS.slnx --filter FullyQualifiedName~DroitsTests` → échec.
- [ ] **Step 3 : Implémenter**, puis adapter les tests existants à `BaseDeTest` (ils tournent sous la session `admin`).
- [ ] **Step 4 : Lancer** `dotnet test SIGEMAS.slnx` → PASS.
- [ ] **Step 5 : Commit** `git add -A && git commit -m "feat(securite): session et droits par profil et par EPN"`

---

### Task 3 : Journal chaîné par empreintes

**Files:**
- Create: `src/Sigemas.Noyau/Audit/Empreinte.cs`, `src/Sigemas.Donnees/Entites/Journal.cs`, `src/Sigemas.Donnees/JournalChaine.cs`, `src/Sigemas.Donnees/Services/ServiceJournal.cs`
- Modify: `SigemasContext.cs` (remplace `GardeSession` par `JournalChaine` dans `Configurer`), migration `Journal`
- Test: `tests/Sigemas.Noyau.Tests/EmpreinteTests.cs`, `tests/Sigemas.Donnees.Tests/JournalTests.cs`

**Interfaces:**
- Consumes: `Session` (Task 2).
- Produces :
  - `static string Empreinte.Calculer(string precedente, string contenu)` = SHA-256 hex minuscule de `precedente + "\n" + contenu` (UTF-8) ; `const string Empreinte.Origine` = 64 × `'0'`
  - `enum ActionJournal { Connexion, EchecConnexion, Creation, Modification, Annulation, Validation, Reouverture, Import, Export, Cloture }`
  - `EntreeJournal { long Id, DateTime HorodatageUtc, string Utilisateur, string Poste, ActionJournal Action, string TypeObjet, string IdObjet, string? CodeEpn, string? AncienneValeur, string? NouvelleValeur, string EmpreintePrecedente, string Empreinte }` ; contenu haché = les champs de `HorodatageUtc` à `NouvelleValeur` joints par `"|"`, horodatage au format `O`
  - `JournalChaine : SaveChangesInterceptor` : pour chaque entité métier ajoutée, modifiée ou supprimée (toutes sauf `EntreeJournal`), ajoute une `EntreeJournal` (Creation / Modification / Annulation si `StatutMouvement` passe à `Annule`), avec les valeurs JSON des seules propriétés changées (ancienne et nouvelle) ; toute modification ou suppression d'une `EntreeJournal` → `ErreurMetier("Le journal ne peut être ni modifié ni supprimé.")` ; sans session → l'`AccesRefuse` de Task 2 ; empreintes chaînées dans l'ordre des `Id`
  - Table SQLite nommée `Journal` (`ToTable("Journal")`) ; écritures sans session autorisées seulement pour `ChargeurNomenclature.Initialiser` et `CreerPremierAdministrateur`, journalisées sous l'utilisateur `(installation)` et le poste `Environment.MachineName`
  - `TimeProvider` injectable : `SigemasContext.Horloge { get; set; } = TimeProvider.System`
  - `ServiceJournal(SigemasContext db)` : `void Ecrire(ActionJournal action, string typeObjet, string idObjet, string? codeEpn, string? detail)` (connexion, export, etc.) ; `ResultatVerification Verifier()` avec `record ResultatVerification(bool Integre, long? PremiereLigneEnRupture, int NombreDeLignes)` ; `IReadOnlyList<EntreeJournal> Consulter(string? codeEpn, string? utilisateur, DateTime? du, DateTime? au, ActionJournal? action)` (chef d'équipe et administrateur seulement, sinon `AccesRefuse`)
  - `ServiceComptes.Connecter` écrit `Connexion` ou `EchecConnexion` (identifiant saisi, poste)

- [ ] **Step 1 : Écrire les tests qui échouent**

```csharp
[Fact] public void Empreinte_ValeurConnue()
    => Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Empreinte.Origine + "\nabc"))), Empreinte.Calculer(Empreinte.Origine, "abc"));
[Fact] public void Journal_CreationMouvement_UneLigneAvecUtilisateurEtPoste();   // Utilisateur "aya", Poste "POSTE-DCB-07", Action Creation, TypeObjet "MouvementSaisi", CodeEpn "INPHB"
[Fact] public void Journal_Modification_AncienneEtNouvelleValeur();               // Ajustement 0 → 10 : AncienneValeur contient "\"Ajustement\":0", NouvelleValeur "\"Ajustement\":10"
[Fact] public void Journal_ModifierUneLigne_Refuse();
[Fact] public void Journal_SupprimerUneLigne_Refuse();
[Fact] public void Verifier_JournalIntact_Integre();
[Fact] public void Verifier_LigneSupprimeeEnSql_SignaleLaRupture();               // ExecuteSqlRaw("DELETE FROM Journal WHERE Id = 3") → Integre false, PremiereLigneEnRupture 4
[Fact] public void Verifier_ValeurModifieeEnSql_SignaleLaRupture();               // UPDATE NouvelleValeur de la ligne 2 → rupture 2
[Fact] public void Connexion_EchouéeEtReussie_Journalisees();
[Fact] public void Consulter_ParEpnEtPeriode();
[Fact] public void Consulter_ChargeEtude_Refuse();
```

- [ ] **Step 2 : Lancer** `dotnet test SIGEMAS.slnx --filter "FullyQualifiedName~Empreinte|FullyQualifiedName~JournalTests"` → échec.
- [ ] **Step 3 : Implémenter**, migration `Journal`.
- [ ] **Step 4 : Lancer** `dotnet test SIGEMAS.slnx` → PASS.
- [ ] **Step 5 : Commit** `git add -A && git commit -m "feat(audit): journal des actions chaîné par empreintes SHA-256"`

---

### Task 4 : Annulation des mouvements au lieu de la suppression

**Files:**
- Modify: `src/Sigemas.Donnees/Entites/Saisies.cs`, `src/Sigemas.Donnees/Services/ServiceMouvements.cs`, `src/Sigemas.Donnees/Services/ServiceFiche.cs`, migration `Annulation`
- Test: `tests/Sigemas.Donnees.Tests/AnnulationTests.cs` ; supprimer `Supprimer_RetireLeMouvementEtSaPiece` de `MouvementsTests.cs`

**Interfaces:**
- Produces :
  - `StatutMouvement { Brouillon, Valide, Annule }` ; `MouvementSaisi.MotifAnnulation : string?` ; `MouvementSaisi.CreePar : int` (UtilisateurId de la session à l'ajout ; sert à CI-14)
  - `ServiceMouvements.Annuler(int mouvementId, string motif)` : motif vide ou blanc → `ErreurMetier("Le motif d'annulation est obligatoire.")` ; déjà annulé → `ErreurMetier("Ce mouvement est déjà annulé.")` ; la pièce reste en base ; `Supprimer` est retiré
  - `ServiceFiche.Calculer` : un mouvement annulé ne compte pas dans la fiche et figure dans le détail avec son statut `Annule`

- [ ] **Step 1 : Écrire les tests qui échouent**

```csharp
[Fact] public void Annuler_AvecMotif_StatutAnnuleEtPieceConservee();
[Fact] public void Annuler_SansMotif_Refuse();            // "  " → message exact
[Fact] public void Annuler_DejaAnnule_Refuse();
[Fact] public void Fiche_MouvementAnnule_NeCompteePasMaisVisible();
[Fact] public void Annuler_Journalise();                  // une EntreeJournal Action Annulation, NouvelleValeur contient le motif
```

- [ ] **Step 2 : Lancer** `dotnet test SIGEMAS.slnx --filter FullyQualifiedName~AnnulationTests` → échec.
- [ ] **Step 3 : Implémenter**, migration `Annulation`.
- [ ] **Step 4 : Lancer** `dotnet test SIGEMAS.slnx` → PASS.
- [ ] **Step 5 : Commit** `git add -A && git commit -m "feat(saisie): annulation motivée des mouvements, plus de suppression"`

---

### Task 5 : Contrôles de saisie (CI-01, CI-03, CI-04, CI-05)

**Files:**
- Create: `src/Sigemas.Noyau/Controles/Anomalie.cs`, `src/Sigemas.Donnees/Services/ServiceControles.cs`
- Modify: `src/Sigemas.Noyau/ParametresCampagne.cs`, `src/Sigemas.Donnees/Services/ServiceMouvements.cs`
- Test: `tests/Sigemas.Donnees.Tests/ControlesSaisieTests.cs`, `tests/Sigemas.Noyau.Tests/ParametresCampagneTests.cs`

**Interfaces:**
- Produces :
  - `ParametresCampagne` : trois paramètres ajoutés en fin de record avec valeur par défaut `decimal SeuilVariation = 0.10m, decimal RatioMin = 0m, decimal RatioMax = 0.35m` ; une campagne enregistrée avant ce lot se relit avec ces valeurs
  - `enum NiveauControle { Bloquant, Alerte }` ; `sealed record Anomalie(string Code, NiveauControle Niveau, string Message, string Cle)` ; `Cle` identifie l'occurrence pour son commentaire (`"M:<mouvementId>"`, `"C:<code>:<population>"` ou `"EPN"`)
  - `ServiceControles(SigemasContext db)` : `IReadOnlyList<Anomalie> ControlerMouvements(int campagneId, int epnId)` :
    - CI-01 bloquant à l'ajout (dans `ServiceMouvements.Ajouter`, `ErreurMetier`) : un mouvement de type `GlissementCategoriel`, `Avancement`, `Retraite`, `Deces`, `MiseADisposition` ou `TransfertSolde` exige un `agentId` → `"Choisissez l'agent concerné par ce mouvement."` ; date d'effet avant le 01/01 de l'année N−5 → `"La date d'effet est antérieure au 01/01/<N−5>."` (la limite haute existe déjà dans le moteur)
    - CI-03 alerte : deux mouvements non annulés du même agent, même type, même date d'effet → `"Doublon possible : même agent, même type, même date d'effet."`, une anomalie par mouvement concerné
    - CI-04 alerte : mouvement d'entrée d'un agent qui a, dans la même campagne, une retraite ou un décès non annulé de date d'effet antérieure → `"Entrée après la sortie de l'agent (retraite ou décès)."`
    - CI-05 alerte : ratio du bulletin (`ChangementIndice`, `SituationAgent`) hors `[RatioMin, RatioMax]` → `$"Ratio d'imposition {ratio:P1} hors de la plage {min:P0} à {max:P0}."` (culture fr-FR)
  - `CI-02` (grille indiciaire) : non traité ici, la grille arrive au lot L4

- [ ] **Step 1 : Écrire les tests qui échouent**

```csharp
[Fact] public void Parametres_AnciensJson_ValeursParDefautDesSeuils();   // JSON sans les trois champs → 0.10, 0, 0.35
[Fact] public void CI01_GlissementSansAgent_Bloque();
[Fact] public void CI01_DateTropAncienne_Bloque();                    // 2020-12-31 pour l'exercice 2027 → "…antérieure au 01/01/2021."
[Fact] public void CI03_Doublon_DeuxAlertes();
[Fact] public void CI03_UnAnnule_PasDAlerte();
[Fact] public void CI04_EntreeApresRetraite_Alerte();
[Fact] public void CI05_RatioHorsPlage_Alerte();                      // ITS 200 000 / brut 500 000 = 40 % → message "Ratio d'imposition 40,0 % hors de la plage 0 % à 35 %."
[Fact] public void SaisieSaine_AucuneAnomalie();
```

- [ ] **Step 2 : Lancer** `dotnet test SIGEMAS.slnx --filter "FullyQualifiedName~ControlesSaisie|FullyQualifiedName~ParametresCampagne"` → échec.
- [ ] **Step 3 : Implémenter.**
- [ ] **Step 4 : Lancer** `dotnet test SIGEMAS.slnx` → PASS.
- [ ] **Step 5 : Commit** `git add -A && git commit -m "feat(controles): contrôles de saisie CI-01, CI-03, CI-04, CI-05"`

---

### Task 6 : Contrôles de la fiche (CI-08, CI-09, CI-11)

**Files:**
- Create: `src/Sigemas.Noyau/Controles/ControlesFiche.cs`
- Modify: `src/Sigemas.Donnees/Services/ServiceControles.cs`
- Test: `tests/Sigemas.Noyau.Tests/ControlesFicheTests.cs`

**Interfaces:**
- Consumes: `FicheBudgetaire`, `ResultatMouvement`, `ParametresCampagne.SeuilVariation`.
- Produces :
  - `static IReadOnlyList<Anomalie> ControlesFiche.Evaluer(FicheBudgetaire fiche, IEnumerable<ResultatMouvement> resultats, ParametresCampagne p)` :
    - CI-08 bloquant : pour chaque résultat, `Rappel.Total + Encours.Total == Total.Total` ; sinon `"Ventilation incohérente pour un mouvement."`, `Cle "EPN"`
    - CI-09 bloquant : chaque ligne `Projet == Actuel − Sorties + Entrees + Ajustement`, et `TotalGeneral.Projet` = somme des `Projet` des lignes ; sinon `$"Équation budgétaire fausse sur le compte {code}."`
    - CI-11 alerte par compte : `Actuel > 0` et `|Projet − Actuel| / Actuel > SeuilVariation` → `$"Projet {code} : {variation:+0.0 %;-0.0 %} par rapport au budget actuel."` (culture fr-FR), `Cle "C:<code>:<population>"` ; `Actuel == 0` et `Projet != 0` → même alerte avec le texte `"nouveau compte"` à la place du pourcentage
    - CI-11 alerte EPN : même règle sur `TotalGeneral`, `Cle "EPN"`
  - `ServiceControles.ControlerFiche(int campagneId, int epnId) : IReadOnlyList<Anomalie>` = contrôles de saisie (Task 5) + `ControlesFiche.Evaluer` sur les mouvements validés

- [ ] **Step 1 : Écrire les tests qui échouent**

```csharp
[Fact] public void CI11_VariationDe15Pourcent_Alerte();          // actuel 1 000 000, entrée 150 000 → "Projet 661100 : +15,0 % par rapport au budget actuel."
[Fact] public void CI11_VariationDe10Pourcent_PasDAlerte();      // seuil strict
[Fact] public void CI11_NouveauCompte_Alerte();
[Fact] public void CI11_TotalEpn_Alerte();
[Fact] public void CI09_FicheCoherente_AucunBlocage();
[Fact] public void CI09_LigneFausse_Bloque();                   // fiche construite à la main avec une LigneFiche dont TotalGeneral est faux
```

- [ ] **Step 2 : Lancer** `dotnet test SIGEMAS.slnx --filter FullyQualifiedName~ControlesFiche` → échec.
- [ ] **Step 3 : Implémenter.**
- [ ] **Step 4 : Lancer** `dotnet test SIGEMAS.slnx` → PASS.
- [ ] **Step 5 : Commit** `git add -A && git commit -m "feat(controles): contrôles de la fiche CI-08, CI-09, CI-11"`

---

### Task 7 : Validation, versions, réouverture et paramètres datés (CI-13, CI-14, CI-15)

**Files:**
- Create: `src/Sigemas.Donnees/Entites/Validation.cs`, `src/Sigemas.Donnees/GardeFicheValidee.cs`, `src/Sigemas.Donnees/Services/ServiceValidation.cs`
- Modify: `SigemasContext.cs`, `ServiceCampagne.cs` (modification des paramètres), migration `Validation`
- Test: `tests/Sigemas.Donnees.Tests/ValidationFicheTests.cs`

**Interfaces:**
- Consumes: `ServiceControles.ControlerFiche`, `ServiceFiche.Calculer`, `Session.PeutValider`, `MouvementSaisi.CreePar`.
- Produces :
  - `enum StatutFiche { Validee, Rouverte, ARevoir }`
  - `VersionFiche : IAppartientACampagne { Id, CampagneId, EpnId, int Numero (1, 2, … par EPN), StatutFiche Statut, int ValideePar, DateTime ValideeLe, string ParametresJson, string FicheJson, string? MotifReouverture }` ; `FicheJson` = lignes de la fiche (code, population, voté, actuel, exécution, sorties, entrées, ajustement, projet, demande) ; `ParametresJson` = paramètres de la campagne au moment de la validation
  - `CommentaireAlerte : IAppartientACampagne { Id, CampagneId, EpnId, string Code, string Cle, string Texte, int Auteur, DateTime Le }`, unique `(CampagneId, EpnId, Code, Cle)`
  - `ServiceValidation(SigemasContext db)` :
    - `void Commenter(int campagneId, int epnId, string code, string cle, string texte)` (texte obligatoire)
    - `VersionFiche Valider(int campagneId, int epnId)` : `PeutValider` sinon `AccesRefuse` ; CI-13 : refus si une anomalie bloquante, une alerte sans commentaire, ou un mouvement `Brouillon` → `ErreurMetier` qui liste les causes, une par ligne ; CI-14 : refus si la session a créé un mouvement non annulé de l'EPN → `"Vous avez saisi des mouvements de cet EPN : la validation revient à une autre personne."` ; écrit `Validation` au journal
    - `void Rouvrir(int campagneId, int epnId, string motif)` : chef d'équipe ou administrateur ; motif obligatoire ; dernière version → `Rouverte` ; écrit `Reouverture` au journal
    - `VersionFiche? DerniereVersion(int campagneId, int epnId)`
  - `GardeFicheValidee : SaveChangesInterceptor` : ajout, modification ou annulation d'un `MouvementSaisi`, `LigneBudgetSaisie` ou `PieceJustificative` d'un EPN dont la dernière version est `Validee` → `ErreurMetier("La fiche de cet EPN est validée : demandez sa réouverture avant de la modifier.")`
  - `ServiceCampagne.ModifierParametres(int campagneId, ParametresCampagne nouveaux)` : administrateur ; CI-15 : toutes les dernières versions `Validee` de la campagne passent `ARevoir` ; renvoie la liste des codes EPN concernés ; journalisé

- [ ] **Step 1 : Écrire les tests qui échouent**

```csharp
[Fact] public void Valider_FicheSaine_Version1();                       // saisie par aya, validée par chef → Numero 1, Statut Validee, ParametresJson contient "233.456"
[Fact] public void Valider_ParLeSaisisseur_Refuse();                     // CI-14
[Fact] public void Valider_AvecBrouillon_Refuse();                       // CI-13, message contient "sans pièce justificative"
[Fact] public void Valider_AlerteSansCommentaire_Refuse_PuisOkApresCommentaire();
[Fact] public void Valider_ChargeEtude_Refuse();
[Fact] public void FicheValidee_AjoutMouvement_Refuse();
[Fact] public void FicheValidee_ModificationBudget_Refuse();
[Fact] public void Rouvrir_SansMotif_Refuse();
[Fact] public void Rouvrir_PuisRevalider_Version2();
[Fact] public void ModificationParametres_FichesValideesARevoir();       // version 1 passe ARevoir, son ParametresJson garde 233.456 ; liste renvoyée == ["INPHB"]
```

- [ ] **Step 2 : Lancer** `dotnet test SIGEMAS.slnx --filter FullyQualifiedName~ValidationFicheTests` → échec.
- [ ] **Step 3 : Implémenter**, migration `Validation`.
- [ ] **Step 4 : Lancer** `dotnet test SIGEMAS.slnx` → PASS, puis pousser et vérifier la CI GitHub.
- [ ] **Step 5 : Commit** `git add -A && git commit -m "feat(validation): versions de fiche, réouverture motivée, CI-13 à CI-15"`

---

## Points ouverts et choix de ce plan

| Point | Choix appliqué |
| --- | --- |
| Qui valide les fiches (§8) | Le chef d'équipe ; CI-14 bloquant |
| Seuils CI-05 et CI-11 (§8) | 10 % et ratio de 0 à 35 %, modifiables par campagne |
| Profil contrôle en lecture seule (§8) | Pas dans ce plan ; facile à ajouter comme 4e profil sans droit d'écriture |
| Journal non effaçable sur un fichier local (ADR-002) | Impossible d'empêcher une suppression hors application ; la chaîne d'empreintes la rend visible |
| Paquets d'échange EPN (ADR-002) | Lot L5 ; le journal et les versions de ce plan seront inclus dans le paquet |
