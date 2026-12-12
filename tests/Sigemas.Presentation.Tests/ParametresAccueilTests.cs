using Sigemas.Presentation.ViewModels;

namespace Sigemas.Presentation.Tests;

/// <summary>Guide DCB : mois de référence de l'exécution et taux d'intéressement, réglés par exercice depuis l'accueil.</summary>
public class ParametresAccueilTests : BaseEcran
{
    [Fact]
    public void Accueil_AfficheLesParametresDeLExercice()
    {
        var vm = new AccueilViewModel(Fabrique("admin"), Dialogues);
        Assert.Equal(6, vm.MoisReference);
        Assert.Equal(15m, vm.TauxInteressement);
        Assert.Equal([5, 6], vm.MoisReferencePossibles);
    }

    [Fact]
    public void Accueil_EnregistrerParametres_ModifieLExercice()
    {
        var vm = new AccueilViewModel(Fabrique("admin"), Dialogues);
        vm.MoisReference = 5;
        vm.TauxInteressement = 10m;
        vm.EnregistrerParametresCommand.Execute(null);

        Assert.Null(vm.Erreur);
        Assert.Equal("Paramètres de l'exercice 2027 enregistrés : exécution au 31/05/2026, intéressement 10 %.", vm.Information);
        using var db = Fabrique("admin").Ouvrir();
        var p = db.Exercices.Single().Parametres;
        Assert.Equal(5, p.MoisReference);
        Assert.Equal(0.10m, p.TauxInteressement);
    }

    [Fact]
    public void Accueil_EnregistrerParametresParUnChargeEtude_Refuse()
    {
        var vm = new AccueilViewModel(Fabrique("aya"), Dialogues);
        vm.MoisReference = 5;
        vm.EnregistrerParametresCommand.Execute(null);
        Assert.NotNull(vm.Erreur);
        using var db = Fabrique("admin").Ouvrir();
        Assert.Equal(6, db.Exercices.Single().Parametres.MoisReference);
    }
}
