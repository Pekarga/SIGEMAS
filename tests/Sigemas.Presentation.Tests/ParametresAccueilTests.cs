using Sigemas.Presentation.ViewModels;

namespace Sigemas.Presentation.Tests;

/// <summary>Guide DCB : mois de référence de l'exécution réglés par exercice depuis l'accueil.</summary>
public class ParametresAccueilTests : BaseEcran
{
    [Fact]
    public void Accueil_AfficheLesParametresDeLExercice()
    {
        var vm = new AccueilViewModel(Fabrique("admin"), Dialogues);
        Assert.Equal(6, vm.MoisReference);
        Assert.Equal([5, 6], vm.MoisReferencePossibles);
    }

    [Fact]
    public void Accueil_EnregistrerParametres_ModifieLExercice()
    {
        var vm = new AccueilViewModel(Fabrique("admin"), Dialogues);
        vm.MoisReference = 5;
        vm.EnregistrerParametresCommand.Execute(null);

        Assert.Null(vm.Erreur);
        Assert.Equal("Paramètres de l'exercice 2027 enregistrés : exécution au 31/05/2026.", vm.Information);
        using var db = Fabrique("admin").Ouvrir();
        var p = db.Exercices.Single().Parametres;
        Assert.Equal(5, p.MoisReference);
    }

    [Fact]
    public void Accueil_EnregistrerParametresParUnChargeEtudeSurSonPoste()
    {
        var vm = new AccueilViewModel(Fabrique("aya"), Dialogues);
        vm.MoisReference = 5;
        vm.EnregistrerParametresCommand.Execute(null);
        Assert.Null(vm.Erreur);
        using var db = Fabrique("admin").Ouvrir();
        Assert.Equal(5, db.Exercices.Single().Parametres.MoisReference);
    }

    [Fact]
    public void Accueil_ImporterListeEpn_AjouteLesAbsents()
    {
        var chemin = Path.Combine(Path.GetTempPath(), $"recap-{Guid.NewGuid():N}.xlsx");
        using (var wb = new ClosedXML.Excel.XLWorkbook())
        {
            var f = wb.AddWorksheet("Récap");
            f.Cell("B7").Value = "103 PRESIDENCE DE LA REPUBLIQUE";
            f.Cell("A8").Value = 1; f.Cell("B8").Value = "CEPICI";
            f.Cell("B9").Value = "333 MINISTERE DE L'ENSEIGNEMENT SUPERIEUR";
            f.Cell("A10").Value = 2; f.Cell("B10").Value = "INPHB";
            wb.SaveAs(chemin);
        }
        try
        {
            var vm = new AccueilViewModel(Fabrique("admin"), Dialogues);
            Dialogues.Fichier = chemin;
            vm.ImporterListeEpnCommand.Execute(null);
            Assert.Null(vm.Erreur);
            Assert.Equal("Liste des EPN reprise : 1 ajouté(s), 0 corrigé(s), 1 déjà présent(s). D'autres EPN peuvent être ajoutés à la main.", vm.Information);
            Assert.Contains(vm.Epns, e => e.Code == "CEPICI");
        }
        finally { File.Delete(chemin); }
    }
}
