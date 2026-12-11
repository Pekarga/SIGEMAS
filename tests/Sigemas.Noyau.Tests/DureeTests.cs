using System.Globalization;
using Sigemas.Noyau;

namespace Sigemas.Noyau.Tests;

public class DureeTests
{
    [Theory]
    [InlineData("2026-07-01", "2026-12-31", "6")]
    [InlineData("2026-10-16", "2026-12-31", "2.5")]
    [InlineData("2026-12-31", "2026-12-31", "0")]
    [InlineData("2027-02-01", "2026-12-31", "0")] // effet après la date de fin
    public void EnMois_CasDeReference(string effet, string fin, string attendu)
        => Assert.Equal(decimal.Parse(attendu, CultureInfo.InvariantCulture),
                        Duree.EnMois(DateOnly.Parse(effet, CultureInfo.InvariantCulture), DateOnly.Parse(fin, CultureInfo.InvariantCulture)));

    [Fact]
    public void EnMois_FractionDeJours()
        => Assert.Equal(9m + 16m / 30m, Duree.EnMois(new(2026, 3, 15), new(2026, 12, 31)));

    [Fact]
    public void EnMois_EffetDeuxAnsAvant_Vaut24()
        => Assert.Equal(24m, Duree.EnMois(new(2025, 1, 1), new(2026, 12, 31)));
}
