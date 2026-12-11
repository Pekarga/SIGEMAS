using Sigemas.Donnees.Entites;
using Sigemas.Noyau;
using Sigemas.Presentation.ViewModels;

namespace Sigemas.Presentation.Tests;

/// <summary>Corrections issues de la revue finale du lot L2.</summary>
public class RevueFinaleL2Tests : BaseEcran
{
    [Theory]
    [InlineData("125.000")]
    [InlineData("1.250")]
    [InlineData("1250000.5")]
    public void Montant_AvecPoint_Refuse(string texte) => Assert.False(Format.LireMontant(texte, out _));

    [Fact]
    public void Agent_MontantAvecDecimales_PasArrondiALaRelecture()
    {
        var vm = new AgentsViewModel(Fabrique("aya"), ExerciceId, Inphb);
        vm.AgentChoisi = vm.Agents.Single();
        vm.SoldeBase = "1250000,5";
        vm.EnregistrerCommand.Execute(null);
        var relu = new AgentsViewModel(Fabrique("aya"), ExerciceId, Inphb);
        relu.AgentChoisi = relu.Agents.Single();
        Assert.Equal("1 250 000,5", relu.SoldeBase.Replace(' ', ' ').Replace(' ', ' '));
        relu.EnregistrerCommand.Execute(null);
        Assert.Equal(1_250_000.5m, new AgentsViewModel(Fabrique("aya"), ExerciceId, Inphb).Agents.Single().SoldeBase);
    }

    private void MouvementIncalculable()
    {
        using var db = Fabrique("admin").Ouvrir();
        db.Mouvements.Add(new MouvementSaisi
        {
            ExerciceId = ExerciceId, EpnId = Inphb, Type = TypeMouvement.Arrieres, Sens = Sens.Entree, Statut = StatutMouvement.Valide,
            DonneesJson = MouvementSaisi.EnJson(new MontantForfaitaire(TypeMouvement.Arrieres, Sens.Entree, new(2027, 1, 1),
                CleCompte.Permanent("999999"), 10m, Periode.Encours)),
        });
        db.SaveChanges();
    }

    [Fact]
    public void Mouvements_FicheIncalculable_MessageAuLieuDUnOngletVide()
    {
        MouvementIncalculable();
        var vm = new MouvementsViewModel(Fabrique("aya"), Dialogues, ExerciceId, Inphb);
        Assert.Contains("999999", vm.Erreur);
    }

    [Fact]
    public void Fiche_Incalculable_MessageAuLieuDUnOngletVide()
    {
        MouvementIncalculable();
        var vm = new FicheViewModel(Fabrique("chef"), Dialogues, ExerciceId, Inphb);
        Assert.Contains("999999", vm.Erreur);
    }

    [Fact]
    public void JoindrePiece_FichierIllisible_MessageFrancais()
    {
        var vm = new MouvementsViewModel(Fabrique("aya"), Dialogues, ExerciceId, Inphb);
        var f = vm.Formulaire;
        (f.Type, f.DateEffet, f.CodeCompte, f.Montant) = (TypeMouvement.Arrieres, new DateTime(2027, 1, 1), "669900", "5000");
        vm.EnregistrerCommand.Execute(null);
        Dialogues.Fichier = Path.Combine(Path.GetTempPath(), "introuvable-" + Guid.NewGuid() + ".pdf");
        vm.JoindrePieceCommand.Execute(null);
        Assert.StartsWith("Impossible de lire la pièce", vm.Erreur);
    }
}
