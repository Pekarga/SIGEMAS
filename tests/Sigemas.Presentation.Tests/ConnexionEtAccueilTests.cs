using Sigemas.Donnees.Securite;
using Sigemas.Presentation.ViewModels;

namespace Sigemas.Presentation.Tests;

public class DemarrageTests() : BaseEcran(avecDonnees: false)
{
    [Fact]
    public void Demarrage_BaseVide_DemandePremierAdministrateur()
        => Assert.True(new ConnexionViewModel(Fabrique()).PremierLancement);

    [Fact]
    public void CreerAdministrateur_MotsDePasseDifferents_Erreur()
    {
        var vm = new ConnexionViewModel(Fabrique())
        { Identifiant = "admin", NomComplet = "Admin", MotDePasse = "Budget2027!", Confirmation = "Budget2028!" };
        vm.CreerAdministrateurCommand.Execute(null);
        Assert.Equal("Les deux mots de passe diffèrent.", vm.Erreur);
        Assert.True(vm.PremierLancement);
    }

    [Fact]
    public void CreerAdministrateur_Ok_ConnecteDirectement()
    {
        Session? session = null;
        var vm = new ConnexionViewModel(Fabrique())
        { Identifiant = "admin", NomComplet = "Admin", MotDePasse = "Budget2027!", Confirmation = "Budget2027!" };
        vm.Connecte += s => session = s;
        vm.CreerAdministrateurCommand.Execute(null);
        Assert.Null(vm.Erreur);
        Assert.True(session!.PeutAdministrer);
    }
}

public class ConnexionEtAccueilTests : BaseEcran
{
    [Fact]
    public void Connecter_MauvaisMotDePasse_ErreurAffichee()
    {
        var vm = new ConnexionViewModel(Fabrique()) { Identifiant = "aya", MotDePasse = "faux" };
        vm.ConnecterCommand.Execute(null);
        Assert.False(vm.PremierLancement);
        Assert.Equal("Identifiant ou mot de passe incorrect.", vm.Erreur);
    }

    [Fact]
    public void Connecter_Ok_EvenementEtSession()
    {
        var f = Fabrique();
        Session? session = null;
        var vm = new ConnexionViewModel(f) { Identifiant = "aya", MotDePasse = Mdp };
        vm.Connecte += s => session = s;
        vm.ConnecterCommand.Execute(null);
        Assert.Equal("aya", session!.Identifiant);
        Assert.Same(session, f.Session);
        Assert.Equal(Environment.MachineName, session.Poste);
    }

    [Fact]
    public void Epn_ChargeEtude_SeulementLesSiens()
    {
        var vm = new AccueilViewModel(Fabrique("aya"), Dialogues);
        Assert.Equal(2027, vm.CampagneChoisie!.ExerciceN1);
        Assert.Equal(["INPHB"], vm.Epns.Select(e => e.Code));
        Assert.False(vm.EstAdministrateur);
    }

    [Fact]
    public void OuvrirCampagne_Administrateur_AjouteLaCampagne()
    {
        var vm = new AccueilViewModel(Fabrique("admin"), Dialogues);
        vm.OuvrirCampagneCommand.Execute(null);
        Assert.Equal([2028, 2027], vm.Campagnes.Select(c => c.ExerciceN1));
        Assert.Equal(2028, vm.CampagneChoisie!.ExerciceN1);
        Assert.Equal(["ENSEA", "INPHB"], vm.Epns.Select(e => e.Code));
    }

    [Fact]
    public void OuvrirCampagne_ChargeEtude_Erreur()
    {
        var vm = new AccueilViewModel(Fabrique("aya"), Dialogues);
        vm.OuvrirCampagneCommand.Execute(null);
        Assert.Equal("Action réservée à l'administrateur.", vm.Erreur);
    }

    [Fact]
    public void AjouterEpn_Administrateur_ApparaitDansLaListe()
    {
        var vm = new AccueilViewModel(Fabrique("admin"), Dialogues)
        { NouveauCodeSection = "313", NouveauLibelleSection = "Santé", NouveauCode = "CHU-T", NouveauNom = "CHU de Treichville" };
        vm.AjouterEpnCommand.Execute(null);
        Assert.Null(vm.Erreur);
        Assert.Contains(vm.Epns, e => e.Code == "CHU-T");
    }

    [Fact]
    public void OuvrirEpn_DeclencheLEvenement()
    {
        var vm = new AccueilViewModel(Fabrique("aya"), Dialogues);
        (int, int)? ouvert = null;
        vm.EpnOuvert += (c, e) => ouvert = (c.Id, e.Id);
        vm.EpnChoisi = vm.Epns.Single();
        vm.OuvrirEpnCommand.Execute(null);
        Assert.Equal((CampagneId, Inphb), ouvert);
    }
}

public class FormatTests
{
    [Theory]
    [InlineData("1 250 000", 1_250_000)]
    [InlineData("1\u00A0250\u202F000", 1_250_000)]
    [InlineData("12,5", 12.5)]
    [InlineData(" 300000 ", 300_000)]
    public void Montant_SaisieFrancaise_LueCorrectement(string texte, double attendu)
    {
        Assert.True(Format.LireMontant(texte, out var m));
        Assert.Equal((decimal)attendu, m);
    }

    [Fact]
    public void Montant_Illisible_Faux() => Assert.False(Format.LireMontant("abc", out _));

    [Fact]
    public void Montant_Affichage_SeparateurDeMilliers()
        => Assert.Equal("1 234 567", Format.Montant(1_234_567m).Replace(' ', ' ').Replace(' ', ' '));
}

public class NavigationTests : BaseEcran
{
    [Fact]
    public void Navigation_ConnexionAccueilEspaceEtDeconnexion()
    {
        var p = new PrincipalViewModel(Fabrique(), Dialogues);
        var connexion = Assert.IsType<ConnexionViewModel>(p.Courant);
        connexion.Identifiant = "aya";
        connexion.MotDePasse = Mdp;
        connexion.ConnecterCommand.Execute(null);
        var accueil = Assert.IsType<AccueilViewModel>(p.Courant);
        accueil.OuvrirEpnCommand.Execute(null);
        var espace = Assert.IsType<EspaceEpnViewModel>(p.Courant);
        Assert.StartsWith("INPHB", espace.Titre);
        espace.RetourCommand.Execute(null);
        Assert.IsType<AccueilViewModel>(p.Courant);
        p.DeconnecterCommand.Execute(null);
        Assert.IsType<ConnexionViewModel>(p.Courant);
    }
}
