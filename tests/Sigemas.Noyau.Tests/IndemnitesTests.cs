using Sigemas.Noyau;
using Sigemas.Noyau.Calcul;

namespace Sigemas.Noyau.Tests;

public class IndemnitesTests
{
    static readonly ParametresCampagne P = ParametresCampagne.Initiaux(2027);
    static decimal M(Ventilation v, string code) => v.Montant(CleCompte.Permanent(code));

    [Fact]
    public void PrimeTrimestrielle_RappelEnTrimestresEncoursQuatre()
    {
        var m = new VariationIndemnite(TypeMouvement.PrimeIndemnite, Sens.Entree, new(2026, 7, 1),
            CleCompte.Permanent("663910"), 100_000m, 150_000m, Periodicite.Trimestrielle);
        var r = MoteurCalcul.Calculer(m, P);
        Assert.Equal(100_000m, M(r.Rappel, "663910"));
        Assert.Equal(200_000m, M(r.Encours, "663910"));
        Assert.Single(r.Total.Lignes);
    }

    [Fact]
    public void PrimeTrimestrielle_EffetEnN1_EncoursEnTrimestresRestants()
    {
        var m = new VariationIndemnite(TypeMouvement.PrimeIndemnite, Sens.Entree, new(2027, 7, 1),
            CleCompte.Permanent("663910"), 100_000m, 150_000m, Periodicite.Trimestrielle);
        var r = MoteurCalcul.Calculer(m, P);
        Assert.Equal(0m, r.Rappel.Total);
        Assert.Equal(100_000m, M(r.Encours, "663910"));
    }

    [Fact]
    public void IndemniteMensuelle_DemiMois()
    {
        var m = new VariationIndemnite(TypeMouvement.PrimeIndemnite, Sens.Entree, new(2026, 10, 16),
            CleCompte.Permanent("663200"), 40_000m, 60_000m, Periodicite.Mensuelle);
        var r = MoteurCalcul.Calculer(m, P);
        Assert.Equal(50_000m, r.Rappel.Total);
        Assert.Equal(240_000m, r.Encours.Total);
    }

    [Fact]
    public void IndemniteMensuelle_ArrondiALUnite()
    {
        var m = new VariationIndemnite(TypeMouvement.PrimeIndemnite, Sens.Entree, new(2026, 12, 2),
            CleCompte.Permanent("663200"), 0m, 1_001m, Periodicite.Mensuelle);
        var r = MoteurCalcul.Calculer(m, P); // 29/30 mois × 1 001 = 967,63
        Assert.Equal(968m, r.Rappel.Total);
    }

    [Fact]
    public void Forfaitaire_VaDansSaPeriode()
    {
        var m = new MontantForfaitaire(TypeMouvement.CapitalDeces, Sens.Entree, new(2027, 1, 1),
            CleCompte.Permanent("665970"), 1_500_000m, Periode.Encours);
        var r = MoteurCalcul.Calculer(m, P);
        Assert.Equal(0m, r.Rappel.Total);
        Assert.Equal(1_500_000m, M(r.Encours, "665970"));
    }

    [Fact]
    public void Forfaitaire_Rappel()
    {
        var m = new MontantForfaitaire(TypeMouvement.Arrieres, Sens.Entree, new(2026, 3, 1),
            CleCompte.Permanent("669900"), 250_000m, Periode.Rappel);
        var r = MoteurCalcul.Calculer(m, P);
        Assert.Equal(250_000m, M(r.Rappel, "669900"));
        Assert.Equal(0m, r.Encours.Total);
    }
}
