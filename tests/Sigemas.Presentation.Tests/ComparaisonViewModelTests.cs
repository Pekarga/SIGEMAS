using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Services;
using Sigemas.Noyau;
using Sigemas.Presentation.ViewModels;

namespace Sigemas.Presentation.Tests;

/// <summary>Lot L6 : comparaison des exercices et clôture depuis l'accueil.</summary>
public class ComparaisonViewModelTests : BaseEcran, IDisposable
{
    private readonly string _dossier = Directory.CreateTempSubdirectory("sigemas-l6-").FullName;

    void IDisposable.Dispose()
    {
        Directory.Delete(_dossier, true);
        Dispose();
    }

    private int Ouvrir2028()
    {
        using var db = Fabrique("admin").Ouvrir();
        var budget = new ServiceBudget(db);
        budget.EnregistrerLigne(ExerciceId, Inphb, CleCompte.Permanent("661100"), 0m, 1_000_000m, 0m, 0m, 0m, null);
        budget.EnregistrerLigne(ExerciceId, Ensea, CleCompte.Permanent("661100"), 0m, 400_000m, 0m, 0m, 0m, null);
        var n2028 = new ServiceExercice(db).Ouvrir(2028).Id;
        var epns = db.Epns.AsNoTracking().Where(e => e.ExerciceId == n2028).ToDictionary(e => e.Code, e => e.Id);
        budget.EnregistrerLigne(n2028, epns["INPHB"], CleCompte.Permanent("661100"), 0m, 1_100_000m, 0m, 0m, 0m, null);
        budget.EnregistrerLigne(n2028, epns["ENSEA"], CleCompte.Permanent("661100"), 0m, 400_000m, 0m, 0m, 0m, null);
        return n2028;
    }

    [Fact]
    public void SansAutreExercice_RienAComparer()
    {
        var vm = new ComparaisonViewModel(Fabrique("admin"), Dialogues, ExerciceId);
        Assert.Empty(vm.References);
        vm.ComparerCommand.Execute(null);
        Assert.Equal("Aucun autre exercice à comparer.", vm.Erreur);
    }

    [Fact]
    public void ReferenceParDefaut_ExercicePrecedent_EtComparaisonParEpn()
    {
        var n2028 = Ouvrir2028();
        var vm = new ComparaisonViewModel(Fabrique("admin"), Dialogues, n2028);
        Assert.Equal(2027, vm.ReferenceChoisie?.ExerciceN1);
        Assert.Equal(["Par EPN", "Par ministère", "Par compte"], vm.Axes.Select(a => a.Libelle));
        vm.ComparerCommand.Execute(null);

        Assert.Null(vm.Erreur);
        Assert.Equal(["ENSEA", "INPHB"], vm.Lignes.Select(l => l.Cle));
        Assert.Equal(["0,0 %", "+10,0 %"], vm.Lignes.Select(l => l.Pourcentage));
        Assert.Equal(vm.Lignes[0].ProjetA, vm.Lignes[0].ProjetB);
        Assert.False(vm.Lignes[1].Depasse);
        Assert.Contains("+7,1 %", vm.Total);
        Assert.Contains("2027", vm.Titre);
    }

    [Fact]
    public void Filtre_LimiteAUnEpn_EtAxeMinistere()
    {
        var vm = new ComparaisonViewModel(Fabrique("admin"), Dialogues, Ouvrir2028());
        vm.Filtre = "INPHB";
        vm.ComparerCommand.Execute(null);
        Assert.Equal(["INPHB"], vm.Lignes.Select(l => l.Cle));
        vm.Filtre = "";
        vm.AxeChoisi = vm.Axes[1];
        vm.ComparerCommand.Execute(null);
        Assert.Equal(["333"], vm.Lignes.Select(l => l.Cle));
    }

    [Fact]
    public void Perimetre_ChargeEtudeNeVoitQueSesEpn()
    {
        var n2028 = Ouvrir2028();
        var vm = new ComparaisonViewModel(Fabrique("aya"), Dialogues, n2028);
        vm.ComparerCommand.Execute(null);
        Assert.Equal(["INPHB"], vm.Lignes.Select(l => l.Cle));
    }

    [Fact]
    public void ExporterExcel_EcritEtJournalise()
    {
        var vm = new ComparaisonViewModel(Fabrique("admin"), Dialogues, Ouvrir2028());
        Dialogues.Emplacement = Path.Combine(_dossier, "cmp.xlsx");
        vm.ExporterExcelCommand.Execute(null);

        Assert.Null(vm.Erreur);
        Assert.Equal("Comparaison_2027_2028_EPN.xlsx", Dialogues.NomPropose);
        using var wb = new XLWorkbook(Dialogues.Emplacement);
        Assert.Contains("COMPARAISON DES EXERCICES 2027 ET 2028", wb.Worksheet(1).Cell(4, 1).GetString());
        Assert.Contains("Comparaison exportée", vm.Information);
        using var db = Fabrique("admin").Ouvrir();
        Assert.Single(db.Journal.AsNoTracking().Where(j => j.TypeObjet == "Comparaison").ToList());
    }

    [Fact]
    public void ExporterPdf_AnnulationNEcritRien()
    {
        var vm = new ComparaisonViewModel(Fabrique("admin"), Dialogues, Ouvrir2028());
        Dialogues.Emplacement = null;
        vm.ExporterPdfCommand.Execute(null);
        Assert.Null(vm.Erreur);
        Assert.Null(vm.Information);
    }

    [Fact]
    public void Accueil_ProposeLaComparaisonDeLExerciceChoisi()
    {
        var vm = new AccueilViewModel(Fabrique("admin"), Dialogues);
        Assert.NotNull(vm.Comparaison);
    }

    [Fact]
    public void Accueil_CloturerApresConfirmation_FigeLesFiches()
    {
        var vm = new AccueilViewModel(Fabrique("admin"), Dialogues);
        Dialogues.Reponse = true;
        vm.CloturerExerciceCommand.Execute(null);

        Assert.Null(vm.Erreur);
        Assert.Contains("2027", Dialogues.DerniereQuestion);
        Assert.Equal(StatutExercice.Clos, vm.ExerciceChoisi?.Statut);
        Assert.Equal("Exercice 2027 clôturé : 2 fiche(s) figée(s).", vm.Information);
        using var db = Fabrique("admin").Ouvrir();
        Assert.Equal(2, db.FichesFigees.Count());
    }

    [Fact]
    public void Accueil_CloturerRefusee_RienNeChange()
    {
        var vm = new AccueilViewModel(Fabrique("admin"), Dialogues);
        Dialogues.Reponse = false;
        vm.CloturerExerciceCommand.Execute(null);
        using var db = Fabrique("admin").Ouvrir();
        Assert.Equal(StatutExercice.Ouvert, db.Exercices.Single().Statut);
    }

    [Fact]
    public void Accueil_CloturerParUnChargeEtude_Refuse()
    {
        var vm = new AccueilViewModel(Fabrique("aya"), Dialogues);
        vm.CloturerExerciceCommand.Execute(null);
        Assert.NotNull(vm.Erreur);
        using var db = Fabrique("admin").Ouvrir();
        Assert.Equal(StatutExercice.Ouvert, db.Exercices.Single().Statut);
    }

    [Fact]
    public void Accueil_CloturerPrevientDesFichesNonValidees()
    {
        var vm = new AccueilViewModel(Fabrique("admin"), Dialogues);
        Dialogues.Reponse = false;
        vm.CloturerExerciceCommand.Execute(null);
        Assert.Contains("2 fiche(s) non validée(s), figée(s) en l'état : ENSEA, INPHB.", Dialogues.DerniereQuestion);
    }

    [Fact]
    public void Accueil_CloturerUnExerciceDejaClos_Refuse()
    {
        var vm = new AccueilViewModel(Fabrique("admin"), Dialogues);
        vm.CloturerExerciceCommand.Execute(null);
        vm.Information = null;
        vm.CloturerExerciceCommand.Execute(null);
        Assert.Equal("L'exercice 2027 est déjà clôturé.", vm.Erreur);
        Assert.Null(vm.Information);
    }
}
