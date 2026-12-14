using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees.Entites;
using Sigemas.Imports;
using Sigemas.Noyau;
using Sigemas.Presentation.ViewModels;

namespace Sigemas.Presentation.Tests;

public class ImportViewModelTests : BaseEcran
{
    private ImportViewModel Vm(string qui = "aya") => new(Fabrique(qui), Dialogues, ExerciceId, Inphb);

    private string Classeur(decimal actuel = 1_000m)
    {
        using var wb = new XLWorkbook();
        var f = wb.AddWorksheet("OIPR_BP_2027");
        f.Cell("C7").Value = "Budget voté 2026";
        f.Cell("D7").Value = "Budget actuel 2026";
        f.Cell("A13").Value = "661100";
        f.Cell("B13").Value = "Fonctionnaires de catégorie A";
        f.Cell("C13").Value = 900;
        f.Cell("D13").Value = actuel;
        f.Cell("E13").Value = 400;
        f.Cell("A14").Value = "999999";
        f.Cell("D14").Value = 5;
        var chemin = Path.Combine(Path.GetTempPath(), $"import-{Guid.NewGuid():N}.xlsx");
        wb.SaveAs(chemin);
        return chemin;
    }

    [Fact]
    public void ChoisirFichier_AnalyseAutomatique_AvecCorrespondancesParDefaut()
    {
        var vm = Vm();
        Dialogues.Fichier = Classeur();
        vm.ChoisirFichierCommand.Execute(null);
        Assert.Null(vm.Erreur);
        Assert.Equal(["Budget voté N", "Budget actuel N", "Exécution"], vm.Colonnes.Select(c => c.Libelle));
        Assert.Equal([3, 4, 5], vm.Colonnes.Select(c => c.Colonne?.Numero));
        Assert.NotNull(vm.Analyse);
        Assert.Equal((1, 1), (vm.Analyse!.LignesRetenues, vm.Analyse.LignesRejetees));
        Assert.Contains("1 ligne retenue, 1 rejetée", vm.Resume);
    }

    [Fact]
    public void ChangerDeType_ProposeLesColonnesDeLaSolde()
    {
        var vm = Vm();
        vm.Type = TypeImport.Solde;
        Assert.Equal(5, vm.Colonnes.Count);
        Assert.Equal("Transfert de solde", vm.Colonnes[0].Libelle);
    }

    [Fact]
    public void Integrer_SansAnalyse_Erreur()
    {
        var vm = Vm();
        vm.IntegrerCommand.Execute(null);
        Assert.Equal("Choisissez d'abord un fichier et vérifiez son contenu.", vm.Erreur);
    }

    [Fact]
    public void Integrer_Ok_MessageEtBudgetMisAJour()
    {
        var vm = Vm();
        Dialogues.Fichier = Classeur(1_234m);
        vm.ChoisirFichierCommand.Execute(null);
        vm.IntegrerCommand.Execute(null);
        Assert.Null(vm.Erreur);
        Assert.StartsWith("Import terminé", vm.Information);
        using var db = Fabrique("admin").Ouvrir();
        Assert.Equal(1_234m, db.LignesBudget.AsNoTracking().Single(l => l.EpnId == Inphb && l.Code == "661100").Actuel);
    }

    [Fact]
    public void Integrer_DejaImporte_DemandeConfirmation()
    {
        var vm = Vm();
        Dialogues.Fichier = Classeur();
        vm.ChoisirFichierCommand.Execute(null);
        vm.IntegrerCommand.Execute(null);
        vm.ChoisirFichierCommand.Execute(null);
        Assert.NotNull(vm.Analyse!.DejaImporte);
        Dialogues.Reponse = false;
        vm.IntegrerCommand.Execute(null);
        Assert.Null(vm.Information);
        using var db = Fabrique("admin").Ouvrir();
        Assert.Equal(1, db.FichiersImportes.AsNoTracking().Count());
    }

    [Fact]
    public void ChangerDeColonne_RelanceLAnalyse()
    {
        var vm = Vm();
        Dialogues.Fichier = Classeur();
        vm.ChoisirFichierCommand.Execute(null);
        vm.Colonnes[1].Colonne = null;
        Assert.False(vm.Analyse!.TotauxRetenus.ContainsKey(Donnee.Actuel));
    }

    [Fact]
    public void ProjetEpn_Propose_EtAccepteWord()
    {
        var vm = Vm();
        Assert.Contains(vm.Types, t => t.Key == TypeImport.ProjetEpn && t.Value == "Projet de masse salariale de l'EPN (Excel, PDF ou Word)");
        vm.Type = TypeImport.ProjetEpn;
        Assert.Equal(["Projet de l'EPN (N+1)"], vm.Colonnes.Select(c => c.Libelle));
        vm.ChoisirFichierCommand.Execute(null);
        Assert.Contains("*.docx", Dialogues.DernierFiltre);
    }

    [Fact]
    public void ProjetEpn_Integrer_RemplitLaDemande()
    {
        using var wb = new XLWorkbook();
        var f = wb.AddWorksheet("PROJET 2027");
        f.Cell("C7").Value = "Budget actuel 2026";
        f.Cell("D7").Value = "Projet 2027";
        f.Cell("A13").Value = "661100";
        f.Cell("C13").Value = 900;
        f.Cell("D13").Value = 1_500;
        var chemin = Path.Combine(Path.GetTempPath(), $"projet-{Guid.NewGuid():N}.xlsx");
        wb.SaveAs(chemin);
        var vm = Vm();
        vm.Type = TypeImport.ProjetEpn;
        Dialogues.Fichier = chemin;
        vm.ChoisirFichierCommand.Execute(null);
        Assert.Equal(4, vm.Colonnes[0].Colonne?.Numero);
        vm.IntegrerCommand.Execute(null);
        Assert.Null(vm.Erreur);
        using var db = Fabrique("admin").Ouvrir();
        var l = db.LignesBudget.AsNoTracking().Single(l => l.EpnId == Inphb && l.Code == "661100");
        Assert.Equal((1_500m, 0m), (l.Demande, l.Actuel));
    }

    [Fact]
    public void AccueilAdmin_ImporterGrille()
    {
        using var wb = new XLWorkbook();
        var f = wb.AddWorksheet("Grille");
        string[] grades = ["A7", "A6", "B3"];
        for (var i = 0; i < 3; i++) { f.Cell(1, 1 + i).Value = grades[i]; f.Cell(2, 1 + i).Value = 1000 + i; }
        var chemin = Path.Combine(Path.GetTempPath(), $"grille-{Guid.NewGuid():N}.xlsx");
        wb.SaveAs(chemin);
        Dialogues.Fichier = chemin;
        Dialogues.Textes.Enqueue("Statut général");
        var vm = new AccueilViewModel(Fabrique("admin"), Dialogues);
        vm.ImporterGrilleCommand.Execute(null);
        Assert.Null(vm.Erreur);
        Assert.Equal("Grille « Statut général » importée : 3 indices.", vm.Information);
    }
}
