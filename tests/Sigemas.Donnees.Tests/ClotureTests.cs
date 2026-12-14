using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Services;
using Sigemas.Noyau;

namespace Sigemas.Donnees.Tests;

public class ClotureTests : BaseDeTest
{
    private (int ExerciceId, int EpnId, int AgentId) PreparerExerciceClos()
    {
        using var db = NouveauContexte();
        var c = new ServiceExercice(db).Ouvrir(2027);
        var (_, epn) = AjouterEpn(db, c.Id);
        var agent = ReferentielsTests.NouvelAgent(c.Id, epn.Id, "123456A");
        db.Agents.Add(agent);
        db.LignesBudget.Add(new LigneBudgetSaisie { ExerciceId = c.Id, EpnId = epn.Id, Code = "661100", Population = Population.Permanent, Actuel = 1_000m });
        db.SaveChanges();
        new ServiceMouvements(db).Ajouter(c.Id, epn.Id, AgentDe(epn.Id), MouvementsTests.Glissement);
        new ServiceExercice(db).Cloturer(c.Id);
        return (c.Id, epn.Id, agent.Id);
    }

    [Fact]
    public void ExerciceClos_AjoutMouvement_Refuse()
    {
        var (c, e, _) = PreparerExerciceClos();
        using var db = NouveauContexte();
        var ex = Assert.Throws<ErreurMetier>(() => new ServiceMouvements(db).Ajouter(c, e, AgentDe(e), MouvementsTests.Glissement));
        Assert.Equal("L'exercice 2027 est clos : modification impossible.", ex.Message);
    }

    [Fact]
    public void ExerciceClos_ModificationBudget_Refuse()
    {
        PreparerExerciceClos();
        using var db = NouveauContexte();
        db.LignesBudget.Single().Ajustement = 10m;
        Assert.Throws<ErreurMetier>(() => db.SaveChanges());
    }

    [Fact]
    public void ExerciceClos_AnnulationMouvement_Refuse()
    {
        PreparerExerciceClos();
        using var db = NouveauContexte();
        Assert.Throws<ErreurMetier>(() => new ServiceMouvements(db).Annuler(db.Mouvements.Single().Id, "motif"));
    }

    [Fact]
    public void ExerciceClos_ModificationParametres_Refuse()
    {
        PreparerExerciceClos();
        using var db = NouveauContexte();
        var c = db.Exercices.Single();
        c.Parametres = c.Parametres with { PointIndice = 300m };
        Assert.Throws<ErreurMetier>(() => db.SaveChanges());
    }

    [Fact]
    public void ExerciceClos_Reouverture_Refuse()
    {
        PreparerExerciceClos();
        using var db = NouveauContexte();
        db.Exercices.Single().Statut = StatutExercice.Ouvert;
        Assert.Throws<ErreurMetier>(() => db.SaveChanges());
    }

    [Fact]
    public void ExerciceClos_ModificationAgent_Refuse()
    {
        var (_, _, agentId) = PreparerExerciceClos();
        using var db = NouveauContexte();
        db.Agents.Single(a => a.Id == agentId).Indice = 2000;
        Assert.Throws<ErreurMetier>(() => db.SaveChanges());
    }

    [Fact]
    public void ExerciceClos_DeplacementMouvementVersExerciceOuvert_Refuse()
    {
        PreparerExerciceClos();
        using var db = NouveauContexte();
        var ouverte = new ServiceExercice(db).Ouvrir(2028);
        db.Mouvements.Single().ExerciceId = ouverte.Id;
        Assert.Throws<ErreurMetier>(() => db.SaveChanges());
    }

    [Fact]
    public void ExerciceClos_ReouvertureParEntiteDetachee_Refuse()
    {
        var (c, _, _) = PreparerExerciceClos();
        using var db = NouveauContexte();
        var detachee = new Exercice { Id = c, ExerciceN1 = 2027, Statut = StatutExercice.Ouvert, Parametres = ParametresExercice.Initiaux(2027) };
        db.Update(detachee);
        Assert.Throws<ErreurMetier>(() => db.SaveChanges());
    }

    [Fact]
    public void ExerciceClos_LectureAutorisee()
    {
        PreparerExerciceClos();
        using var db = NouveauContexte();
        Assert.Single(db.Mouvements);
        Assert.Equal(1_000m, db.LignesBudget.Single().Actuel);
    }

    [Fact]
    public void ExerciceOuvert_SuivanteAutorisee()
    {
        PreparerExerciceClos();
        using var db = NouveauContexte();
        var c2028 = new ServiceExercice(db).Ouvrir(2028);
        Assert.Equal(StatutExercice.Ouvert, c2028.Statut);
        Assert.Single(db.Epns.Where(e => e.ExerciceId == c2028.Id));
    }
}
