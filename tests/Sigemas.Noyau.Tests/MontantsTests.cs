using Sigemas.Noyau;

namespace Sigemas.Noyau.Tests;

public class MontantsTests
{
    [Theory]
    [InlineData(0.5, 1)]
    [InlineData(2.5, 3)]
    [InlineData(-2.5, -3)]
    [InlineData(114398.1091, 114398)]
    public void Arrondir_DemiValeur_ArrondiVersLeHaut(decimal v, decimal attendu)
        => Assert.Equal(attendu, Montants.Arrondir(v));
}
