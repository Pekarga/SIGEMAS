using Sigemas.Noyau;
using Sigemas.Noyau.Calcul;

namespace Sigemas.Noyau.Tests;

public class DepartsTests
{
    static readonly ParametresExercice P = ParametresExercice.Initiaux(2027);
    static decimal M(Ventilation v, string code) => v.Montant(CleCompte.Permanent(code));

    static SituationAgent Agent(Sens sens, DateOnly effet) => new(
        sens == Sens.Sortie ? TypeMouvement.Retraite : TypeMouvement.Recrutement, sens, effet, Categorie.B,
        new Bulletin(300_000m, 30_000m, 400_000m), [new IndemniteMensuelle("663200", 50_000m)]);

    [Fact]
    public void Retraite_SoldeEtIndemnite_DouzeMoisEnEncours()
    {
        var r = MoteurCalcul.Calculer(Agent(Sens.Sortie, new(2026, 5, 10)), P);
        Assert.Equal(0m, r.Rappel.Total);
        Assert.Equal(3_030_120m, M(r.Encours, "661200"));
        Assert.Equal(499_500m, M(r.Encours, "663300"));
        Assert.Equal(310_500m, M(r.Encours, "629134"));
        Assert.Equal(600_000m, M(r.Encours, "663200"));
        Assert.Equal(5_456_040m, r.Encours.Total);
    }

    [Fact]
    public void Recrutement_EffetEnN1_EncoursSurLesMoisRestants()
    {
        // effet 01/07/2027 : 6 mois d'encours, aucun rappel
        var r = MoteurCalcul.Calculer(Agent(Sens.Entree, new(2027, 7, 1)), P);
        Assert.Equal(0m, r.Rappel.Total);
        Assert.Equal(300_000m, M(r.Encours, "663200"));
        Assert.Equal(1_515_060m, M(r.Encours, "661200"));
    }

    [Fact]
    public void Recrutement_EffetEnN_RappelEtEncoursDouze()
    {
        var r = MoteurCalcul.Calculer(Agent(Sens.Entree, new(2026, 7, 1)), P);
        Assert.Equal(300_000m, M(r.Rappel, "663200"));
        Assert.Equal(600_000m, M(r.Encours, "663200"));
    }

    [Theory]
    [InlineData(TypeMouvement.Retraite, 2027, 3, 1)]
    [InlineData(TypeMouvement.Deces, 2025, 12, 31)]
    public void Depart_HorsDeLAnneeN_Refuse(TypeMouvement type, int an, int mois, int jour)
    {
        // ABDEL, 12/12 : seuls les départs de l'année N sont comptés, sur 12 mois.
        var m = Agent(Sens.Sortie, new(an, mois, jour)) with { Type = type };
        Assert.Equal($"Seuls les départs de l'année 2026 sont comptés : date d'effet du {new DateOnly(an, mois, jour):dd/MM/yyyy}.",
            Assert.Throws<ErreurMetier>(() => MoteurCalcul.Calculer(m, P)).Message);
    }
}
