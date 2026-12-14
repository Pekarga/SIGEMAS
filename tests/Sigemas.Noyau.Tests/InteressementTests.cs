using Sigemas.Noyau.Fiches;

namespace Sigemas.Noyau.Tests;

public class InteressementTests
{
    [Fact]
    public void FinExercice_ExtrapoleAuProrataDesJours()
        // 11/12/2026 : 345e jour sur 365.
        => Assert.Equal(602_680_395m, PrimeInteressement.EstimerFinExercice(new DateOnly(2026, 12, 11), 569_656_812m));

    [Fact]
    public void FinExercice_Au31Decembre_Inchange()
        => Assert.Equal(500_000_000m, PrimeInteressement.EstimerFinExercice(new DateOnly(2025, 12, 31), 500_000_000m));

    [Fact]
    public void Prime_QuinzePourCent()
        => Assert.Equal(90_402_059m, PrimeInteressement.Prime(602_680_395m, 0.15m));
}
