using Sigemas.Noyau;
using Sigemas.Noyau.Calcul;

namespace Sigemas.Noyau.Tests;

public class DecoupageTests
{
    static readonly ParametresExercice P = ParametresExercice.Initiaux(2027);

    [Fact]
    public void Decoupage_EffetEnN1_RappelNulEncoursPartiel()
        => Assert.Equal((0m, 9m), DecoupageRappelEncours.Calculer(new(2027, 4, 1), P));

    [Fact]
    public void Decoupage_EffetEnN_RappelPartielEncoursDouze()
        => Assert.Equal((6m, 12m), DecoupageRappelEncours.Calculer(new(2026, 7, 1), P));

    [Fact]
    public void Decoupage_EffetAvantN_RappelSurTousLesMois()
        => Assert.Equal((24m, 12m), DecoupageRappelEncours.Calculer(new(2025, 1, 1), P));
}
