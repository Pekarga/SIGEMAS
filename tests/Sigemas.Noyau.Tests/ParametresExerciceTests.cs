using Sigemas.Noyau;

namespace Sigemas.Noyau.Tests;

public class ParametresExerciceTests
{
    [Fact]
    public void Initiaux_ValeursDuCahierDesCharges()
    {
        var p = ParametresExercice.Initiaux(2027);
        Assert.Equal(233.456m, p.PointIndice);
        Assert.Equal((0.15m, 0.1667m, 0.0833m, 0.012m, 0.004m, 0.012m),
            (p.TauxResidence, p.TauxCgraePatronal, p.TauxCgraeSalarie, p.TauxImpotPatronal, p.TauxTaxeApprentissage, p.TauxTfpc));
        Assert.Equal(new DateOnly(2026, 12, 31), p.ReferenceRappel);
        Assert.Equal(new DateOnly(2027, 12, 31), p.ReferenceEncours);
        Assert.Equal(125_000m, p.MontantsForfaitaires["PrimeTenueInitiale"]);
        Assert.Equal(65_000m, p.MontantsForfaitaires["PrimeTenueRenouvellement"]);
    }

    [Fact]
    public void PourExercice_CopieLesTaux()
    {
        var p = ParametresExercice.Initiaux(2027) with { PointIndice = 240m };
        var q = p.PourExercice(2028);
        Assert.Equal(2028, q.ExerciceN1);
        Assert.Equal(240m, q.PointIndice);
        Assert.Equal(new DateOnly(2027, 12, 31), q.ReferenceRappel);
    }

    [Fact]
    public void Parametres_AnciensJson_ValeursParDefautDesSeuils()
    {
        var json = System.Text.Json.JsonSerializer.Serialize(ParametresExercice.Initiaux(2027));
        foreach (var champ in new[] { "SeuilVariation", "RatioMin", "RatioMax" })
            json = System.Text.RegularExpressions.Regex.Replace(json, $",\"{champ}\":[0-9.]+", "");
        Assert.DoesNotContain("Seuil", json);
        var p = System.Text.Json.JsonSerializer.Deserialize<ParametresExercice>(json)!;
        Assert.Equal((0.10m, 0m, 0.35m), (p.SeuilVariation, p.RatioMin, p.RatioMax));
    }

    [Fact]
    public void MoisReference_ParDefautJuin_FinDuMoisDeL_ExerciceN()
    {
        var p = ParametresExercice.Initiaux(2027);
        Assert.Equal(6, p.MoisReference);
        Assert.Equal(new DateOnly(2026, 6, 30), p.FinMoisReference);
        Assert.Equal(new DateOnly(2026, 5, 31), (p with { MoisReference = 5 }).FinMoisReference);
    }
}
