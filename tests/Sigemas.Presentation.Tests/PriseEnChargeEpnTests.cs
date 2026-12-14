using Sigemas.Presentation.ViewModels;

namespace Sigemas.Presentation.Tests;

/// <summary>
/// ABDEL (14/12) : sur son poste, le chargé d'étude partait d'une liste vide. Il reprend le référentiel des EPN,
/// affiche tout le référentiel et prend en charge ses EPN, qui entrent alors dans son périmètre.
/// </summary>
public class PriseEnChargeEpnTests : BaseEcran
{
    [Fact]
    public void ChargeEtude_ToutLeReferentiel_PuisPrendreEnCharge()
    {
        var vm = new AccueilViewModel(Fabrique("aya"), Dialogues);
        Assert.Equal(["INPHB"], vm.Epns.Select(e => e.Code));

        vm.AfficherToutLeReferentiel = true;
        Assert.Equal(["ENSEA", "INPHB"], vm.Epns.Select(e => e.Code));

        vm.EpnChoisi = vm.Epns.Single(e => e.Code == "ENSEA");
        vm.PrendreEnChargeCommand.Execute(null);
        Assert.Null(vm.Erreur);
        Assert.Equal("ENSEA fait maintenant partie de vos EPN.", vm.Information);
        Assert.False(vm.AfficherToutLeReferentiel);
        Assert.Equal(["ENSEA", "INPHB"], vm.Epns.Select(e => e.Code));
        Assert.Equal("ENSEA", vm.EpnChoisi?.Code);
    }

    [Fact]
    public void ChargeEtude_ReprendLaListeDesEpn_SansLesPrendreEnCharge()
    {
        var chemin = Path.Combine(Path.GetTempPath(), $"referentiel-{Guid.NewGuid():N}.xlsx");
        using (var wb = new ClosedXML.Excel.XLWorkbook())
        {
            var f = wb.AddWorksheet("Référentiel EPN");
            string[][] l =
            [
                ["Code section", "Libellé section", "Code SIGOBE", "Sigle", "Nom"],
                ["335", "SANTE", "26041", "CHU Yopougon", "Centre Hospitalier Universitaire de Yopougon"],
            ];
            for (var i = 0; i < l.Length; i++) for (var j = 0; j < l[i].Length; j++) f.Cell(1 + i, 1 + j).Value = l[i][j];
            wb.SaveAs(chemin);
        }
        try
        {
            var vm = new AccueilViewModel(Fabrique("aya"), Dialogues);
            Dialogues.Fichier = chemin;
            vm.ImporterListeEpnCommand.Execute(null);
            Assert.Null(vm.Erreur);
            Assert.Equal(["INPHB"], vm.Epns.Select(e => e.Code));
            Assert.True(vm.PeutPrendreEnCharge);
            vm.AfficherToutLeReferentiel = true;
            Assert.Contains(vm.Epns, e => e.CodeSigobe == "26041");
        }
        finally { File.Delete(chemin); }
    }

    [Fact]
    public void ChefEquipe_PasDePriseEnCharge()
        => Assert.False(new AccueilViewModel(Fabrique("admin"), Dialogues).PeutPrendreEnCharge);
}
