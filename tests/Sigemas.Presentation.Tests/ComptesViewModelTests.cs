using Sigemas.Donnees.Entites;
using Sigemas.Presentation.ViewModels;

namespace Sigemas.Presentation.Tests;

/// <summary>Chef d'équipe : comptes des chargés d'étude et chefs d'équipe, rattachement et affectation des EPN (consolidation chez le chef).</summary>
public class ComptesViewModelTests : BaseEcran
{
    private ComptesViewModel Vm(string qui = "admin") => new(Fabrique(qui), Dialogues, () => { });

    [Fact]
    public void Liste_ComptesDuPosteEtChefs()
    {
        var vm = Vm();
        Assert.Equal(["admin", "aya", "chef"], vm.Comptes.Select(c => c.Identifiant));
        Assert.Equal(["admin", "chef"], vm.Chefs.Select(c => c.Identifiant));
        Assert.Equal(["ENSEA", "INPHB"], vm.EpnConnus);
    }

    [Fact]
    public void Creer_ChargeEtudeRattacheAuChefPuisAffecterQuatreEpn()
    {
        var vm = Vm();
        vm.NouvelIdentifiant = "konan";
        vm.NouveauNom = "Konan Yao";
        vm.NouveauProfil = Profil.ChargeEtude;
        vm.NouveauChef = vm.Chefs.Single(c => c.Identifiant == "chef");
        vm.NouveauMotDePasse = "Budget2027!";
        vm.CreerCommand.Execute(null);
        Assert.Null(vm.Erreur);
        Assert.Equal("Compte konan créé.", vm.Information);
        Assert.Equal("konan", vm.CompteChoisi?.Identifiant);

        foreach (var code in new[] { "ENSEA", "inphb", "CHU-YOP", "OIPR" })
        {
            vm.CodeEpn = code;
            vm.AffecterCommand.Execute(null);
        }
        Assert.Equal(["CHU-YOP", "ENSEA", "INPHB", "OIPR"], vm.CompteChoisi!.Epn);
        Assert.Equal("chef", vm.CompteChoisi.ChefEquipe);

        vm.CodeEpn = "OIPR";
        vm.DesaffecterCommand.Execute(null);
        Assert.Equal(["CHU-YOP", "ENSEA", "INPHB"], vm.CompteChoisi!.Epn);
    }

    [Fact]
    public void Desactiver_ApresConfirmation()
    {
        var vm = Vm();
        vm.CompteChoisi = vm.Comptes.Single(c => c.Identifiant == "aya");
        Dialogues.Reponse = true;
        vm.DesactiverCommand.Execute(null);
        Assert.False(vm.CompteChoisi!.Actif);
        vm.ReactiverCommand.Execute(null);
        Assert.True(vm.CompteChoisi!.Actif);
    }

    [Fact]
    public void ReinitialiserMotDePasse()
    {
        var vm = Vm();
        vm.CompteChoisi = vm.Comptes.Single(c => c.Identifiant == "aya");
        Dialogues.Textes.Enqueue("Nouveau2027!");
        vm.ReinitialiserMotDePasseCommand.Execute(null);
        Assert.Null(vm.Erreur);
        Assert.Equal("Mot de passe de aya réinitialisé.", vm.Information);
    }

    [Fact]
    public void ParUnChargeEtude_Refuse()
    {
        var vm = Vm("aya");
        vm.NouvelIdentifiant = "x";
        vm.NouveauNom = "X";
        vm.NouveauMotDePasse = "Budget2027!";
        vm.CreerCommand.Execute(null);
        Assert.NotNull(vm.Erreur);
    }

    [Fact]
    public void Accueil_OuvreLesComptesPourLeChefDEquipe()
    {
        var vm = new AccueilViewModel(Fabrique("admin"), Dialogues);
        var ouvert = false;
        vm.ComptesOuverts += () => ouvert = true;
        vm.OuvrirComptesCommand.Execute(null);
        Assert.True(ouvert);
    }
}
