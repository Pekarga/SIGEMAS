using Sigemas.Noyau;
using Sigemas.Presentation.ViewModels;

namespace Sigemas.Presentation.Tests;

public class AgentsViewModelTests : BaseEcran
{
    private AgentsViewModel Vm() => new(Fabrique("aya"), ExerciceId, Inphb);

    private static void Remplir(AgentsViewModel vm, string matricule)
    {
        vm.NouveauCommand.Execute(null);
        vm.Matricule = matricule;
        vm.Nom = "ADOU Marie";
        vm.Categorie = Categorie.A;
        vm.Indice = "1200";
        vm.SoldeBase = "350 000";
        vm.Its = "40 000";
        vm.BrutImposable = "450 000";
    }

    [Fact]
    public void Charger_ListeLesAgentsDeLEpn()
        => Assert.Equal(["AUTO-001"], Vm().Agents.Select(a => a.Matricule));

    [Fact]
    public void Nouveau_PuisEnregistrer_AjouteALaListe()
    {
        var vm = Vm();
        Remplir(vm, "400001A");
        vm.AjouterIndemniteCommand.Execute(null);
        vm.Indemnites[0].Code = "663300";
        vm.Indemnites[0].Montant = "25 000";
        vm.EnregistrerCommand.Execute(null);
        Assert.Null(vm.Erreur);
        Assert.Equal(["ADOU Marie", "KOUASSI Aya"], vm.Agents.Select(a => a.Nom));
        var a = vm.Agents.First();
        Assert.Equal((1200, 350_000m, 25_000m), (a.Indice, a.SoldeBase, a.Indemnites.Single().Montant));
        Assert.Same(a, vm.AgentChoisi);
    }

    [Fact]
    public void Choisir_RemplitLeFormulaire()
    {
        var vm = Vm();
        vm.AgentChoisi = vm.Agents.Single();
        Assert.Equal(("AUTO-001", "1050", "300 000"), (vm.Matricule, vm.Indice, vm.SoldeBase.Replace(' ', ' ').Replace(' ', ' ')));
        Assert.Equal("663200", vm.Indemnites.Single().Code);
    }

    [Fact]
    public void Modifier_AgentChoisi_MiseAJour()
    {
        var vm = Vm();
        vm.AgentChoisi = vm.Agents.Single();
        vm.Indice = "1100";
        vm.EnregistrerCommand.Execute(null);
        Assert.Equal(1100, Vm().Agents.Single().Indice);
    }

    [Fact]
    public void Enregistrer_MontantIllisible_Erreur()
    {
        var vm = Vm();
        Remplir(vm, "400002B");
        vm.SoldeBase = "douze";
        vm.EnregistrerCommand.Execute(null);
        Assert.Equal("Solde de base : montant illisible (douze).", vm.Erreur);
        Assert.Single(vm.Agents);
    }

    [Fact]
    public void Enregistrer_MatriculeEnDouble_ErreurEtListeInchangee()
    {
        var vm = Vm();
        Remplir(vm, "AUTO-001");
        vm.EnregistrerCommand.Execute(null);
        Assert.Equal("Le matricule AUTO-001 existe déjà dans cet EPN.", vm.Erreur);
        Assert.Single(vm.Agents);
        Assert.Equal("ADOU Marie", vm.Nom);
    }

    [Fact]
    public void RetirerIndemnite()
    {
        var vm = Vm();
        vm.AgentChoisi = vm.Agents.Single();
        vm.RetirerIndemniteCommand.Execute(vm.Indemnites[0]);
        Assert.Empty(vm.Indemnites);
    }
}

public class EspaceEpnTests : BaseEcran
{
    [Fact]
    public void Espace_OngletAgents_SurLEpnOuvert()
    {
        var accueil = new AccueilViewModel(Fabrique("aya"), Dialogues);
        EspaceEpnViewModel? espace = null;
        accueil.EpnOuvert += (c, e) => espace = new EspaceEpnViewModel(Fabrique("aya"), Dialogues, c, e, () => { });
        accueil.OuvrirEpnCommand.Execute(null);
        Assert.Equal(["AUTO-001"], espace!.Agents.Agents.Select(a => a.Matricule));
    }
}
