using Sigemas.Noyau;

namespace Sigemas.Noyau.Tests;

public class ComptesTests
{
    [Theory]
    [InlineData(Categorie.A, "661100")]
    [InlineData(Categorie.B, "661200")]
    [InlineData(Categorie.C, "661300")]
    [InlineData(Categorie.D, "661400")]
    [InlineData(Categorie.Autre, "661900")]
    public void Traitement_ParCategorie(Categorie c, string code) => Assert.Equal(code, ComptesReference.Traitement(c));

    [Fact]
    public void CleCompte_MemeCodePopulationsDifferentes_Distinctes()
        => Assert.NotEqual(new CleCompte("663300", Population.Permanent), new CleCompte("663300", Population.Contractuel));

    [Fact]
    public void CleCompte_Permanent_PopulationPermanent()
        => Assert.Equal(new CleCompte("663200", Population.Permanent), CleCompte.Permanent("663200"));
}
