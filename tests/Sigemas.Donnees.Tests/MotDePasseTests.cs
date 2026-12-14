using Sigemas.Donnees.Securite;
using Sigemas.Noyau;

namespace Sigemas.Donnees.Tests;

public class MotDePasseTests
{
    [Fact]
    public void Hacher_PuisVerifier()
    {
        var h = MotDePasse.Hacher("Budget2027!");
        Assert.True(MotDePasse.Verifier("Budget2027!", h));
        Assert.False(MotDePasse.Verifier("budget2027!", h));
        Assert.StartsWith("pbkdf2-sha256$600000$", h);
    }

    [Fact]
    public void Hacher_DeuxFois_SelsDifferents()
        => Assert.NotEqual(MotDePasse.Hacher("Budget2027!"), MotDePasse.Hacher("Budget2027!"));

    [Fact]
    public void Hacher_TropCourt_Refuse()
    {
        var e = Assert.Throws<ErreurMetier>(() => MotDePasse.Hacher("abc"));
        Assert.Equal("Le mot de passe doit contenir au moins 8 caractères.", e.Message);
    }

    [Fact]
    public void Verifier_HacheMalForme_Faux()
        => Assert.False(MotDePasse.Verifier("Budget2027!", "n'importe quoi"));
}
