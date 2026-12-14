using Sigemas.Noyau.Fiches;

namespace Sigemas.Noyau.Tests;

public class ComparaisonTests
{
    private static MontantsCompares M(decimal actuel, decimal sorties, decimal entrees, decimal ajustement) =>
        new(actuel, sorties, entrees, ajustement);

    [Fact]
    public void Comparer_EcartPourcentageEtDepassement()
    {
        var lignes = ConstructeurComparaison.Comparer(
            [("INPHB", "INPHB", M(1000m, 100m, 100m, 0m)), ("ENSEA", "ENSEA", M(500m, 0m, 0m, 0m))],
            [("INPHB", "INPHB", M(1000m, 0m, 200m, 0m)), ("CEPICI", "CEPICI", M(300m, 0m, 0m, 0m))],
            seuil: 0.10m);

        Assert.Equal(["CEPICI", "ENSEA", "INPHB"], lignes.Select(l => l.Cle));
        var inphb = lignes[2];
        Assert.Equal((1000m, 1200m, 200m, 0.20m, true), (inphb.A.Projet, inphb.B.Projet, inphb.Ecart, inphb.Pourcentage, inphb.Depasse));
        var cepici = lignes[0];
        Assert.Equal((0m, 300m, (decimal?)null, true), (cepici.A.Projet, cepici.B.Projet, cepici.Pourcentage, cepici.Nouveau));
        var ensea = lignes[1];
        Assert.Equal((-500m, -1m, true), (ensea.Ecart, ensea.Pourcentage, ensea.Depasse));
    }

    [Fact]
    public void Pont_ReconcilieLEcart()
    {
        var a = M(1000m, 100m, 50m, 10m);
        var b = M(1100m, 80m, 300m, -20m);
        var pont = Pont.Entre(a, b);
        Assert.Equal((100m, -20m, 250m, -30m), (pont.BudgetActuel, pont.Sorties, pont.Entrees, pont.Ajustements));
        Assert.Equal(b.Projet - a.Projet, pont.BudgetActuel - pont.Sorties + pont.Entrees + pont.Ajustements);
        Assert.Equal(b.Projet - a.Projet, pont.Ecart);
    }

    [Fact]
    public void Comparer_MemeExercice_EcartsNuls()
    {
        (string, string, MontantsCompares)[] donnees = [("INPHB", "INPHB", M(1000m, 100m, 100m, 5m))];
        var l = Assert.Single(ConstructeurComparaison.Comparer(donnees, donnees, 0.10m));
        Assert.Equal((0m, 0m, false), (l.Ecart, l.Pourcentage, l.Depasse));
    }

    [Fact]
    public void Comparer_DansLeSeuil_PasDeDepassement()
    {
        var l = Assert.Single(ConstructeurComparaison.Comparer(
            [("X", "X", M(1000m, 0m, 0m, 0m))], [("X", "X", M(1100m, 0m, 0m, 0m))], 0.10m));
        Assert.False(l.Depasse); // strictement au-delà du seuil
    }

    [Fact]
    public void Total_SommeDesLignes()
    {
        var lignes = ConstructeurComparaison.Comparer(
            [("A", "A", M(10m, 0m, 0m, 0m)), ("B", "B", M(20m, 0m, 0m, 0m))],
            [("A", "A", M(15m, 0m, 0m, 0m))], 0.10m);
        var t = ConstructeurComparaison.Total(lignes, 0.10m);
        Assert.Equal((30m, 15m, -15m), (t.A.Projet, t.B.Projet, t.Ecart));
    }
}
