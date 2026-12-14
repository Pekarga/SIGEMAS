using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Services;
using Sigemas.Presentation.ViewModels;

namespace Sigemas.Presentation.Tests;

/// <summary>Prime d'intéressement estimée sur les recettes recouvrées, depuis l'écran d'import.</summary>
public class InteressementViewModelTests : BaseEcran
{
    private ImportViewModel Vm() => new(Fabrique("aya"), Dialogues, ExerciceId, Inphb);

    private void Recettes(int annee, DateOnly date, decimal montant)
    {
        using var db = Fabrique("aya").Ouvrir();
        db.FichiersImportes.Add(new FichierImporte
        {
            ExerciceId = ExerciceId, EpnId = Inphb, Type = TypeImport.Recettes, NomFichier = $"recettes{annee}.pdf", Empreinte = "AB" + annee,
            Contenu = [1], Le = DateTime.UtcNow, Utilisateur = "aya", Lignes = 2, Annee = annee, DateComptable = date, Montant = montant,
        });
        db.SaveChanges();
    }

    [Fact]
    public void Types_SansPaquet_AvecRecettes()
        => Assert.Equal([TypeImport.Budget, TypeImport.Solde, TypeImport.Recettes, TypeImport.ProjetEpn], Vm().Types.Select(t => t.Key));

    [Fact]
    public void SansRecettes_InviteAImporter()
        => Assert.Equal("Importez la situation des recettes 2026 (et 2025 pour mémoire) pour estimer la prime d'intéressement.", Vm().Interessement);

    [Fact]
    public void AvecRecettes_EstimationPuisReport()
    {
        Recettes(2026, new DateOnly(2026, 12, 11), 543_314_140m);
        Recettes(2025, new DateOnly(2025, 12, 31), 488_982_726m);
        var vm = Vm();
        Assert.Equal("", vm.TauxInteressement);
        vm.TauxInteressement = "15";
        vm.EnregistrerTauxInteressementCommand.Execute(null);
        Assert.Null(vm.Erreur);
        string Texte() => vm.Interessement!.Replace('\u202f', ' ').Replace('\u00a0', ' ');
        Assert.Contains("Recouvré 2025 : 488 982 726", Texte());
        Assert.Contains("Recouvré 2026 au 11/12/2026 : 543 314 140, soit 574 810 612 au 31/12/2026", Texte());
        Assert.Contains("Prime estimée (15 %) : 86 221 592 ; projet actuel du compte 665950 : 0", Texte());

        vm.ReporterInteressementCommand.Execute(null);
        Assert.Null(vm.Erreur);
        Assert.Equal("Prime d'intéressement reportée : compte 665950 porté à 86 221 592.", vm.Information!.Replace('\u202f', ' ').Replace('\u00a0', ' '));
        Assert.Contains("projet actuel du compte 665950 : 86 221 592", Texte());
        using var db = Fabrique("aya").Ouvrir();
        Assert.Equal(86_221_592m, new ServiceFiche(db).Calculer(ExerciceId, Inphb).Fiche.Lignes.Where(l => l.Compte.Cle.Code == "665950").Sum(l => l.Projet));
    }

    [Fact]
    public void AvecRecettesSansTaux_InviteLeChargeDEtude()
    {
        Recettes(2026, new DateOnly(2026, 12, 11), 543_314_140m);
        var vm = Vm();
        Assert.Contains("Indiquez le taux de la prime d'intéressement si l'EPN y a droit.", vm.Interessement);
        vm.TauxInteressement = "abc";
        vm.EnregistrerTauxInteressementCommand.Execute(null);
        Assert.NotNull(vm.Erreur);
    }
}
