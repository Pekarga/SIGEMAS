using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Securite;
using Sigemas.Presentation.ViewModels;

namespace Sigemas.Presentation.Tests;

public class EditionPremierLancementTests() : BaseEcran(avecDonnees: false)
{
    [Fact]
    public void EditionChargeEtude_PremierCompte_ChargeEtudeSeulement()
    {
        var vm = new ConnexionViewModel(Fabrique(), Edition.ChargeEtude);
        Assert.Equal([Profil.ChargeEtude], vm.Profils);
        Assert.False(vm.ChoixDuProfil);
        vm.ProfilChoisi = Profil.ChefEquipe;
        (vm.Identifiant, vm.NomComplet, vm.MotDePasse, vm.Confirmation) = ("aya", "Kouassi Aya", Mdp, Mdp);
        vm.CreerPremierCompteCommand.Execute(null);
        Assert.Equal("Cette version de SIGEMAS est réservée aux chargés d'étude.", vm.Erreur);
        Assert.True(vm.PremierLancement);
    }

    [Fact]
    public void EditionChefEquipe_PremierCompte_LesDeuxProfils()
    {
        var vm = new ConnexionViewModel(Fabrique(), Edition.ChefEquipe);
        Assert.Equal([Profil.ChargeEtude, Profil.ChefEquipe], vm.Profils);
        Assert.True(vm.ChoixDuProfil);
    }
}

public class EditionTests : BaseEcran
{
    [Fact]
    public void EditionChargeEtude_CompteChefEquipe_Refuse()
    {
        var f = Fabrique();
        Session? session = null;
        var vm = new ConnexionViewModel(f, Edition.ChargeEtude) { Identifiant = "chef", MotDePasse = Mdp };
        vm.Connecte += s => session = s;
        vm.ConnecterCommand.Execute(null);
        Assert.Equal("Ce compte est un compte de chef d'équipe : utilisez la version chef d'équipe de SIGEMAS.", vm.Erreur);
        Assert.Null(session);
        Assert.Null(f.Session);
    }

    [Fact]
    public void EditionChargeEtude_CompteChargeEtude_Connecte()
    {
        var f = Fabrique();
        var vm = new ConnexionViewModel(f, Edition.ChargeEtude) { Identifiant = "aya", MotDePasse = Mdp };
        vm.ConnecterCommand.Execute(null);
        Assert.Null(vm.Erreur);
        Assert.Equal("aya", f.Session?.Identifiant);
    }

    [Fact]
    public void Libelles()
    {
        Assert.Equal("chargé d'étude", EditionApplication.Libelle(Edition.ChargeEtude));
        Assert.Equal("chef d'équipe", EditionApplication.Libelle(Edition.ChefEquipe));
        Assert.Equal(Edition.ChefEquipe, EditionApplication.Courante);
        Assert.Equal($"Version {VersionApplication.Numero} · chef d'équipe", VersionApplication.Texte);
    }
}
