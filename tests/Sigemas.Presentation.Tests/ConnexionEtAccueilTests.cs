using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Securite;
using Sigemas.Presentation.ViewModels;

namespace Sigemas.Presentation.Tests;

public class DemarrageTests() : BaseEcran(avecDonnees: false)
{
    [Fact]
    public void Demarrage_BaseVide_DemandeLePremierCompte()
    {
        var vm = new ConnexionViewModel(Fabrique());
        Assert.True(vm.PremierLancement);
        Assert.Equal([Profil.ChargeEtude, Profil.ChefEquipe], vm.Profils);
        Assert.Equal(Profil.ChargeEtude, vm.ProfilChoisi);
    }

    [Fact]
    public void CreerPremierCompte_MotsDePasseDifferents_Erreur()
    {
        var vm = new ConnexionViewModel(Fabrique())
        { Identifiant = "aya", NomComplet = "Kouassi Aya", MotDePasse = "Budget2027!", Confirmation = "Budget2028!" };
        vm.CreerPremierCompteCommand.Execute(null);
        Assert.Equal("Les deux mots de passe diffèrent.", vm.Erreur);
        Assert.True(vm.PremierLancement);
    }

    [Theory]
    [InlineData(Profil.ChargeEtude, false)]
    [InlineData(Profil.ChefEquipe, true)]
    public void CreerPremierCompte_ProfilChoisi_ConnecteDirectement(Profil profil, bool gereLePoste)
    {
        Session? session = null;
        var vm = new ConnexionViewModel(Fabrique())
        { Identifiant = "aya", NomComplet = "Kouassi Aya", MotDePasse = "Budget2027!", Confirmation = "Budget2027!", ProfilChoisi = profil };
        vm.Connecte += s => session = s;
        vm.CreerPremierCompteCommand.Execute(null);
        Assert.Null(vm.Erreur);
        Assert.Equal((profil, gereLePoste), (session!.Profil, session.GereLePoste));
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
        Assert.Equal(2027, vm.ExerciceChoisi!.ExerciceN1);
        Assert.Equal(["INPHB"], vm.Epns.Select(e => e.Code));
        Assert.False(vm.EstChefEquipe);
        Assert.Equal("Chargé d'étude", vm.LibelleProfil);
    }

    [Fact]
    public void OuvrirExercice_ChefEquipe_AjouteLExercice()
    {
        var vm = new AccueilViewModel(Fabrique("admin"), Dialogues);
        vm.OuvrirExerciceCommand.Execute(null);
        Assert.Equal([2028, 2027], vm.Exercices.Select(c => c.ExerciceN1));
        Assert.Equal(2028, vm.ExerciceChoisi!.ExerciceN1);
        Assert.Equal(["ENSEA", "INPHB"], vm.Epns.Select(e => e.Code));
    }

    [Fact]
    public void ChargeEtude_AjouteSonEpn_EtLeVoitDansSaListe()
    {
        var vm = new AccueilViewModel(Fabrique("aya"), Dialogues)
        { NouveauCodeSection = "335", NouveauLibelleSection = "Santé", NouveauCode = "CHU-T", NouveauNom = "CHU de Treichville" };
        vm.AjouterEpnCommand.Execute(null);
        Assert.Null(vm.Erreur);
        Assert.Equal(["CHU-T", "INPHB"], vm.Epns.Select(e => e.Code).OrderBy(x => x));
    }

    [Fact]
    public void ChefEquipe_LibelleDuProfil()
    {
        var vm = new AccueilViewModel(Fabrique("admin"), Dialogues);
        Assert.True(vm.EstChefEquipe);
        Assert.Equal("Chef d'équipe", vm.LibelleProfil);
    }

    [Fact]
    public void AjouterEpn_ChefEquipe_ApparaitDansLaListe()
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
        Assert.Equal((ExerciceId, Inphb), ouvert);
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
