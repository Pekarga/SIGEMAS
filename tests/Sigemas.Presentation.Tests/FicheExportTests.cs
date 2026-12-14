using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees.Entites;
using Sigemas.Presentation.ViewModels;

namespace Sigemas.Presentation.Tests;

/// <summary>Lot L3 : saisie du budget et des compléments dans l'onglet Fiche, exports Excel et PDF.</summary>
public class FicheExportTests : BaseEcran
{
    private FicheViewModel Vm(string qui = "chef") => new(Fabrique(qui), Dialogues, ExerciceId, Inphb);

    private static void Choisir(FicheViewModel vm, string code) => vm.LigneChoisie = vm.Lignes.First(l => l.Compte.Cle.Code == code);

    [Fact]
    public void ChoisirLigne_RemplitLeFormulaireBudget()
    {
        var vm = Vm();
        Choisir(vm, "661100");
        vm.BudgetActuel = "1 250 000";
        vm.BudgetAjustement = "-50 000";
        vm.BudgetObservation = "Départs";
        vm.EnregistrerBudgetCommand.Execute(null);
        Assert.Null(vm.Erreur);
        var l = vm.Lignes.First(x => x.Compte.Cle.Code == "661100");
        Assert.Equal((1_250_000m, -50_000m, "Départs"), (l.Actuel, l.Ajustement, l.Observation));
        Assert.Equal("661100", vm.LigneChoisie?.Compte.Cle.Code);
        Assert.Equal("1 250 000", vm.BudgetActuel.Replace(' ', ' ').Replace(' ', ' '));
    }

    [Fact]
    public void EnregistrerBudget_ChampVide_Zero()
    {
        var vm = Vm();
        Choisir(vm, "661100");
        vm.BudgetVote = "";
        vm.BudgetActuel = "10";
        vm.EnregistrerBudgetCommand.Execute(null);
        Assert.Null(vm.Erreur);
    }

    [Fact]
    public void EnregistrerBudget_MontantIllisible_Erreur()
    {
        var vm = Vm();
        Choisir(vm, "661100");
        vm.BudgetActuel = "12.5";
        vm.EnregistrerBudgetCommand.Execute(null);
        Assert.Equal("Budget actuel : montant illisible (12.5).", vm.Erreur);
    }

    [Fact]
    public void EnregistrerBudget_SansLigne_Erreur()
    {
        var vm = Vm();
        vm.LigneChoisie = null;
        vm.EnregistrerBudgetCommand.Execute(null);
        Assert.Equal("Choisissez d'abord un compte dans la fiche.", vm.Erreur);
    }

    [Fact]
    public void ChargeEtude_NePeutPasAjuster()
    {
        Assert.False(Vm("aya").PeutAjuster);
        Assert.True(Vm("chef").PeutAjuster);
    }

    [Fact]
    public void Historique_CinqAnneesProposees_EtEnregistrees()
    {
        var vm = Vm("aya");
        Assert.Equal([2021, 2022, 2023, 2024, 2025], vm.Historique.Select(h => h.Annee));
        vm.Historique[0].BudgetFinal = "3 039 540 585";
        vm.Historique[0].Execution = "3 028 855 130";
        vm.Evenements = "Transfert de 12 agents";
        vm.Commentaire = "Conforme au cadrage";
        vm.EnregistrerComplementsCommand.Execute(null);
        Assert.Null(vm.Erreur);
        var relu = Vm("aya");
        Assert.Equal(("Transfert de 12 agents", "Conforme au cadrage"), (relu.Evenements, relu.Commentaire));
        Assert.Equal("10 685 455", relu.Historique[0].Disponible.Replace(' ', ' ').Replace(' ', ' '));
        Assert.Equal("", relu.Historique[1].BudgetFinal);
    }

    [Fact]
    public void ExporterExcel_EcritLeFichierEtJournalise()
    {
        var vm = Vm("aya");
        Dialogues.Emplacement = Path.Combine(Path.GetTempPath(), $"fiche-{Guid.NewGuid():N}.xlsx");
        vm.ExporterExcelCommand.Execute(null);
        Assert.Null(vm.Erreur);
        Assert.Equal("Fiche_INPHB_2027.xlsx", Dialogues.NomPropose);
        Assert.True(new FileInfo(Dialogues.Emplacement).Length > 0);
        Assert.Contains("Fiche exportée", vm.Information);
        using var db = Fabrique("admin").Ouvrir();
        Assert.Contains(db.Journal.AsNoTracking().ToList(), j => j.Action == ActionJournal.Export && j.CodeEpn == "INPHB");
        File.Delete(Dialogues.Emplacement);
    }

    [Fact]
    public void ExporterPdf_EcritUnPdf()
    {
        var vm = Vm("aya");
        Dialogues.Emplacement = Path.Combine(Path.GetTempPath(), $"fiche-{Guid.NewGuid():N}.pdf");
        vm.ExporterPdfCommand.Execute(null);
        Assert.Null(vm.Erreur);
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(File.ReadAllBytes(Dialogues.Emplacement)[..4]));
        File.Delete(Dialogues.Emplacement);
    }

    [Fact]
    public void ExporterPdf_AnnulationDuDialogue_RienNEstEcrit()
    {
        var vm = Vm("aya");
        Dialogues.Emplacement = null;
        vm.ExporterPdfCommand.Execute(null);
        Assert.Null(vm.Erreur);
        Assert.Null(vm.Information);
    }

    [Fact]
    public void Exporter_FichierVerrouille_MessageClair()
    {
        var vm = Vm("aya");
        Dialogues.Emplacement = Path.Combine(Path.GetTempPath(), $"fiche-{Guid.NewGuid():N}.xlsx");
        using (new FileStream(Dialogues.Emplacement, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            vm.ExporterExcelCommand.Execute(null);
        Assert.Equal("Impossible d'écrire le fichier : il est peut-être ouvert dans un autre programme.", vm.Erreur);
        File.Delete(Dialogues.Emplacement);
    }
}
