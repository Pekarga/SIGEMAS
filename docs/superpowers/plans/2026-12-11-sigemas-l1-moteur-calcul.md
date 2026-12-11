# SIGEMAS L1 moteur de calcul et données du socle (L0) — plan d'implémentation

> **Mise à jour du 11/12/2026 :** ABDEL a choisi une base locale sur chaque poste, sans serveur. La base est donc SQLite (un fichier par installation) ; les mentions de SQL Server ci-dessous sont remplacées par SQLite dans le code. Le plan est réalisé.

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Construire le moteur qui transforme les mouvements saisis d'un EPN en fiche budgétaire par compte (RG-01 à RG-11), avec sa base de données, sans interface graphique.

**Architecture:** Deux bibliothèques .NET. `Sigemas.Noyau` est pur (aucune dépendance) : types du domaine, calcul de chaque mouvement en ventilation par compte, consolidation en fiche EPN. `Sigemas.Donnees` persiste référentiels, campagnes, agents, mouvements et budgets avec EF Core, et expose les services qui chargent les données, appellent le noyau et appliquent les règles de validation et de clôture. L'interface WPF, les imports et les exports viendront dans les lots suivants et consommeront ces deux bibliothèques.

**Tech Stack:** .NET 10 (LTS), C#, EF Core 10 avec SQLite (base locale sur chaque poste ; en mémoire pour les tests), xUnit, GitHub Actions (ubuntu-latest).

**Spec:** `docs/specs/2026-12-11-cahier-des-charges.md` (copie du Claude Doc https://claude.ai/artifact/Nmw4cPnTxpQMt1AMvJbwkZ). Architecture : ADR « SIGEMAS : architecture technique » https://claude.ai/artifact/Udcink7tvMFxPtg1tK7Dva (ADR-001 .NET 10 + WPF, ADR-002 SQL Server Express + EF Core).

## Place de ce plan dans les lots de l'ADR

Le cahier des charges couvre plusieurs sous-systèmes ; l'ADR les découpe en lots L0 à L6, chacun avec son propre plan.

| Lot ADR | Ce plan couvre | Reste pour un plan suivant |
| --- | --- | --- |
| L0 Socle | Solution, base, référentiels (sections, programmes, EPN, nomenclature), paramètres de campagne, ouverture et clôture de campagne | Connexion, profils, journal par déclencheurs SQL, grilles indiciaires |
| **L1 Moteur de calcul** | **Tout** : RG-01 à RG-08, durées, rappel et encours, ventilation par compte, fiche EPN en données | Test de non-régression sur l'EPN pilote quand ses classeurs remplis seront fournis |
| L2 Saisie | Stockage des agents et mouvements, pièce justificative obligatoire (RG-09) | Écrans WPF, verrou d'édition par EPN, validation des fiches |
| L3 à L6 | Rien | Fiche Excel/PDF, imports, synthèses, courrier, historique |

Hors de ce plan aussi : recrutements de contractuels (les taux CNPS ne figurent pas dans le cahier des charges), historique d'exécution sur 5 ans et ressources propres de la fiche.

## Global Constraints

- Cible : `net10.0` pour toutes les bibliothèques et tests de ce lot (le projet WPF du lot 2 sera `net10.0-windows`).
- `Nullable` activé, `TreatWarningsAsErrors` à `true`, dans `Directory.Build.props`.
- Identifiants du code en français sans accents (`Campagne`, `Mouvement`, `Ventilation`) ; messages d'erreur en français.
- Montants en `decimal`, jamais `double`. Montants en FCFA arrondis à l'unité, ligne par ligne, arrondi « demi vers le haut » comme Excel (`MidpointRounding.AwayFromZero`).
- Tous les taux et valeurs viennent de `ParametresCampagne` ; seule `ParametresCampagne.Initiaux(int exerciceN1)` contient les valeurs de départ : point d'indice 233,456 ; résidence 15 % ; CGRAE patronale 16,67 % ; CGRAE salariale 8,33 % ; impôt patronal 1,2 % ; TA 0,4 % ; TFPC 1,2 %.
- Aucune ligne FDFP nulle part (RG-07).
- Exercice : N+1 = exercice projeté ; date de référence rappel = 31/12/N ; date de référence encours = 31/12/N+1.
- Un compte budgétaire est identifié par son code ET sa population (Permanent ou Contractuel) : 663300, 663500, 663990, 665800, 665910, 665950, 665960, 666100 et 669900 existent dans les deux populations.
- La nomenclature de référence est `docs/superpowers/plans/data/nomenclature.csv` (60 comptes, extraite du classeur « Entrées 2027 », avec 629134 ajouté selon RG-08).
- Base locale SQLite sur chaque poste (décision ABDEL du 11/12/2026) : migrations EF générées pour SQLite, appliquées aussi par les tests (`Database.Migrate()` sur une base en mémoire).
- Tests : `dotnet test` vert sur Linux, sans base externe.
- Données rattachées à la campagne (ADR-002) : EPN, agents, mouvements et budgets portent `CampagneId` ; sections, programmes et nomenclature sont communs.

## Review Focus

1. **Brut imposable à zéro ou absent sur le bulletin** : le ratio vaut 0 (comme `IFERROR` dans Excel), aucun plantage. Test : Task 3 `Ratio_BrutImposableNul_VautZero`.
2. **Date d'effet hors de l'année N** : effet antérieur à N → le rappel couvre tous les mois depuis l'effet (01/01/2025 → 24 mois) ; effet en N+1 → rappel 0 et encours partiel. Tests : Task 1 `EnMois_EffetDeuxAnsAvant_Vaut24`, Task 3 `Decoupage_EffetEnN1_RappelNulEncoursPartiel`.
3. **Nouvel indice inférieur ou égal à l'ancien** (saisie inversée) : refus avec message clair plutôt qu'un coût négatif silencieux. Test : Task 3 `Glissement_NouvelIndiceInferieur_Refuse`.
4. **Compte absent de la nomenclature ou mauvaise population** sur un mouvement : la consolidation échoue en nommant le compte, au lieu de perdre le montant. Test : Task 5 `Fiche_CompteInconnu_LeveCompteInconnu`.
5. **Valeur à mi-chemin (x,5)** : arrondie vers le haut comme Excel, pas à l'entier pair. Test : Task 1 `Arrondir_DemiValeur_ArrondiVersLeHaut`.

---

## Structure des fichiers

```
SIGEMAS.sln
Directory.Build.props
.github/workflows/ci.yml
src/Sigemas.Noyau/
  Montants.cs                  arrondi FCFA
  Duree.cs                     RG-03
  Comptes.cs                   Population, Categorie, CleCompte, CompteBudgetaire, ComptesReference
  ParametresCampagne.cs        M2
  Ventilation.cs               montants par compte
  Mouvements.cs                Sens, TypeMouvement, Bulletin, records de mouvement
  Calcul/DecoupageRappelEncours.cs
  Calcul/VentilationSalariale.cs   RG-02, RG-04, RG-05
  Calcul/MoteurCalcul.cs           dispatch par type de mouvement
  Consolidation/FicheBudgetaire.cs RG-01
  Consolidation/Consolidation.cs
  ErreursMetier.cs
src/Sigemas.Donnees/
  Entites/*.cs                 Section, Programme, Epn, Compte, Campagne, Agent, MouvementSaisi, LigneBudget
  SigemasContext.cs
  GardeCampagneCloturee.cs     RG-11
  Seed/nomenclature.csv        (copie de docs/superpowers/plans/data/nomenclature.csv)
  Seed/ChargeurNomenclature.cs
  Services/ServiceCampagne.cs
  Services/ServiceMouvements.cs  RG-09
  Services/ServiceFiche.cs
  Migrations/
tests/Sigemas.Noyau.Tests/
tests/Sigemas.Donnees.Tests/
```

---

### Task 1 : Solution, CI, arrondi et durée (RG-03)

**Files:**
- Create: `SIGEMAS.sln`, `Directory.Build.props`, `.gitignore` (`dotnet new gitignore`), `.github/workflows/ci.yml`
- Create: `src/Sigemas.Noyau/Sigemas.Noyau.csproj`, `src/Sigemas.Noyau/Montants.cs`, `src/Sigemas.Noyau/Duree.cs`
- Test: `tests/Sigemas.Noyau.Tests/Sigemas.Noyau.Tests.csproj`, `tests/Sigemas.Noyau.Tests/MontantsTests.cs`, `tests/Sigemas.Noyau.Tests/DureeTests.cs`

**Interfaces:**
- Produces: `static decimal Montants.Arrondir(decimal valeur)` ; `static decimal Duree.EnMois(DateOnly dateEffet, DateOnly dateFin)`

- [ ] **Step 1 : Créer la solution** avec `dotnet new sln -n SIGEMAS`, `dotnet new classlib` et `dotnet new xunit` aux chemins ci-dessus, référence du projet de tests vers `Sigemas.Noyau`. `Directory.Build.props` : `TargetFramework net10.0`, `Nullable enable`, `ImplicitUsings enable`, `TreatWarningsAsErrors true`, `LangVersion latest`. CI : `actions/setup-dotnet` en `10.0.x`, puis `dotnet test SIGEMAS.sln`, sur push et pull_request.

- [ ] **Step 2 : Écrire les tests qui échouent**

```csharp
[Theory]
[InlineData(0.5, 1)] [InlineData(2.5, 3)] [InlineData(-2.5, -3)] [InlineData(114398.1091, 114398)]
public void Arrondir_DemiValeur_ArrondiVersLeHaut(decimal v, decimal attendu)
    => Assert.Equal(attendu, Montants.Arrondir(v));

[Theory]
[InlineData("2026-07-01", "2026-12-31", "6")]
[InlineData("2026-10-16", "2026-12-31", "2.5")]
[InlineData("2026-12-31", "2026-12-31", "0")]
[InlineData("2027-02-01", "2026-12-31", "0")]      // effet après la date de fin
public void EnMois_CasDeReference(string effet, string fin, string attendu)
    => Assert.Equal(decimal.Parse(attendu, CultureInfo.InvariantCulture),
                    Duree.EnMois(DateOnly.Parse(effet), DateOnly.Parse(fin)));

[Fact] public void EnMois_FractionDeJours()
    => Assert.Equal(9m + 16m / 30m, Duree.EnMois(new(2026, 3, 15), new(2026, 12, 31)));

[Fact] public void EnMois_EffetDeuxAnsAvant_Vaut24()
    => Assert.Equal(24m, Duree.EnMois(new(2025, 1, 1), new(2026, 12, 31)));
```

- [ ] **Step 3 : Lancer** `dotnet test` → échec de compilation (`Montants`, `Duree` inexistants).

- [ ] **Step 4 : Implémenter.** `Arrondir` = `Math.Round(v, 0, MidpointRounding.AwayFromZero)`. `EnMois` reproduit la formule Excel `DATEDIF(effet; fin; "M") + (JOUR(fin) − JOUR(effet)) / 30` : mois entiers = `(a2−a1)×12 + (m2−m1)`, moins 1 si `jour(fin) < jour(effet)` ; renvoie 0 si `dateEffet > dateFin`.

- [ ] **Step 5 : Lancer** `dotnet test` → PASS (10 tests).

- [ ] **Step 6 : Commit** `git add -A && git commit -m "feat(noyau): solution, CI, arrondi FCFA et durée RG-03"`

---

### Task 2 : Comptes, paramètres de campagne et ventilation

**Files:**
- Create: `src/Sigemas.Noyau/Comptes.cs`, `src/Sigemas.Noyau/ParametresCampagne.cs`, `src/Sigemas.Noyau/Ventilation.cs`
- Test: `tests/Sigemas.Noyau.Tests/ComptesTests.cs`, `tests/Sigemas.Noyau.Tests/ParametresCampagneTests.cs`, `tests/Sigemas.Noyau.Tests/VentilationTests.cs`

**Interfaces:**
- Produces :
  - `enum Population { Permanent, Contractuel }`
  - `enum Categorie { A, B, C, D, Autre }`
  - `readonly record struct CleCompte(string Code, Population Population)` avec `static CleCompte Permanent(string code)`
  - `record CompteBudgetaire(CleCompte Cle, string Libelle, string Rubrique, int Ordre)`
  - `static class ComptesReference` : constantes `string` `ImpotPatronal = "629131"`, `TaxeApprentissage = "629132"`, `Tfpc = "629133"`, `ImpotSalarie = "629134"`, `CgraeSalarie = "648110"`, `CgraePatronal = "648120"`, `IndemniteResidence = "663300"` ; `static string Traitement(Categorie c)` → A 661100, B 661200, C 661300, D 661400, Autre 661900
  - `record ParametresCampagne(int ExerciceN1, decimal PointIndice, decimal TauxResidence, decimal TauxCgraePatronal, decimal TauxCgraeSalarie, decimal TauxImpotPatronal, decimal TauxTaxeApprentissage, decimal TauxTfpc, IReadOnlyDictionary<string, decimal> MontantsForfaitaires)` avec `DateOnly ReferenceRappel` (31/12/ExerciceN1−1), `DateOnly ReferenceEncours` (31/12/ExerciceN1), `static ParametresCampagne Initiaux(int exerciceN1)`, `ParametresCampagne PourExercice(int exerciceN1)` (copie avec nouvel exercice)
  - `sealed class Ventilation` immuable : `static Ventilation Vide`, `Ventilation Avec(CleCompte compte, decimal montant)` (cumule si le compte existe), `decimal Montant(CleCompte compte)` (0 si absent), `decimal Total`, `IReadOnlyDictionary<CleCompte, decimal> Lignes`, `static Ventilation operator +(Ventilation a, Ventilation b)`

- [ ] **Step 1 : Écrire les tests qui échouent**

```csharp
[Theory]
[InlineData(Categorie.A, "661100")] [InlineData(Categorie.B, "661200")] [InlineData(Categorie.C, "661300")]
[InlineData(Categorie.D, "661400")] [InlineData(Categorie.Autre, "661900")]
public void Traitement_ParCategorie(Categorie c, string code) => Assert.Equal(code, ComptesReference.Traitement(c));

[Fact] public void CleCompte_MemeCodePopulationsDifferentes_Distinctes()
    => Assert.NotEqual(new CleCompte("663300", Population.Permanent), new CleCompte("663300", Population.Contractuel));

[Fact] public void Initiaux_ValeursDuCahierDesCharges()
{
    var p = ParametresCampagne.Initiaux(2027);
    Assert.Equal(233.456m, p.PointIndice);
    Assert.Equal((0.15m, 0.1667m, 0.0833m, 0.012m, 0.004m, 0.012m),
        (p.TauxResidence, p.TauxCgraePatronal, p.TauxCgraeSalarie, p.TauxImpotPatronal, p.TauxTaxeApprentissage, p.TauxTfpc));
    Assert.Equal(new DateOnly(2026, 12, 31), p.ReferenceRappel);
    Assert.Equal(new DateOnly(2027, 12, 31), p.ReferenceEncours);
}

[Fact] public void PourExercice_CopieLesTaux()
{
    var p = ParametresCampagne.Initiaux(2027) with { PointIndice = 240m };
    var q = p.PourExercice(2028);
    Assert.Equal(2028, q.ExerciceN1);
    Assert.Equal(240m, q.PointIndice);
}

[Fact] public void Ventilation_CumuleEtAdditionne()
{
    var c = CleCompte.Permanent("663200");
    var v = Ventilation.Vide.Avec(c, 100m).Avec(c, 50m) + Ventilation.Vide.Avec(CleCompte.Permanent("663300"), 10m);
    Assert.Equal(150m, v.Montant(c));
    Assert.Equal(160m, v.Total);
    Assert.Equal(0m, v.Montant(CleCompte.Permanent("669900")));
}
```

- [ ] **Step 2 : Lancer** `dotnet test --filter "FullyQualifiedName~Comptes|FullyQualifiedName~Parametres|FullyQualifiedName~Ventilation"` → échec de compilation.

- [ ] **Step 3 : Implémenter** les types ci-dessus. `MontantsForfaitaires` de `Initiaux` : `{ "PrimeTenueInitiale": 125000, "PrimeTenueRenouvellement": 65000 }`. `Ventilation` s'appuie sur un `ImmutableDictionary<CleCompte, decimal>`.

- [ ] **Step 4 : Lancer** la même commande → PASS.

- [ ] **Step 5 : Commit** `git add -A && git commit -m "feat(noyau): comptes, paramètres de campagne et ventilation"`

---

### Task 3 : Glissement catégoriel et avancement (RG-02, RG-03, RG-04)

**Files:**
- Create: `src/Sigemas.Noyau/Mouvements.cs`, `src/Sigemas.Noyau/ErreursMetier.cs`, `src/Sigemas.Noyau/Calcul/DecoupageRappelEncours.cs`, `src/Sigemas.Noyau/Calcul/VentilationSalariale.cs`, `src/Sigemas.Noyau/Calcul/MoteurCalcul.cs`
- Test: `tests/Sigemas.Noyau.Tests/GlissementTests.cs`, `tests/Sigemas.Noyau.Tests/DecoupageTests.cs`

**Interfaces:**
- Consumes: Task 1 et Task 2.
- Produces :
  - `enum Sens { Entree, Sortie }`
  - `enum TypeMouvement { GlissementCategoriel, Avancement, TransfertSolde, SpecialiteMedicale, PrimeExceptionnelle, Recrutement, PrimeIndemnite, CapitalDeces, FraisObseques, Arrieres, Regularisation, Retraite, Deces, MiseADisposition, AvantageHorsBulletin, MesurePonctuelleN }` (libellé pour les états ; le calcul dépend du record, pas de ce type)
  - `record Bulletin(decimal SoldeBase, decimal Its, decimal BrutImposable)` avec `decimal Ratio` (= Its ÷ BrutImposable, 0 si BrutImposable ≤ 0)
  - `abstract record Mouvement(TypeMouvement Type, Sens Sens, DateOnly DateEffet)`
  - `record ChangementIndice(TypeMouvement Type, Sens Sens, DateOnly DateEffet, Categorie Categorie, int AncienIndice, int NouvelIndice, Bulletin Bulletin) : Mouvement`
  - `record ResultatMouvement(Mouvement Mouvement, Ventilation Rappel, Ventilation Encours)` avec `Ventilation Total => Rappel + Encours`
  - `class ErreurMetier(string message) : Exception` ; `class CompteInconnu(CleCompte compte) : ErreurMetier`
  - `static (decimal MoisRappel, decimal MoisEncours) DecoupageRappelEncours.Calculer(DateOnly dateEffet, ParametresCampagne p)` : rappel = `Duree.EnMois(dateEffet, p.ReferenceRappel)` ; encours = 12 si `dateEffet <= p.ReferenceRappel`, sinon `Duree.EnMois(dateEffet, p.ReferenceEncours)`
  - `static Ventilation VentilationSalariale.Ventiler(decimal baseG, decimal ratio, Categorie categorie, ParametresCampagne p)` : RG-04 à partir de G (I = G × TauxResidence, K = G + I), 8 lignes arrondies une à une, toutes en population Permanent
  - `static ResultatMouvement MoteurCalcul.Calculer(Mouvement m, ParametresCampagne p)` ; pour `ChangementIndice` : G = (NouvelIndice − AncienIndice) × PointIndice × mois, ventilé séparément pour le rappel et l'encours

- [ ] **Step 1 : Écrire les tests qui échouent**

Exemple de référence (valeurs calculées avec la formule du classeur « Calcul glissement 2027 ») : catégorie A, indice 1000 → 1100, ITS 50 000, brut imposable 500 000 (ratio 0,1), exercice 2027.

```csharp
static readonly ParametresCampagne P = ParametresCampagne.Initiaux(2027);
static ChangementIndice Glissement(DateOnly effet) => new(TypeMouvement.GlissementCategoriel, Sens.Entree, effet,
    Categorie.A, 1000, 1100, new Bulletin(0m, 50_000m, 500_000m));
static decimal M(Ventilation v, string code) => v.Montant(CleCompte.Permanent(code));

[Fact] public void Ventiler_SixMois_ValeursDeReference()
{
    var v = VentilationSalariale.Ventiler(100 * 233.456m * 6, 0.1m, Categorie.A, P);
    Assert.Equal(114_398m, M(v, "661100")); Assert.Equal(18_910m, M(v, "663300"));
    Assert.Equal(23_350m, M(v, "648120")); Assert.Equal(11_668m, M(v, "648110"));
    Assert.Equal(1_933m, M(v, "629131")); Assert.Equal(644m, M(v, "629132"));
    Assert.Equal(1_933m, M(v, "629133")); Assert.Equal(16_108m, M(v, "629134"));
    Assert.Equal(188_944m, v.Total);
    Assert.Equal(8, v.Lignes.Count);                       // pas de FDFP (RG-07)
}

[Fact] public void Glissement_EffetJuilletN_RappelSixMoisEncoursDouze()
{
    var r = MoteurCalcul.Calculer(Glissement(new(2026, 7, 1)), P);
    Assert.Equal(188_944m, r.Rappel.Total);
    Assert.Equal(377_891m, r.Encours.Total);
    Assert.Equal(228_796m, M(r.Encours, "661100"));
}

[Fact] public void Decoupage_EffetEnN1_RappelNulEncoursPartiel()
    => Assert.Equal((0m, 9m), DecoupageRappelEncours.Calculer(new(2027, 4, 1), P));

[Fact] public void Ratio_BrutImposableNul_VautZero()
    => Assert.Equal(0m, new Bulletin(300_000m, 20_000m, 0m).Ratio);

[Fact] public void Glissement_NouvelIndiceInferieur_Refuse()
{
    var m = Glissement(new(2026, 7, 1)) with { NouvelIndice = 900 };
    var e = Assert.Throws<ErreurMetier>(() => MoteurCalcul.Calculer(m, P));
    Assert.Contains("nouvel indice", e.Message);
}
```

- [ ] **Step 2 : Lancer** `dotnet test --filter "FullyQualifiedName~Glissement|FullyQualifiedName~Decoupage"` → échec de compilation.

- [ ] **Step 3 : Implémenter** les types et fonctions listés. `ChangementIndice` avec `NouvelIndice <= AncienIndice` lève `ErreurMetier("Le nouvel indice doit être supérieur à l'ancien indice.")`. Formules de `Ventiler` (taux tirés de `p`) :

```
I = G × TauxResidence ; K = G + I
Traitement(cat) ← G × (1 − (TauxCgraeSalarie + ratio))
663300          ← I × (1 − ratio)
648120          ← G × TauxCgraePatronal
648110          ← G × TauxCgraeSalarie
629131          ← K × TauxImpotPatronal
629132          ← K × TauxTaxeApprentissage
629133          ← K × TauxTfpc
629134          ← K × ratio
```

- [ ] **Step 4 : Lancer** la même commande → PASS.

- [ ] **Step 5 : Commit** `git add -A && git commit -m "feat(noyau): glissement catégoriel RG-04 avec rappel et encours"`

---

### Task 4 : Départs, recrutements, indemnités et montants forfaitaires (RG-05, RG-06)

**Files:**
- Modify: `src/Sigemas.Noyau/Mouvements.cs`, `src/Sigemas.Noyau/Calcul/MoteurCalcul.cs`
- Test: `tests/Sigemas.Noyau.Tests/DepartsTests.cs`, `tests/Sigemas.Noyau.Tests/IndemnitesTests.cs`

**Interfaces:**
- Consumes: `VentilationSalariale.Ventiler`, `DecoupageRappelEncours.Calculer`, `Duree.EnMois` (Tasks 1 et 3).
- Produces :
  - `record IndemniteMensuelle(string CodeCompte, decimal Montant)` (compte en population Permanent)
  - `record SituationAgent(TypeMouvement Type, Sens Sens, DateOnly DateEffet, Categorie Categorie, Bulletin Bulletin, IReadOnlyList<IndemniteMensuelle> Indemnites) : Mouvement`
    - `Sens.Sortie` (retraite, décès, mise à disposition) : rappel vide ; encours = `Ventiler(SoldeBase × 12, …)` + chaque indemnité × 12 sur son compte (RG-05, départs de N sur 12 mois)
    - `Sens.Entree` (recrutement de fonctionnaire) : mêmes calculs avec les mois de `DecoupageRappelEncours` au lieu de 12
  - `enum Periodicite { Mensuelle, Trimestrielle }`
  - `record VariationIndemnite(TypeMouvement Type, Sens Sens, DateOnly DateEffet, CleCompte Compte, decimal AncienMontant, decimal NouveauMontant, Periodicite Periodicite) : Mouvement` : écart = Nouveau − Ancien ; mensuelle : rappel = écart × mois rappel, encours = écart × mois encours ; trimestrielle : rappel = écart × (mois rappel ÷ 3), encours = écart × 4 si l'effet est ≤ 31/12/N, sinon écart × (mois encours ÷ 3) ; arrondi à l'unité ; aucune charge sociale ni fiscale
  - `enum Periode { Rappel, Encours }`
  - `record MontantForfaitaire(TypeMouvement Type, Sens Sens, DateOnly DateEffet, CleCompte Compte, decimal Montant, Periode Periode) : Mouvement` : le montant tel quel, sur le compte, dans la période indiquée
  - Correspondance des mouvements du cahier des charges : glissement, avancement → `ChangementIndice` ; recrutement de fonctionnaire, transfert de solde (+ ou −), retraite, décès, mise à disposition → `SituationAgent` ; primes et indemnités par thème, spécialité médicale → `VariationIndemnite` ; capital décès, frais d'obsèques, arriérés, régularisations, prime exceptionnelle, avantages hors bulletin, mesures ponctuelles de N → `MontantForfaitaire`

- [ ] **Step 1 : Écrire les tests qui échouent**

```csharp
static readonly ParametresCampagne P = ParametresCampagne.Initiaux(2027);
static decimal M(Ventilation v, string code) => v.Montant(CleCompte.Permanent(code));

[Fact] public void Retraite_SoldeEtIndemnite_DouzeMoisEnEncours()
{
    var m = new SituationAgent(TypeMouvement.Retraite, Sens.Sortie, new(2026, 5, 10), Categorie.B,
        new Bulletin(300_000m, 30_000m, 400_000m), [new IndemniteMensuelle("663200", 50_000m)]);
    var r = MoteurCalcul.Calculer(m, P);
    Assert.Equal(0m, r.Rappel.Total);
    Assert.Equal(3_030_120m, M(r.Encours, "661200"));
    Assert.Equal(499_500m, M(r.Encours, "663300"));
    Assert.Equal(310_500m, M(r.Encours, "629134"));
    Assert.Equal(600_000m, M(r.Encours, "663200"));
    Assert.Equal(5_456_040m, r.Encours.Total);
}

[Fact] public void PrimeTrimestrielle_RappelEnTrimestresEncoursQuatre()
{
    var m = new VariationIndemnite(TypeMouvement.PrimeIndemnite, Sens.Entree, new(2026, 7, 1),
        CleCompte.Permanent("663910"), 100_000m, 150_000m, Periodicite.Trimestrielle);
    var r = MoteurCalcul.Calculer(m, P);
    Assert.Equal(100_000m, M(r.Rappel, "663910"));
    Assert.Equal(200_000m, M(r.Encours, "663910"));
    Assert.Single(r.Total.Lignes);
}

[Fact] public void IndemniteMensuelle_DemiMois()
{
    var m = new VariationIndemnite(TypeMouvement.PrimeIndemnite, Sens.Entree, new(2026, 10, 16),
        CleCompte.Permanent("663200"), 40_000m, 60_000m, Periodicite.Mensuelle);
    var r = MoteurCalcul.Calculer(m, P);
    Assert.Equal(50_000m, r.Rappel.Total);
    Assert.Equal(240_000m, r.Encours.Total);
}

[Fact] public void Forfaitaire_VaDansSaPeriode()
{
    var m = new MontantForfaitaire(TypeMouvement.CapitalDeces, Sens.Entree, new(2027, 1, 1),
        CleCompte.Permanent("665970"), 1_500_000m, Periode.Encours);
    var r = MoteurCalcul.Calculer(m, P);
    Assert.Equal(0m, r.Rappel.Total);
    Assert.Equal(1_500_000m, M(r.Encours, "665970"));
}
```

- [ ] **Step 2 : Lancer** `dotnet test --filter "FullyQualifiedName~Departs|FullyQualifiedName~Indemnites"` → échec de compilation.

- [ ] **Step 3 : Implémenter** les trois records et leurs branches dans `MoteurCalcul.Calculer` (un `switch` sur le type du record ; un record inconnu lève `ErreurMetier`).

- [ ] **Step 4 : Lancer** `dotnet test` (tout le projet Noyau) → PASS.

- [ ] **Step 5 : Commit** `git add -A && git commit -m "feat(noyau): départs, recrutements, indemnités et forfaits RG-05 RG-06"`

---

### Task 5 : Consolidation en fiche budgétaire EPN (RG-01)

**Files:**
- Create: `src/Sigemas.Noyau/Consolidation/FicheBudgetaire.cs`, `src/Sigemas.Noyau/Consolidation/Consolidation.cs`
- Test: `tests/Sigemas.Noyau.Tests/ConsolidationTests.cs`

**Interfaces:**
- Consumes: `CompteBudgetaire`, `ResultatMouvement`, `CompteInconnu`.
- Produces :
  - `record LigneBudget(decimal Vote, decimal Actuel, decimal Execution, decimal Demande, decimal Ajustement, string? Observation)` avec `static LigneBudget Vide`
  - `record LigneFiche(CompteBudgetaire Compte, decimal Vote, decimal Actuel, decimal Execution, decimal Sorties, decimal Entrees, decimal Ajustement, decimal Demande, string? Observation)` avec `decimal Projection => Actuel − Sorties + Entrees` et `decimal Projet => Projection + Ajustement`
  - `record TotalFiche(string Libelle, decimal Vote, decimal Actuel, decimal Execution, decimal Sorties, decimal Entrees, decimal Projection, decimal Ajustement, decimal Projet, decimal Demande)`
  - `record FicheBudgetaire(IReadOnlyList<LigneFiche> Lignes, IReadOnlyList<TotalFiche> SousTotaux, IReadOnlyList<TotalFiche> TotauxPopulation, TotalFiche TotalGeneral)` ; `Lignes` dans l'ordre `Ordre` de la nomenclature ; un sous-total par couple (population, rubrique), libellé `"Sous-total " + rubrique` ; un total par population (`"Total permanents"`, `"Total contractuels"`) ; `TotalGeneral` libellé `"Total général charges de personnel"`
  - `static FicheBudgetaire Consolidation.Construire(IReadOnlyList<CompteBudgetaire> nomenclature, IReadOnlyDictionary<CleCompte, LigneBudget> budgets, IEnumerable<ResultatMouvement> resultats)` : entrées et sorties = somme des `Total` (rappel + encours) selon `Mouvement.Sens` ; chaque compte de la nomenclature a sa ligne, même à zéro ; un compte d'un résultat ou d'un budget absent de la nomenclature lève `CompteInconnu`

- [ ] **Step 1 : Écrire les tests qui échouent**

```csharp
// nomenclature réduite de 3 comptes : 661100 et 663300 (Permanent, rubriques différentes), 663300 (Contractuel)
// budget 661100 : actuel 10 000 000, ajustement −50 000
// mouvements : MontantForfaitaire Entree 200 000 et MontantForfaitaire Sortie 1 000 000, tous deux sur 661100 en encours
[Fact] public void Fiche_EquationBudgetaire()
{
    var l = fiche.Lignes.Single(x => x.Compte.Cle == CleCompte.Permanent("661100"));
    Assert.Equal((200_000m, 1_000_000m), (l.Entrees, l.Sorties));
    Assert.Equal(9_200_000m, l.Projection);
    Assert.Equal(9_150_000m, l.Projet);
}
[Fact] public void Fiche_CompteSansBudgetNiMouvement_LigneAZero();
[Fact] public void Fiche_SousTotauxParPopulationEtRubrique();   // 663300 Contractuel n'entre pas dans le total permanents
[Fact] public void Fiche_TotalGeneral_EgalSommeDesLignes();
[Fact] public void Fiche_CompteInconnu_LeveCompteInconnu();      // mouvement sur 663300 Contractuel absent → message contient "663300"
```

Écrire les corps de ces tests avec des montants entiers choisis par l'implémenteur ; chaque assertion compare à une valeur littérale.

- [ ] **Step 2 : Lancer** `dotnet test --filter FullyQualifiedName~Consolidation` → échec de compilation.

- [ ] **Step 3 : Implémenter** `Consolidation.Construire` et les records.

- [ ] **Step 4 : Lancer** la même commande → PASS.

- [ ] **Step 5 : Commit** `git add -A && git commit -m "feat(noyau): consolidation en fiche budgétaire EPN RG-01"`

---

### Task 6 : Base de données, référentiels et campagnes (M1, M2, M3)

**Files:**
- Create: `src/Sigemas.Donnees/Sigemas.Donnees.csproj` (références : `Sigemas.Noyau`, `Microsoft.EntityFrameworkCore.SqlServer` 10.0.*, `Microsoft.EntityFrameworkCore.Design` 10.0.*) ; le projet de tests ajoute `Microsoft.EntityFrameworkCore.Sqlite` 10.0.*
- Create: `src/Sigemas.Donnees/Entites/{Section,Programme,Epn,Compte,Campagne,Agent,MouvementSaisi,LigneBudgetSaisie}.cs`, `src/Sigemas.Donnees/SigemasContext.cs`
- Create: `src/Sigemas.Donnees/Seed/nomenclature.csv` (copie exacte de `docs/superpowers/plans/data/nomenclature.csv`, `EmbeddedResource`), `src/Sigemas.Donnees/Seed/ChargeurNomenclature.cs`
- Create: `src/Sigemas.Donnees/Services/ServiceCampagne.cs`
- Create: `src/Sigemas.Donnees/Migrations/` (`dotnet ef migrations add Initiale`, fournisseur SQL Server) et `src/Sigemas.Donnees/FabriqueConceptionSigemas.cs` (`IDesignTimeDbContextFactory`, chaîne LocalDB `Server=(localdb)\\MSSQLLocalDB;Database=Sigemas;Trusted_Connection=True`)
- Test: `tests/Sigemas.Donnees.Tests/Sigemas.Donnees.Tests.csproj`, `tests/Sigemas.Donnees.Tests/BaseDeTest.cs`, `tests/Sigemas.Donnees.Tests/ReferentielsTests.cs`, `tests/Sigemas.Donnees.Tests/CampagneTests.cs`

**Interfaces:**
- Consumes: `ParametresCampagne`, `CompteBudgetaire`, `Population`, `Categorie`.
- Produces :
  - Entités (classes, clé `int Id` sauf indication) :
    - `Section { Code (ex. "333"), Libelle }` ; `Programme { SectionId, Code, Libelle }`
    - `Epn : IAppartientACampagne { CampagneId, Sigle, Code, Nom, TypeEpn Type (enum EPA, EPIC), SectionId, ProgrammeId?, ChargeEtude? }`, `(CampagneId, Code)` unique
    - `Compte { Code, Population, Libelle, Rubrique, Ordre }`, clé composite `(Code, Population)`, `CompteBudgetaire VersNoyau()`
    - `Campagne { ExerciceN1 (unique), StatutCampagne Statut (Ouverte, Cloturee), ParametresCampagne Parametres }` ; paramètres stockés en JSON (`MontantsForfaitaires` compris)
    - `Agent : IAppartientACampagne { CampagneId, EpnId, Matricule, Nom, Emploi, Categorie, Indice, SoldeBase, Its, BrutImposable, List<IndemniteMensuelle> Indemnites (JSON) }`, `(EpnId, Matricule)` unique
    - `MouvementSaisi`, `LigneBudgetSaisie` : déclarés ici, détaillés en Task 7
  - `interface IAppartientACampagne { int CampagneId { get; } }`
  - `SigemasContext(DbContextOptions<SigemasContext> options)` ; `static void SigemasContext.Configurer(DbContextOptionsBuilder b)` ajoute les intercepteurs du projet (Task 7) ; `static SigemasContext SigemasContext.SqlServer(string chaineConnexion)`
  - `static IReadOnlyList<CompteBudgetaire> ChargeurNomenclature.Lire()` (depuis la ressource) et `static void ChargeurNomenclature.Initialiser(SigemasContext db)` (insère si la table est vide)
  - `ServiceCampagne(SigemasContext db)` : `Campagne Ouvrir(int exerciceN1)` (paramètres copiés de la campagne précédente la plus récente via `PourExercice`, sinon `ParametresCampagne.Initiaux` ; copie aussi ses EPN et leurs agents ; refuse si l'exercice existe déjà) ; `void Cloturer(int campagneId)`
  - `BaseDeTest` (tests) : connexion SQLite `DataSource=:memory:` ouverte, options `UseSqlite` + `SigemasContext.Configurer`, `Database.EnsureCreated()`, nomenclature initialisée

- [ ] **Step 1 : Écrire les tests qui échouent**

```csharp
[Fact] public void Nomenclature_SoixanteComptes_Avec629134SansFdfp()
{
    var n = ChargeurNomenclature.Lire();
    Assert.Equal(60, n.Count);
    Assert.Contains(n, c => c.Cle == CleCompte.Permanent("629134"));
    Assert.DoesNotContain(n, c => c.Libelle.Contains("FDFP"));
    Assert.Contains(n, c => c.Cle == new CleCompte("663300", Population.Contractuel));
}

[Fact] public void Ouvrir_PremiereCampagne_ParametresInitiaux();      // PointIndice == 233.456m
[Fact] public void Ouvrir_CampagneSuivante_CopieLesParametres();      // 2027 PointIndice 240 → 2028 PointIndice 240, Statut Ouverte
[Fact] public void Ouvrir_CampagneSuivante_CopieEpnEtAgents();       // 1 EPN + 2 agents en 2027 → mêmes codes et matricules en 2028, nouveaux Id
[Fact] public void Ouvrir_ExerciceExistant_Refuse();                  // ErreurMetier
[Fact] public void Agent_MatriculeEnDoubleDansLeMemeEpn_Refuse();    // DbUpdateException
[Fact] public void Agent_IndemnitesConserveesApresRelecture();
```

- [ ] **Step 2 : Lancer** `dotnet test tests/Sigemas.Donnees.Tests` → échec de compilation.

- [ ] **Step 3 : Implémenter** entités, configuration EF (`OnModelCreating`, précision `decimal(18,3)` pour les montants, `decimal(18,6)` pour les taux), chargeur, service, puis générer la migration `Initiale` (SQL Server ; la génération ne demande pas de serveur).

- [ ] **Step 4 : Lancer** `dotnet test` (solution) → PASS.

- [ ] **Step 5 : Commit** `git add -A && git commit -m "feat(donnees): base, référentiels, agents et campagnes"`

---

### Task 7 : Mouvements, budgets, pièce justificative et clôture (RG-09, RG-11)

**Files:**
- Modify: `src/Sigemas.Donnees/Entites/MouvementSaisi.cs`, `src/Sigemas.Donnees/Entites/LigneBudgetSaisie.cs`, `src/Sigemas.Donnees/SigemasContext.cs`
- Create: `src/Sigemas.Donnees/GardeCampagneCloturee.cs`, `src/Sigemas.Donnees/Services/ServiceMouvements.cs`
- Create: `src/Sigemas.Donnees/Entites/PieceJustificative.cs`, migration `MouvementsEtBudgets`
- Test: `tests/Sigemas.Donnees.Tests/MouvementsTests.cs`, `tests/Sigemas.Donnees.Tests/ClotureTests.cs`

**Interfaces:**
- Consumes: `Mouvement` et ses records (Tasks 3, 4), `ServiceCampagne`, `IAppartientACampagne`.
- Produces :
  - `MouvementSaisi : IAppartientACampagne { CampagneId, EpnId, AgentId?, TypeMouvement Type, Sens Sens, StatutMouvement Statut (Brouillon, Valide), PieceJustificative? Piece, string DonneesJson, DateTime CreeLe }`
  - `PieceJustificative { MouvementId, string NomFichier, byte[] Contenu }` : le fichier est stocké dans la base (ADR-002) ; `Mouvement VersNoyau()` désérialise `DonneesJson` (System.Text.Json polymorphe, discriminant `"$genre"` : `ChangementIndice`, `SituationAgent`, `VariationIndemnite`, `MontantForfaitaire`)
  - `LigneBudgetSaisie : IAppartientACampagne { CampagneId, EpnId, Code, Population, Vote, Actuel, Execution, Demande, Ajustement, Observation? }`, unique `(CampagneId, EpnId, Code, Population)`, `LigneBudget VersNoyau()`
  - `GardeCampagneCloturee : SaveChangesInterceptor` : avant enregistrement, toute entité `IAppartientACampagne` ajoutée, modifiée ou supprimée dont la campagne est `Cloturee`, ou toute `Campagne` déjà clôturée en base qui est modifiée, lève `ErreurMetier("La campagne {ExerciceN1} est clôturée : modification impossible.")` ; ajouté par `SigemasContext.Configurer`
  - `ServiceMouvements(SigemasContext db)` : `MouvementSaisi Ajouter(int campagneId, int epnId, int? agentId, Mouvement m)` (statut Brouillon ; calcule une fois `MoteurCalcul.Calculer` pour rejeter tout de suite une saisie invalide) ; `void JoindrePiece(int mouvementId, string nomFichier, byte[] contenu)` (contenu vide → `ErreurMetier`) ; `void Valider(int mouvementId)` (RG-09 : sans pièce → `ErreurMetier("Pièce justificative obligatoire pour valider le mouvement.")`) ; `void Supprimer(int mouvementId)`

- [ ] **Step 1 : Écrire les tests qui échouent**

```csharp
[Fact] public void Ajouter_PuisRelire_MemeMouvement();                 // VersNoyau() == record d'origine (égalité de records)
[Fact] public void Ajouter_SaisieInvalide_Refuse();                     // glissement 1100 → 900 : ErreurMetier, rien en base
[Fact] public void Valider_SansPiece_Refuse()
{
    var id = service.Ajouter(campagne.Id, epn.Id, null, glissement).Id;
    var e = Assert.Throws<ErreurMetier>(() => service.Valider(id));
    Assert.Equal("Pièce justificative obligatoire pour valider le mouvement.", e.Message);
}
[Fact] public void Valider_AvecPiece_StatutValide();
[Fact] public void CampagneCloturee_AjoutMouvement_Refuse();
[Fact] public void CampagneCloturee_ModificationBudget_Refuse();
[Fact] public void CampagneCloturee_ModificationParametres_Refuse();
[Fact] public void CampagneCloturee_ModificationAgent_Refuse();
[Fact] public void CampagneCloturee_LectureAutorisee();
```

- [ ] **Step 2 : Lancer** `dotnet test --filter "FullyQualifiedName~Mouvements|FullyQualifiedName~Cloture"` → échec.

- [ ] **Step 3 : Implémenter** entités, intercepteur, service, migration `MouvementsEtBudgets`.

- [ ] **Step 4 : Lancer** `dotnet test` (solution) → PASS.

- [ ] **Step 5 : Commit** `git add -A && git commit -m "feat(donnees): mouvements, budgets, pièce obligatoire et campagne clôturée"`

---

### Task 8 : Calcul de la fiche d'un EPN de bout en bout (M7, M8)

**Files:**
- Create: `src/Sigemas.Donnees/Services/ServiceFiche.cs`
- Test: `tests/Sigemas.Donnees.Tests/FicheTests.cs`

**Interfaces:**
- Consumes: `Consolidation.Construire`, `MoteurCalcul.Calculer`, `ChargeurNomenclature`, entités de Tasks 6 et 7.
- Produces :
  - `record DetailMouvement(int MouvementId, string? NomAgent, string? Matricule, TypeMouvement Type, Sens Sens, StatutMouvement Statut, decimal Rappel, decimal Encours, decimal Total)`
  - `record ResultatFiche(FicheBudgetaire Fiche, IReadOnlyList<DetailMouvement> Mouvements)`
  - `ServiceFiche(SigemasContext db)` : `ResultatFiche Calculer(int campagneId, int epnId)` — charge nomenclature, lignes de budget, tous les mouvements (brouillons compris) et paramètres de la campagne, calcule chaque mouvement, consolide. Lecture sans suivi (`AsNoTracking`), donc possible sur une campagne clôturée.

- [ ] **Step 1 : Écrire les tests qui échouent**

```csharp
[Fact] public void Calculer_GlissementEtRetraite_FicheCoherente()
{
    // budget 661100 actuel 10 000 000 ; glissement Task 3 (effet 2026-07-01) ; retraite Task 4 (catégorie B)
    var r = service.Calculer(campagne.Id, epn.Id);
    var l = r.Fiche.Lignes.Single(x => x.Compte.Cle == CleCompte.Permanent("661100"));
    Assert.Equal(114_398m + 228_796m, l.Entrees);
    Assert.Equal(10_000_000m + 343_194m, l.Projection);
    Assert.Equal(3_030_120m, r.Fiche.Lignes.Single(x => x.Compte.Cle == CleCompte.Permanent("661200")).Sorties);
    Assert.Equal(2, r.Mouvements.Count);
    Assert.Equal(566_835m, r.Mouvements.Single(m => m.Type == TypeMouvement.GlissementCategoriel).Total);
}

[Fact] public void Calculer_AutreEpn_NonCompte();                 // un mouvement d'un autre EPN n'apparaît pas
[Fact] public void Calculer_CampagneCloturee_Possible();
[Fact] public void Calculer_500Mouvements_MoinsDUneSeconde();    // Stopwatch, deuxième appel < 1 000 ms (§6 Performance)
```

- [ ] **Step 2 : Lancer** `dotnet test --filter FullyQualifiedName~FicheTests` → échec.

- [ ] **Step 3 : Implémenter** `ServiceFiche`.

- [ ] **Step 4 : Lancer** `dotnet test` (solution) → PASS, puis pousser et vérifier que la CI GitHub Actions passe.

- [ ] **Step 5 : Commit** `git add -A && git commit -m "feat(donnees): calcul de la fiche EPN de bout en bout"`

---

## Points ouverts du cahier des charges et choix de ce plan

| Point | Choix appliqué dans ce plan |
| --- | --- |
| Retraites et décès de N+1 (§7) | Seuls les départs de N, 12 mois d'encours (`SituationAgent` en sortie) |
| FDFP (§7) | Aucune ligne ; le classeur calcule 1,6 % mais ne l'ajoute pas au total |
| Encours d'un mouvement dont l'effet tombe en N+1 | Durée de l'effet au 31/12/N+1 (le cahier ne le précise pas) |
| Montants figés à la clôture (ADR-002) | Pas dans ce plan : la fiche est recalculée à la demande ; l'enregistrement des montants vient avec L6 |
| Contrôle au franc près contre l'EPN pilote (ADR, L1) | Les valeurs de référence des tests reproduisent les formules des classeurs ; les classeurs fournis sont vides, le test sur l'EPN pilote s'ajoutera quand ses données seront disponibles |
