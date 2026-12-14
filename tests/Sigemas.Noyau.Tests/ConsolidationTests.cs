using Sigemas.Noyau;
using Sigemas.Noyau.Calcul;
using Sigemas.Noyau.Fiches;

namespace Sigemas.Noyau.Tests;

public class ConsolidationTests
{
    static readonly CleCompte Traitement = CleCompte.Permanent("661100");
    static readonly CleCompte Residence = CleCompte.Permanent("663300");
    static readonly CleCompte ResidenceContractuel = new("663300", Population.Contractuel);

    static readonly IReadOnlyList<CompteBudgetaire> Nomenclature =
    [
        new(Residence, "Indemnités de résidence", "Primes et indemnités", 20),
        new(Traitement, "Fonctionnaires de catégorie A", "Traitement et salaires en espèces", 10),
        new(ResidenceContractuel, "Indemnités de résidence", "Primes et indemnités", 30),
    ];

    static ResultatMouvement Forfait(Sens sens, CleCompte compte, decimal montant)
        => MoteurCalcul.Calculer(new MontantForfaitaire(TypeMouvement.Regularisation, sens, new(2027, 1, 1), compte, montant, Periode.Encours),
            ParametresExercice.Initiaux(2027));

    static FicheBudgetaire FicheDeReference() => Consolidation.Construire(
        Nomenclature,
        new Dictionary<CleCompte, LigneBudget>
        {
            [Traitement] = new(Vote: 9_500_000m, Actuel: 10_000_000m, Execution: 4_800_000m, Demande: 11_000_000m, Ajustement: -50_000m, Observation: "À revoir"),
            [ResidenceContractuel] = LigneBudget.Vide with { Actuel = 300_000m },
        },
        [Forfait(Sens.Entree, Traitement, 200_000m), Forfait(Sens.Sortie, Traitement, 1_000_000m), Forfait(Sens.Entree, ResidenceContractuel, 40_000m)]);

    [Fact]
    public void Ecart_ProjetRetenuMoinsProjetDeLEpn()
    {
        var f = FicheDeReference();
        Assert.Equal(9_150_000m - 11_000_000m, f.Lignes.Single(x => x.Compte.Cle == Traitement).Ecart);
        Assert.Equal(f.TotalGeneral.Projet - f.TotalGeneral.Demande, f.TotalGeneral.Ecart);
    }

    [Fact]
    public void Fiche_EquationBudgetaire()
    {
        var l = FicheDeReference().Lignes.Single(x => x.Compte.Cle == Traitement);
        Assert.Equal((200_000m, 1_000_000m), (l.Entrees, l.Sorties));
        Assert.Equal(9_200_000m, l.Projection);
        Assert.Equal(9_150_000m, l.Projet);
        Assert.Equal((9_500_000m, 4_800_000m, 11_000_000m, "À revoir"), (l.Vote, l.Execution, l.Demande, l.Observation));
    }

    [Fact]
    public void Fiche_LignesDansLOrdreDeLaNomenclature()
        => Assert.Equal([Traitement, Residence, ResidenceContractuel], FicheDeReference().Lignes.Select(l => l.Compte.Cle));

    [Fact]
    public void Fiche_CompteSansBudgetNiMouvement_LigneAZero()
    {
        var l = FicheDeReference().Lignes.Single(x => x.Compte.Cle == Residence);
        Assert.Equal((0m, 0m, 0m, 0m, 0m), (l.Actuel, l.Entrees, l.Sorties, l.Projection, l.Projet));
    }

    [Fact]
    public void Fiche_SousTotauxParPopulationEtRubrique()
    {
        var fiche = FicheDeReference();
        Assert.Equal(3, fiche.SousTotaux.Count);
        var permanents = fiche.TotauxPopulation.Single(t => t.Libelle == "Total permanents");
        var contractuels = fiche.TotauxPopulation.Single(t => t.Libelle == "Total contractuels");
        Assert.Equal(9_150_000m, permanents.Projet);
        Assert.Equal(340_000m, contractuels.Projet);
        Assert.Contains(fiche.SousTotaux, t => t.Libelle == "Sous-total Traitement et salaires en espèces" && t.Projet == 9_150_000m);
    }

    [Fact]
    public void Fiche_TotalGeneral_EgalSommeDesLignes()
    {
        var fiche = FicheDeReference();
        Assert.Equal("Total général charges de personnel", fiche.TotalGeneral.Libelle);
        Assert.Equal(9_490_000m, fiche.TotalGeneral.Projet);
        Assert.Equal(10_300_000m, fiche.TotalGeneral.Actuel);
        Assert.Equal(240_000m, fiche.TotalGeneral.Entrees);
        Assert.Equal(1_000_000m, fiche.TotalGeneral.Sorties);
    }

    [Fact]
    public void Fiche_CompteInconnu_LeveCompteInconnu()
    {
        var e = Assert.Throws<CompteInconnu>(() => Consolidation.Construire(
            Nomenclature.Take(2).ToList(), new Dictionary<CleCompte, LigneBudget>(),
            [Forfait(Sens.Entree, ResidenceContractuel, 40_000m)]));
        Assert.Contains("663300", e.Message);
    }

    [Fact]
    public void Fiche_BudgetSurCompteInconnu_LeveCompteInconnu()
        => Assert.Throws<CompteInconnu>(() => Consolidation.Construire(
            Nomenclature.Take(2).ToList(),
            new Dictionary<CleCompte, LigneBudget> { [ResidenceContractuel] = LigneBudget.Vide },
            []));
}
