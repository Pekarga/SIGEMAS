using Sigemas.Donnees.Entites;
using Sigemas.Presentation.ViewModels;

namespace Sigemas.Presentation.Tests;

/// <summary>Le chef d'équipe (ou le chargé d'étude pour ses EPN) renseigne les EPN : ajout, modification, suppression d'un EPN vide.</summary>
public class GestionEpnTests : BaseEcran
{
    private AccueilViewModel Admin() => new(Fabrique("admin"), Dialogues);

    [Fact]
    public void ModifierEpnChoisi_RemplitLeFormulaire()
    {
        var vm = Admin();
        vm.EpnChoisi = vm.Epns.Single(e => e.Code == "INPHB");
        vm.ModifierEpnChoisiCommand.Execute(null);
        Assert.True(vm.EnModification);
        Assert.Equal(("INPHB", "INPHB", "333"), (vm.NouveauCode, vm.NouveauSigle, vm.NouveauCodeSection));
        Assert.False(string.IsNullOrEmpty(vm.NouveauNom));
    }

    [Fact]
    public void EnregistrerModifications_MetAJourLaListe()
    {
        var vm = Admin();
        vm.EpnChoisi = vm.Epns.Single(e => e.Code == "INPHB");
        vm.ModifierEpnChoisiCommand.Execute(null);
        vm.NouveauNom = "Institut national polytechnique Félix Houphouët-Boigny";
        vm.NouveauType = TypeEpn.EPIC;
        vm.NouveauChargeEtude = "Kouassi Aya";
        vm.EnregistrerModificationsCommand.Execute(null);
        Assert.Null(vm.Erreur);
        Assert.False(vm.EnModification);
        var epn = vm.Epns.Single(e => e.Code == "INPHB");
        Assert.Equal(("Institut national polytechnique Félix Houphouët-Boigny", TypeEpn.EPIC, "Kouassi Aya"), (epn.Nom, epn.Type, epn.ChargeEtude));
    }

    [Fact]
    public void AnnulerModification_ViderLeFormulaire()
    {
        var vm = Admin();
        vm.EpnChoisi = vm.Epns.First();
        vm.ModifierEpnChoisiCommand.Execute(null);
        vm.AnnulerModificationCommand.Execute(null);
        Assert.False(vm.EnModification);
        Assert.Equal("", vm.NouveauCode);
    }

    [Fact]
    public void SupprimerEpnChoisi_AvecAgent_MessageClair()
    {
        var vm = Admin();
        vm.EpnChoisi = vm.Epns.Single(e => e.Code == "INPHB");
        vm.SupprimerEpnChoisiCommand.Execute(null);
        Assert.Equal("L'EPN INPHB a déjà des agents ou des saisies : il ne peut pas être supprimé.", vm.Erreur);
    }

    [Fact]
    public void SupprimerEpnChoisi_EpnVide_DisparaitDeLaListe()
    {
        var vm = Admin();
        vm.NouveauCodeSection = "313"; vm.NouveauLibelleSection = "Santé"; vm.NouveauCode = "CHU-T"; vm.NouveauNom = "CHU de Treichville";
        vm.AjouterEpnCommand.Execute(null);
        vm.EpnChoisi = vm.Epns.Single(e => e.Code == "CHU-T");
        vm.SupprimerEpnChoisiCommand.Execute(null);
        Assert.Null(vm.Erreur);
        Assert.DoesNotContain(vm.Epns, e => e.Code == "CHU-T");
    }

    [Fact]
    public void SupprimerEpnChoisi_RefusDeConfirmation_RienNeChange()
    {
        var vm = Admin();
        vm.NouveauCodeSection = "313"; vm.NouveauLibelleSection = "Santé"; vm.NouveauCode = "CHU-T"; vm.NouveauNom = "CHU de Treichville";
        vm.AjouterEpnCommand.Execute(null);
        vm.EpnChoisi = vm.Epns.Single(e => e.Code == "CHU-T");
        Dialogues.Reponse = false;
        vm.SupprimerEpnChoisiCommand.Execute(null);
        Assert.Contains(vm.Epns, e => e.Code == "CHU-T");
    }

    [Fact]
    public void AjouterEpn_AvecChargeEtude()
    {
        var vm = Admin();
        vm.NouveauCodeSection = "313"; vm.NouveauLibelleSection = "Santé"; vm.NouveauCode = "CHU-T"; vm.NouveauNom = "CHU de Treichville";
        vm.NouveauChargeEtude = "Kouassi Aya";
        vm.AjouterEpnCommand.Execute(null);
        Assert.Equal("Kouassi Aya", vm.Epns.Single(e => e.Code == "CHU-T").ChargeEtude);
    }
}
