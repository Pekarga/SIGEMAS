using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Services;
using Sigemas.Noyau;

namespace Sigemas.Donnees.Tests;

public class ClotureTests : BaseDeTest
{
    private (int CampagneId, int EpnId, int AgentId) PreparerCampagneCloturee()
    {
        using var db = NouveauContexte();
        var c = new ServiceCampagne(db).Ouvrir(2027);
        var (_, epn) = AjouterEpn(db, c.Id);
        var agent = ReferentielsTests.NouvelAgent(c.Id, epn.Id, "123456A");
        db.Agents.Add(agent);
        db.LignesBudget.Add(new LigneBudgetSaisie { CampagneId = c.Id, EpnId = epn.Id, Code = "661100", Population = Population.Permanent, Actuel = 1_000m });
        db.SaveChanges();
        new ServiceMouvements(db).Ajouter(c.Id, epn.Id, AgentDe(epn.Id), MouvementsTests.Glissement);
        new ServiceCampagne(db).Cloturer(c.Id);
        return (c.Id, epn.Id, agent.Id);
    }

    [Fact]
    public void CampagneCloturee_AjoutMouvement_Refuse()
    {
        var (c, e, _) = PreparerCampagneCloturee();
        using var db = NouveauContexte();
        var ex = Assert.Throws<ErreurMetier>(() => new ServiceMouvements(db).Ajouter(c, e, AgentDe(e), MouvementsTests.Glissement));
        Assert.Equal("La campagne 2027 est clôturée : modification impossible.", ex.Message);
    }

    [Fact]
    public void CampagneCloturee_ModificationBudget_Refuse()
    {
        PreparerCampagneCloturee();
        using var db = NouveauContexte();
        db.LignesBudget.Single().Ajustement = 10m;
        Assert.Throws<ErreurMetier>(() => db.SaveChanges());
    }

    [Fact]
    public void CampagneCloturee_AnnulationMouvement_Refuse()
    {
        PreparerCampagneCloturee();
        using var db = NouveauContexte();
        Assert.Throws<ErreurMetier>(() => new ServiceMouvements(db).Annuler(db.Mouvements.Single().Id, "motif"));
    }

    [Fact]
    public void CampagneCloturee_ModificationParametres_Refuse()
    {
        PreparerCampagneCloturee();
        using var db = NouveauContexte();
        var c = db.Campagnes.Single();
        c.Parametres = c.Parametres with { PointIndice = 300m };
        Assert.Throws<ErreurMetier>(() => db.SaveChanges());
    }

    [Fact]
    public void CampagneCloturee_Reouverture_Refuse()
    {
        PreparerCampagneCloturee();
        using var db = NouveauContexte();
        db.Campagnes.Single().Statut = StatutCampagne.Ouverte;
        Assert.Throws<ErreurMetier>(() => db.SaveChanges());
    }

    [Fact]
    public void CampagneCloturee_ModificationAgent_Refuse()
    {
        var (_, _, agentId) = PreparerCampagneCloturee();
        using var db = NouveauContexte();
        db.Agents.Single(a => a.Id == agentId).Indice = 2000;
        Assert.Throws<ErreurMetier>(() => db.SaveChanges());
    }

    [Fact]
    public void CampagneCloturee_DeplacementMouvementVersCampagneOuverte_Refuse()
    {
        PreparerCampagneCloturee();
        using var db = NouveauContexte();
        var ouverte = new ServiceCampagne(db).Ouvrir(2028);
        db.Mouvements.Single().CampagneId = ouverte.Id;
        Assert.Throws<ErreurMetier>(() => db.SaveChanges());
    }

    [Fact]
    public void CampagneCloturee_ReouvertureParEntiteDetachee_Refuse()
    {
        var (c, _, _) = PreparerCampagneCloturee();
        using var db = NouveauContexte();
        var detachee = new Campagne { Id = c, ExerciceN1 = 2027, Statut = StatutCampagne.Ouverte, Parametres = ParametresCampagne.Initiaux(2027) };
        db.Update(detachee);
        Assert.Throws<ErreurMetier>(() => db.SaveChanges());
    }

    [Fact]
    public void CampagneCloturee_LectureAutorisee()
    {
        PreparerCampagneCloturee();
        using var db = NouveauContexte();
        Assert.Single(db.Mouvements);
        Assert.Equal(1_000m, db.LignesBudget.Single().Actuel);
    }

    [Fact]
    public void CampagneOuverte_SuivanteAutorisee()
    {
        PreparerCampagneCloturee();
        using var db = NouveauContexte();
        var c2028 = new ServiceCampagne(db).Ouvrir(2028);
        Assert.Equal(StatutCampagne.Ouverte, c2028.Statut);
        Assert.Single(db.Epns.Where(e => e.CampagneId == c2028.Id));
    }
}
