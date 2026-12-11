using Sigemas.Noyau;
using Sigemas.Noyau.Controles;
using Sigemas.Noyau.Fiches;

namespace Sigemas.Etats.Tests;

public class ConstructeurEtatFicheTests
{
    private static readonly CompteBudgetaire Impot = new(CleCompte.Permanent("629131"), "Impôts sur salaires part patronale", "Taxes et impôts directs", 10);
    private static readonly CompteBudgetaire Cgrae = new(CleCompte.Permanent("648120"), "Pensions CGRAE / Part Employeur", "Pensions de retraites des fonctionnaires et autres agents de l'Etat", 70);
    private static readonly CompteBudgetaire CatA = new(CleCompte.Permanent("661100"), "Fonctionnaires de catégorie A", "Traitement et salaires en espèces", 150);
    private static readonly CompteBudgetaire Interessement = new(CleCompte.Permanent("665950"), "Primes d'intéressement", "Avantages en nature au personnel", 400);
    private static readonly CompteBudgetaire Contrat = new(new CleCompte("662110", Population.Contractuel), "Salaires du personnel sous contrat", "Salaires et appointements du personnel sous contrat", 500);
    private static readonly CompteBudgetaire PerfContrat = new(new CleCompte("665960", Population.Contractuel), "Indemnités de performance", "Avantages en nature au personnel", 600);
    private static readonly IReadOnlyList<CompteBudgetaire> Nomenclature = [Impot, Cgrae, CatA, Interessement, Contrat, PerfContrat];

    internal static readonly EnTete Entete = new("333 Ministère de l'Enseignement supérieur", "INPHB", "INP-HB", "Institut national polytechnique", "22080 Enseignement", "EPA", 2027);
    internal static readonly Identification Provisoire = new(new DateTime(2026, 12, 11, 19, 30, 0), "aya", "Non validée", null, true);

    private static ResultatMouvement Resultat(TypeMouvement type, Sens sens, decimal rappel, decimal encours, CompteBudgetaire compte)
        => new(new ChangementIndice(type, sens, new(2026, 7, 1), Categorie.A, 100, 200, new Bulletin(1, 0, 1)),
            Ventilation.Vide.Avec(compte.Cle, rappel), Ventilation.Vide.Avec(compte.Cle, encours));

    internal static EtatFiche Exemple(Identification? id = null, IReadOnlyList<Anomalie>? anomalies = null)
    {
        var budgets = new Dictionary<CleCompte, LigneBudget>
        {
            [Impot.Cle] = new(1_000m, 1_200m, 500m, 1_300m, 0m, null),
            [Cgrae.Cle] = new(2_000m, 2_000m, 900m, 2_100m, 0m, null),
            [CatA.Cle] = new(10_000m, 11_000m, 5_000m, 12_000m, -300m, "Départs non remplacés"),
            [Interessement.Cle] = new(0m, 400m, 0m, 0m, 100m, null),
            [Contrat.Cle] = new(3_000m, 3_000m, 1_400m, 3_000m, 0m, null),
            [PerfContrat.Cle] = new(0m, 50m, 0m, 0m, 0m, null),
        };
        List<ResultatMouvement> resultats =
        [
            Resultat(TypeMouvement.GlissementCategoriel, Sens.Entree, 200m, 600m, CatA),
            Resultat(TypeMouvement.TransfertSolde, Sens.Entree, 0m, 1_000m, CatA),
            Resultat(TypeMouvement.Retraite, Sens.Sortie, 0m, 700m, CatA),
            Resultat(TypeMouvement.MesurePonctuelleN, Sens.Sortie, 0m, 50m, Contrat),
        ];
        var fiche = Consolidation.Construire(Nomenclature, budgets, resultats);
        return ConstructeurEtatFiche.Construire(Entete, fiche, resultats,
            [new ExecutionAnneeEtat(2021, 3_039_540_585m, 3_028_855_130m)], "Transfert de 12 agents", "Projet conforme",
            anomalies ?? [new Anomalie("CI-05", NiveauControle.Alerte, "Variation de 12 % sur 661100", "C:661100:Permanent")],
            new Dictionary<(string, string), string> { [("CI-05", "C:661100:Permanent")] = "Recrutements autorisés" },
            id ?? Provisoire);
    }

    [Fact]
    public void Construire_GroupesEtTotaux_CommeLeModele()
    {
        var e = Exemple();
        Assert.Equal(
        [
            "G:Charges fiscales et sociales",
            "C:629131", "S:Sous-total Taxes et impôts directs",
            "C:648120", "S:Sous-total Pensions de retraites des fonctionnaires et autres agents de l'Etat",
            "G:Salaires et accessoires du personnel permanent",
            "C:661100", "S:Sous-total Traitement et salaires en espèces",
            "C:665950", "S:Sous-total Avantages en nature au personnel",
            "G:Salaires et accessoires du personnel sous contrat",
            "C:662110", "S:Sous-total Salaires et appointements du personnel sous contrat",
            "C:665960", "S:Sous-total Avantages en nature au personnel",
            "T:Total général charges de personnel",
        ], e.Lignes.Select(l => l.Genre switch
        {
            GenreLigne.Compte => "C:" + l.Code,
            GenreLigne.SousTotal => "S:" + l.Libelle,
            GenreLigne.Groupe => "G:" + l.Libelle,
            _ => "T:" + l.Libelle,
        }));
        var fiscal = e.Lignes.Single(l => l.Libelle == "Charges fiscales et sociales");
        Assert.Equal((3_200m, 3_000m), (fiscal.Actuel, fiscal.Vote));
        var total = e.Lignes.Last();
        Assert.Equal((17_650m, 1_800m, 750m, 18_700m, -200m, 18_500m), (total.Actuel, total.Entrees, total.Sorties, total.Projection, total.Ajustement, total.Projet));
        var cat = e.Lignes.Single(l => l.Code == "661100");
        Assert.Equal((11_000m - 700m + 1_800m, "Départs non remplacés"), (cat.Projection, cat.Observation));
    }

    [Fact]
    public void Construire_SyntheseEntreesSorties_ParNatureEtPeriode()
    {
        var e = Exemple();
        Assert.Equal([("Glissements catégoriels", 600m), ("Transferts de solde", 1_000m)], e.EntreesEncours.Select(p => (p.Libelle, p.Montant)));
        Assert.Equal([("Glissements catégoriels", 200m)], e.EntreesRappels.Select(p => (p.Libelle, p.Montant)));
        Assert.Equal([("Mesures ponctuelles de l'exercice en cours", 50m)], e.SortiesPonctuelles.Select(p => (p.Libelle, p.Montant)));
        Assert.Equal([("Retraites", 700m)], e.SortiesExercice.Select(p => (p.Libelle, p.Montant)));
    }

    [Fact]
    public void Construire_RessourcesPropres_665950Et665960()
    {
        var e = Exemple();
        Assert.Equal([("Primes d'intéressement", 500m), ("Indemnités de performance", 50m)], e.RessourcesPropres.Select(p => (p.Libelle, p.Montant)));
    }

    [Fact]
    public void Construire_Ajustements_HausseEtBaisse()
    {
        var e = Exemple();
        Assert.Equal((100m, -300m), (e.AjustementsEnHausse, e.AjustementsEnBaisse));
    }

    [Fact]
    public void Construire_HistoriqueEtAnomalies()
    {
        var e = Exemple();
        Assert.Equal(10_685_455m, e.Historique.Single().Disponible);
        Assert.Equal(new AnomalieEtat("CI-05", "Alerte", "Variation de 12 % sur 661100", "Recrutements autorisés"), e.Anomalies.Single());
        Assert.Equal(("Transfert de 12 agents", "Projet conforme"), (e.Evenements, e.Commentaire));
    }

    [Fact]
    public void Identification_Texte()
    {
        Assert.Equal("Édité le 11/12/2026 à 19:30 par aya · Fiche non validée", Provisoire.Texte);
        Assert.Equal("Édité le 11/12/2026 à 19:30 par chef · Fiche validée, version 2",
            new Identification(new DateTime(2026, 12, 11, 19, 30, 0), "chef", "Validée", 2, false).Texte);
    }
}
