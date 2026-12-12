using Sigemas.Noyau;
using Sigemas.Noyau.Calcul;
using Sigemas.Noyau.Controles;
using Sigemas.Noyau.Fiches;

namespace Sigemas.Noyau.Tests;

public class ControlesFicheTests
{
    static readonly CleCompte Traitement = CleCompte.Permanent("661100");
    static readonly CleCompte Arrieres = CleCompte.Permanent("669900");
    static readonly ParametresExercice P = ParametresExercice.Initiaux(2027);

    static readonly IReadOnlyList<CompteBudgetaire> Nomenclature =
    [
        new(Traitement, "Fonctionnaires de catégorie A", "Traitement et salaires en espèces", 10),
        new(Arrieres, "Arriérés", "Autres", 20),
    ];

    static ResultatMouvement Forfait(CleCompte compte, decimal montant)
        => MoteurCalcul.Calculer(new MontantForfaitaire(TypeMouvement.Regularisation, Sens.Entree, new(2027, 1, 1), compte, montant, Periode.Encours), P);

    static (FicheBudgetaire, List<ResultatMouvement>) Fiche(params ResultatMouvement[] resultats)
    {
        var budgets = new Dictionary<CleCompte, LigneBudget> { [Traitement] = LigneBudget.Vide with { Actuel = 1_000_000m } };
        return (Consolidation.Construire(Nomenclature, budgets, resultats), resultats.ToList());
    }

    static IReadOnlyList<Anomalie> Evaluer((FicheBudgetaire Fiche, List<ResultatMouvement> Resultats) f)
        => ControlesFiche.Evaluer(f.Fiche, f.Resultats, P);

    [Fact]
    public void CI11_VariationDe15Pourcent_Alerte()
    {
        var a = Assert.Single(Evaluer(Fiche(Forfait(Traitement, 150_000m))), x => x.Cle == "C:661100:Permanent");
        Assert.Equal(("CI-11", NiveauControle.Alerte, "Projet 661100 : +15,0 % par rapport au budget actuel."), (a.Code, a.Niveau, a.Message));
    }

    [Fact]
    public void CI11_Baisse_SigneMoins()
        => Assert.Contains(Evaluer(Fiche(MoteurCalcul.Calculer(new MontantForfaitaire(TypeMouvement.Regularisation, Sens.Sortie,
                new(2027, 1, 1), Traitement, 200_000m, Periode.Encours), P))),
            x => x.Message == "Projet 661100 : -20,0 % par rapport au budget actuel.");

    [Fact]
    public void CI11_VariationDe10Pourcent_PasDAlerte()
        => Assert.Empty(Evaluer(Fiche(Forfait(Traitement, 100_000m))));

    [Fact]
    public void CI11_NouveauCompte_Alerte()
    {
        var a = Assert.Single(Evaluer(Fiche(Forfait(Arrieres, 10_000m))), x => x.Cle == "C:669900:Permanent");
        Assert.Equal("Projet 669900 : nouveau compte, sans budget actuel.", a.Message);
    }

    [Fact]
    public void CI11_TotalEpn_Alerte()
    {
        var a = Assert.Single(Evaluer(Fiche(Forfait(Traitement, 150_000m))), x => x.Cle == "EPN");
        Assert.Equal("Projet total de l'EPN : +15,0 % par rapport au budget actuel.", a.Message);
    }

    [Fact]
    public void CI09_FicheCoherente_AucunBlocage()
        => Assert.DoesNotContain(Evaluer(Fiche(Forfait(Traitement, 150_000m), Forfait(Arrieres, 5m))), x => x.Niveau == NiveauControle.Bloquant);

    [Fact]
    public void CI09_LigneFausse_Bloque()
    {
        var (fiche, resultats) = Fiche(Forfait(Traitement, 50_000m));
        var faussee = fiche with { TotalGeneral = fiche.TotalGeneral with { Projet = fiche.TotalGeneral.Projet + 1m } };
        var a = Assert.Single(ControlesFiche.Evaluer(faussee, resultats, P), x => x.Code == "CI-09");
        Assert.Equal((NiveauControle.Bloquant, "Équation budgétaire fausse sur le total général.", "EPN"), (a.Niveau, a.Message, a.Cle));
    }
}
