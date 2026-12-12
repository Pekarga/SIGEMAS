using Sigemas.Noyau;
using Sigemas.Noyau.Calcul;

namespace Sigemas.Noyau.Tests;

public class GlissementTests
{
    static readonly ParametresExercice P = ParametresExercice.Initiaux(2027);

    static ChangementIndice Glissement(DateOnly effet) => new(TypeMouvement.GlissementCategoriel, Sens.Entree, effet,
        Categorie.A, 1000, 1100, new Bulletin(0m, 50_000m, 500_000m));

    static decimal M(Ventilation v, string code) => v.Montant(CleCompte.Permanent(code));

    [Fact]
    public void Ventiler_SixMois_ValeursDeReference()
    {
        var v = VentilationSalariale.Ventiler(100 * 233.456m * 6, 0.1m, Categorie.A, P);
        Assert.Equal(114_398m, M(v, "661100"));
        Assert.Equal(18_910m, M(v, "663300"));
        Assert.Equal(23_350m, M(v, "648120"));
        Assert.Equal(11_668m, M(v, "648110"));
        Assert.Equal(1_933m, M(v, "629131"));
        Assert.Equal(644m, M(v, "629132"));
        Assert.Equal(1_933m, M(v, "629133"));
        Assert.Equal(16_108m, M(v, "629134"));
        Assert.Equal(188_944m, v.Total);
        Assert.Equal(8, v.Lignes.Count); // pas de FDFP (RG-07)
    }

    [Fact]
    public void Ventiler_TauxLusDansLesParametres()
    {
        var p = P with { TauxResidence = 0.20m };
        var v = VentilationSalariale.Ventiler(1_000_000m, 0m, Categorie.A, p);
        Assert.Equal(200_000m, M(v, "663300"));
    }

    [Fact]
    public void Glissement_EffetJuilletN_RappelSixMoisEncoursDouze()
    {
        var r = MoteurCalcul.Calculer(Glissement(new(2026, 7, 1)), P);
        Assert.Equal(188_944m, r.Rappel.Total);
        Assert.Equal(377_891m, r.Encours.Total);
        Assert.Equal(228_796m, M(r.Encours, "661100"));
        Assert.Equal(566_835m, r.Total.Total);
    }

    [Fact]
    public void Glissement_UtiliseLePointIndiceDesParametres()
    {
        var r = MoteurCalcul.Calculer(Glissement(new(2026, 7, 1)), P with { PointIndice = 0m });
        Assert.Equal(0m, r.Total.Total);
    }

    [Fact]
    public void Ratio_BrutImposableNul_VautZero()
        => Assert.Equal(0m, new Bulletin(300_000m, 20_000m, 0m).Ratio);

    [Fact]
    public void Ratio_ItsSurBrut()
        => Assert.Equal(0.075m, new Bulletin(300_000m, 30_000m, 400_000m).Ratio);

    [Fact]
    public void Glissement_NouvelIndiceInferieur_Refuse()
    {
        var m = Glissement(new(2026, 7, 1)) with { NouvelIndice = 900 };
        var e = Assert.Throws<ErreurMetier>(() => MoteurCalcul.Calculer(m, P));
        Assert.Contains("nouvel indice", e.Message);
    }
}
