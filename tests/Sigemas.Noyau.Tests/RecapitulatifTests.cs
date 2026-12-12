using Sigemas.Noyau.Controles;
using Sigemas.Noyau.Fiches;

namespace Sigemas.Noyau.Tests;

public class RecapitulatifTests
{
    private static LigneRecap L(string sigle, decimal actuel, decimal projet, decimal rp = 0m, decimal? fige = null) =>
        new(0, sigle, sigle, "Non validée", new TotauxEpn(actuel + 10m, actuel, 600m, 900m, projet, rp), null, null, fige);

    [Fact]
    public void Construire_SousTotauxParSectionEtTotal()
    {
        var recap = ConstructeurRecap.Construire([
            ("333", "Enseignement supérieur", L("INPHB", 1000m, 1200m, 100m)),
            ("103", "Présidence", L("CEPICI", 500m, 450m)),
            ("333", "Enseignement supérieur", L("ENSEA", 300m, 330m)),
        ]);

        Assert.Equal(["103", "333"], recap.Sections.Select(s => s.Code));
        Assert.Equal(["ENSEA", "INPHB"], recap.Sections[1].Lignes.Select(l => l.Sigle));
        Assert.Equal([1, 2, 3], recap.Sections.SelectMany(s => s.Lignes).Select(l => l.Numero));
        Assert.Equal(1530m, recap.Sections[1].SousTotal.Projet);
        Assert.Equal(1300m, recap.Sections[1].SousTotal.Actuel);
        Assert.Equal(1980m, recap.Total.Projet);
        Assert.Equal(100m, recap.Total.RessourcesPropres);
        Assert.Empty(ConstructeurRecap.Controler(recap));
    }

    [Fact]
    public void Totaux_EstimationSubventionVariation()
    {
        var t = new TotauxEpn(1100m, 1000m, 600m, 900m, 1200m, 100m);
        Assert.Equal(1200m, t.Estimer(6));
        Assert.Equal(1440m, t.Estimer(5));
        Assert.Equal(1100m, t.Subvention);
        Assert.Equal(200m, t.Variation);
    }

    [Fact]
    public void Controler_ProjetFigeDifferent_Ci10Bloquant()
    {
        var recap = ConstructeurRecap.Construire([("333", "Ens. sup.", L("INPHB", 1000m, 1200m, fige: 1150m))]);

        var a = Assert.Single(ConstructeurRecap.Controler(recap));
        Assert.Equal("CI-10", a.Code);
        Assert.Equal(NiveauControle.Bloquant, a.Niveau);
        Assert.Contains("INPHB", a.Message);
        Assert.Equal("EPN:INPHB", a.Cle);
    }

    [Fact]
    public void Controler_ProjetFigeEgal_RienASignaler()
    {
        var recap = ConstructeurRecap.Construire([("333", "Ens. sup.", L("INPHB", 1000m, 1200m, fige: 1200m))]);
        Assert.Empty(ConstructeurRecap.Controler(recap));
    }

    [Fact]
    public void Controler_SousTotalFaux_Ci10Bloquant()
    {
        var juste = ConstructeurRecap.Construire([("333", "Ens. sup.", L("INPHB", 1000m, 1200m))]);
        var s = juste.Sections[0];
        var faux = juste with { Sections = [s with { SousTotal = s.SousTotal with { Projet = 1m } }] };

        var anomalies = ConstructeurRecap.Controler(faux);
        Assert.Contains(anomalies, a => a.Code == "CI-10" && a.Message.Contains("Section 333"));
        Assert.Contains(anomalies, a => a.Code == "CI-10" && a.Message.Contains("récapitulatif"));
    }

    [Fact]
    public void Construire_SansEpn_TotalNul()
    {
        var recap = ConstructeurRecap.Construire([]);
        Assert.Empty(recap.Sections);
        Assert.Equal(TotauxEpn.Zero, recap.Total);
        Assert.Empty(ConstructeurRecap.Controler(recap));
    }
}
