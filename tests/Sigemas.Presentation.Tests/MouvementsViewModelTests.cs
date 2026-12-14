using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Services;
using Sigemas.Noyau;
using Sigemas.Noyau.Calcul;
using Sigemas.Presentation.ViewModels;

namespace Sigemas.Presentation.Tests;

public class MouvementsViewModelTests : BaseEcran
{
    private MouvementsViewModel Vm() => new(Fabrique("aya"), Dialogues, ExerciceId, Inphb);

    private static void Glissement(MouvementsViewModel vm)
    {
        var f = vm.Formulaire;
        f.Type = TypeMouvement.GlissementCategoriel;
        f.Agent = f.Agents.Single();
        f.DateEffet = new DateTime(2026, 7, 1);
        f.Categorie = Categorie.A;
        f.NouvelIndice = "1100";
    }

    private string Fichier(int octets)
    {
        var chemin = Path.Combine(Path.GetTempPath(), $"piece-{Guid.NewGuid():N}.pdf");
        File.WriteAllBytes(chemin, new byte[octets]);
        return chemin;
    }

    [Fact]
    public void Glissement_AgentChoisi_ApercuCalcule()
    {
        var vm = Vm();
        Glissement(vm);
        Assert.Equal(1050, int.Parse(vm.Formulaire.AncienIndice));
        Assert.Equal(Sens.Entree, vm.Formulaire.Sens);
        Assert.False(vm.Formulaire.SensModifiable);
        var attendu = MoteurCalcul.Calculer(new ChangementIndice(TypeMouvement.GlissementCategoriel, Sens.Entree, new(2026, 7, 1),
            Categorie.A, 1050, 1100, new Bulletin(300_000m, 30_000m, 400_000m)), ParametresExercice.Initiaux(2027));
        Assert.Equal($"Rappel N : {Format.Montant(attendu.Rappel.Total)} · Encours N+1 : {Format.Montant(attendu.Encours.Total)} · Total : {Format.Montant(attendu.Total.Total)}",
            vm.Apercu);
    }

    [Fact]
    public void Apercu_FormulaireIncomplet_Vide()
    {
        var vm = Vm();
        vm.Formulaire.Type = TypeMouvement.GlissementCategoriel;
        Assert.Null(vm.Apercu);
    }

    [Fact]
    public void Enregistrer_AjouteEnBrouillon()
    {
        var vm = Vm();
        Glissement(vm);
        vm.EnregistrerCommand.Execute(null);
        Assert.Null(vm.Erreur);
        var m = Assert.Single(vm.Mouvements);
        Assert.Equal((StatutMouvement.Brouillon, "KOUASSI Aya"), (m.Statut, m.NomAgent));
        Assert.Same(m, vm.MouvementChoisi);
    }

    [Fact]
    public void Enregistrer_ErreurMetier_MessageAfficheEtFormulaireGarde()
    {
        var vm = Vm();
        Glissement(vm);
        vm.Formulaire.Agent = null;
        vm.EnregistrerCommand.Execute(null);
        Assert.Equal("Choisissez l'agent concerné par ce mouvement.", vm.Erreur);
        Assert.Equal("1100", vm.Formulaire.NouvelIndice);
        Assert.Empty(vm.Mouvements);
    }

    [Fact]
    public void RecrutementContractuel_SalaireImpotEtTauxAT_CoutDuGuide()
    {
        var vm = Vm();
        var f = vm.Formulaire;
        f.Type = TypeMouvement.RecrutementContractuel;
        Assert.True(f.AvecContractuel);
        Assert.False(f.AvecIndice || f.AvecCompte);
        Assert.Equal(Sens.Entree, f.Sens);
        Assert.Equal("2", f.TauxAccidentTravail);
        f.DateEffet = new DateTime(2026, 7, 1);
        f.BrutImposable = "400 000";
        f.ImpotSalarie = "20 000";
        var m = Assert.IsType<RecrutementContractuel>(f.Construire());
        Assert.Equal((400_000m, 20_000m, 0.02m), (m.BrutImposable, m.ImpotSalarie, m.TauxAccidentTravail));
        vm.EnregistrerCommand.Execute(null);
        Assert.Null(vm.Erreur);
        var attendu = MoteurCalcul.Calculer(m, ParametresExercice.Initiaux(2027));
        Assert.Equal(attendu.Total.Total, Assert.Single(vm.Mouvements).Total);
    }

    [Fact]
    public void DepartContractuel_SensSortie()
    {
        var f = Vm().Formulaire;
        f.Type = TypeMouvement.DepartContractuel;
        Assert.Equal(Sens.Sortie, f.Sens);
        Assert.Equal("Départs de contractuels", LibellesMouvement.De(TypeMouvement.DepartContractuel));
    }

    [Fact]
    public void Forfait_CompteEtMontant()
    {
        var vm = Vm();
        var f = vm.Formulaire;
        f.Type = TypeMouvement.Arrieres;
        f.DateEffet = new DateTime(2027, 1, 1);
        f.CodeCompte = "669900";
        f.Montant = "1 000 000";
        f.Periode = Periode.Encours;
        Assert.True(f.AvecCompte);
        Assert.False(f.AvecIndice);
        vm.EnregistrerCommand.Execute(null);
        Assert.Equal(1_000_000m, Assert.Single(vm.Mouvements).Total);
    }

    [Fact]
    public void Retraite_BulletinDeLAgent()
    {
        var vm = Vm();
        var f = vm.Formulaire;
        f.Type = TypeMouvement.Retraite;
        f.Agent = f.Agents.Single();
        f.DateEffet = new DateTime(2026, 5, 10);
        Assert.Equal(Sens.Sortie, f.Sens);
        var m = (SituationAgent)f.Construire();
        Assert.Equal((Categorie.B, 300_000m, "663200"), (m.Categorie, m.Bulletin.SoldeBase, m.Indemnites.Single().CodeCompte));
    }

    [Fact]
    public void TransfertSolde_SensAuChoix()
    {
        var vm = Vm();
        vm.Formulaire.Type = TypeMouvement.TransfertSolde;
        Assert.True(vm.Formulaire.SensModifiable);
    }

    [Fact]
    public void JoindrePiece_PuisValider_StatutValide()
    {
        var vm = Vm();
        Glissement(vm);
        vm.EnregistrerCommand.Execute(null);
        Dialogues.Fichier = Fichier(10);
        vm.JoindrePieceCommand.Execute(null);
        vm.ValiderMouvementCommand.Execute(null);
        Assert.Null(vm.Erreur);
        Assert.Equal(StatutMouvement.Valide, Assert.Single(vm.Mouvements).Statut);
    }

    [Fact]
    public void JoindrePiece_FichierTropLourd_Refuse()
    {
        var vm = Vm();
        Glissement(vm);
        vm.EnregistrerCommand.Execute(null);
        Dialogues.Fichier = Fichier(20 * 1024 * 1024 + 1);
        vm.JoindrePieceCommand.Execute(null);
        Assert.Equal("La pièce dépasse 20 Mo.", vm.Erreur);
        Dialogues.Fichier = Fichier(0);
        vm.JoindrePieceCommand.Execute(null);
        Assert.Equal("La pièce justificative est vide.", vm.Erreur);
    }

    [Fact]
    public void Annuler_MotifDemande()
    {
        var vm = Vm();
        Glissement(vm);
        vm.EnregistrerCommand.Execute(null);
        Dialogues.Textes.Enqueue("Doublon");
        vm.AnnulerCommand.Execute(null);
        Assert.Equal(StatutMouvement.Annule, Assert.Single(vm.Mouvements).Statut);
    }

    [Fact]
    public void Annuler_DialogueAnnule_RienNeChange()
    {
        var vm = Vm();
        Glissement(vm);
        vm.EnregistrerCommand.Execute(null);
        vm.AnnulerCommand.Execute(null);
        Assert.Equal(StatutMouvement.Brouillon, Assert.Single(vm.Mouvements).Statut);
        Assert.Null(vm.Erreur);
    }

    [Fact]
    public void SansMouvementChoisi_ActionRefusee()
    {
        var vm = Vm();
        vm.ValiderMouvementCommand.Execute(null);
        Assert.Equal("Choisissez d'abord un mouvement dans la liste.", vm.Erreur);
    }
}

public class EspaceOngletsTests : BaseEcran
{
    [Fact]
    public void OngletMouvements_RelitLesAgents()
    {
        var accueil = new AccueilViewModel(Fabrique("aya"), Dialogues);
        EspaceEpnViewModel? espace = null;
        accueil.EpnOuvert += (c, e) => espace = new EspaceEpnViewModel(Fabrique("aya"), Dialogues, c, e, () => { });
        accueil.OuvrirEpnCommand.Execute(null);
        _ = espace!.Mouvements;
        var agents = espace.Agents;
        agents.NouveauCommand.Execute(null);
        (agents.Matricule, agents.Nom, agents.Indice, agents.SoldeBase, agents.Its, agents.BrutImposable) = ("9", "BAMBA Ali", "900", "100000", "0", "0");
        agents.EnregistrerCommand.Execute(null);
        espace.Onglet = 1;
        Assert.Equal(2, espace.Mouvements.Formulaire.Agents.Count);
    }
}
