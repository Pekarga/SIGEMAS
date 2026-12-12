using Sigemas.Noyau;
using Sigemas.Noyau.Calcul;

namespace Sigemas.Noyau.Tests;

/// <summary>Saisies incohérentes refusées plutôt que calculées silencieusement (relecture finale).</summary>
public class ValidationTests
{
    static readonly ParametresExercice P = ParametresExercice.Initiaux(2027);
    static readonly CleCompte Recherche = CleCompte.Permanent("663910");

    static VariationIndemnite Prime(Sens sens, decimal ancien, decimal nouveau) =>
        new(TypeMouvement.PrimeIndemnite, sens, new(2027, 1, 1), Recherche, ancien, nouveau, Periodicite.Mensuelle);

    [Fact]
    public void Variation_BaisseSaisieEnSortie_SortiePositive()
    {
        var r = MoteurCalcul.Calculer(Prime(Sens.Sortie, 150_000m, 100_000m), P);
        Assert.Equal(600_000m, r.Encours.Montant(Recherche));
    }

    [Fact]
    public void Variation_BaisseSaisieEnEntree_Refuse()
        => Assert.Throws<ErreurMetier>(() => MoteurCalcul.Calculer(Prime(Sens.Entree, 150_000m, 100_000m), P));

    [Fact]
    public void Variation_HausseSaisieEnSortie_Refuse()
        => Assert.Throws<ErreurMetier>(() => MoteurCalcul.Calculer(Prime(Sens.Sortie, 100_000m, 150_000m), P));

    [Fact]
    public void DateEffetApresN1_Refuse()
        => Assert.Throws<ErreurMetier>(() => MoteurCalcul.Calculer(Prime(Sens.Entree, 0m, 1m) with { DateEffet = new(2028, 1, 1) }, P));

    [Fact]
    public void Forfaitaire_MontantNegatif_Refuse()
        => Assert.Throws<ErreurMetier>(() => MoteurCalcul.Calculer(
            new MontantForfaitaire(TypeMouvement.Arrieres, Sens.Entree, new(2027, 1, 1), Recherche, -5m, Periode.Encours), P));

    [Fact]
    public void Agent_SoldeNegatif_Refuse()
        => Assert.Throws<ErreurMetier>(() => MoteurCalcul.Calculer(new SituationAgent(TypeMouvement.Retraite, Sens.Sortie,
            new(2026, 5, 1), Categorie.B, new Bulletin(-1m, 0m, 1m), []), P));

    [Fact]
    public void Agent_IndemniteNegative_Refuse()
        => Assert.Throws<ErreurMetier>(() => MoteurCalcul.Calculer(new SituationAgent(TypeMouvement.Retraite, Sens.Sortie,
            new(2026, 5, 1), Categorie.B, new Bulletin(1m, 0m, 1m), [new IndemniteMensuelle("663200", -1m)]), P));

    [Fact]
    public void Bulletin_ItsSuperieurAuBrut_Refuse()
        => Assert.Throws<ErreurMetier>(() => MoteurCalcul.Calculer(new ChangementIndice(TypeMouvement.GlissementCategoriel, Sens.Entree,
            new(2026, 7, 1), Categorie.A, 1000, 1100, new Bulletin(0m, 600_000m, 500_000m)), P));

    [Fact]
    public void Glissement_AncienIndiceNegatif_Refuse()
        => Assert.Throws<ErreurMetier>(() => MoteurCalcul.Calculer(new ChangementIndice(TypeMouvement.GlissementCategoriel, Sens.Entree,
            new(2026, 7, 1), Categorie.A, -5, 1100, new Bulletin(0m, 0m, 1m)), P));
}
