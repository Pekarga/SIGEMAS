using Sigemas.Noyau;
using Sigemas.Noyau.Calcul;

namespace Sigemas.Noyau.Tests;

/// <summary>Guide DCB : recrutement d'un contractuel, charges CNPS (plafonnées) et fiscales déduites du chapitre 662.</summary>
public class ContractuelsTests
{
    static readonly ParametresExercice P = ParametresExercice.Initiaux(2027);
    static decimal Perm(Ventilation v, string code) => v.Montant(CleCompte.Permanent(code));
    static decimal Contr(Ventilation v, string code) => v.Montant(new CleCompte(code, Population.Contractuel));

    static RecrutementContractuel Recrue(decimal sbi, decimal impot = 20_000m, Sens sens = Sens.Entree) =>
        new(TypeMouvement.Recrutement, sens, new DateOnly(2026, 7, 1), sbi, impot, 0.02m);

    [Fact]
    public void Recrutement_PriseDeServiceJuillet_SixMoisDeRappelEtDouzeDEncours()
    {
        var r = MoteurCalcul.Calculer(Recrue(400_000m), P);
        Assert.Equal(2_128_800m, Contr(r.Rappel, "662110"));
        Assert.Equal(151_200m, Perm(r.Rappel, "664310"));
        Assert.Equal(217_350m, Perm(r.Rappel, "664320"));
        Assert.Equal(120_000m, Perm(r.Rappel, "629134"));
        Assert.Equal(36_000m, Perm(r.Rappel, "629131"));
        Assert.Equal(9_600m, Perm(r.Rappel, "629132"));
        Assert.Equal(28_800m, Perm(r.Rappel, "629133"));
        Assert.Equal(4_257_600m, Contr(r.Encours, "662110"));
        Assert.Equal(434_700m, Perm(r.Encours, "664320"));
    }

    [Fact]
    public void Recrutement_SalaireAuDessusDuPlafond_CnpsPlafonnee()
    {
        var r = MoteurCalcul.Calculer(Recrue(4_000_000m, 500_000m, Sens.Sortie), P);
        Assert.Equal(0m, r.Rappel.Total);
        Assert.Equal(12 * 212_625m, Perm(r.Encours, "664310"));
        Assert.Equal(12 * (259_875m + 5_425m), Perm(r.Encours, "664320"));
        Assert.Equal(12 * (4_000_000m - 212_625m - 500_000m), Contr(r.Encours, "662110"));
    }

    [Theory]
    [InlineData(-1, 0, 0.02)]
    [InlineData(100_000, 200_000, 0.02)]
    [InlineData(100_000, 0, 0.06)]
    public void Recrutement_SaisieIncoherente_Refusee(decimal sbi, decimal impot, decimal at)
        => Assert.Throws<ErreurMetier>(() => MoteurCalcul.Calculer(
            new RecrutementContractuel(TypeMouvement.Recrutement, Sens.Entree, new DateOnly(2026, 7, 1), sbi, impot, at), P));
}
