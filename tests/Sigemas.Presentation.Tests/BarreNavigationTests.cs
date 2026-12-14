using Sigemas.Presentation.ViewModels;

namespace Sigemas.Presentation.Tests;

/// <summary>Barre de navigation latérale : identité, rubrique active, accès aux comptes réservé au chef d'équipe.</summary>
public class BarreNavigationTests() : BaseEcran(avecDonnees: true)
{
    private PrincipalViewModel Connecter(string identifiant)
    {
        var p = new PrincipalViewModel(Fabrique(), Dialogues);
        var c = Assert.IsType<ConnexionViewModel>(p.Courant);
        c.Identifiant = identifiant;
        c.MotDePasse = Mdp;
        c.ConnecterCommand.Execute(null);
        return p;
    }

    [Fact]
    public void AvantConnexion_PasDeNavigation()
    {
        var p = new PrincipalViewModel(Fabrique(), Dialogues);
        Assert.False(p.EstConnecte);
        Assert.Equal(Rubrique.Connexion, p.Rubrique);
    }

    [Fact]
    public void ChargeEtude_IdentiteEtRubriqueAccueil()
    {
        var p = Connecter("aya");
        Assert.True(p.EstConnecte);
        Assert.Equal("aya", p.Utilisateur);
        Assert.Equal("Chargé d'étude", p.LibelleProfil);
        Assert.False(p.EstChefEquipe);
        Assert.Equal(Rubrique.Accueil, p.Rubrique);
        Assert.Null(p.EpnOuvert);
    }

    [Fact]
    public void OuvrirUnEpn_RubriqueEpnEtLibelleDansLaBarre()
    {
        var p = Connecter("aya");
        Assert.IsType<AccueilViewModel>(p.Courant).OuvrirEpnCommand.Execute(null);
        Assert.Equal(Rubrique.Epn, p.Rubrique);
        Assert.StartsWith("INPHB", p.EpnOuvert);
        p.AllerAccueilCommand.Execute(null);
        Assert.IsType<AccueilViewModel>(p.Courant);
        Assert.Equal(Rubrique.Accueil, p.Rubrique);
        Assert.Null(p.EpnOuvert);
    }

    [Fact]
    public void ChefEquipe_OuvreLesComptesDepuisLaBarre()
    {
        var p = Connecter("chef");
        Assert.True(p.EstChefEquipe);
        Assert.Equal("Chef d'équipe", p.LibelleProfil);
        p.OuvrirComptesCommand.Execute(null);
        Assert.IsType<ComptesViewModel>(p.Courant);
        Assert.Equal(Rubrique.Comptes, p.Rubrique);
    }

    [Fact]
    public void ChargeEtude_NePeutPasOuvrirLesComptes()
    {
        var p = Connecter("aya");
        Assert.False(p.OuvrirComptesCommand.CanExecute(null));
        p.OuvrirComptesCommand.Execute(null);
        Assert.IsType<AccueilViewModel>(p.Courant);
    }

    [Fact]
    public void Deconnexion_RetireLaNavigation()
    {
        var p = Connecter("aya");
        p.DeconnecterCommand.Execute(null);
        Assert.False(p.EstConnecte);
        Assert.Equal("", p.Utilisateur);
    }
}
