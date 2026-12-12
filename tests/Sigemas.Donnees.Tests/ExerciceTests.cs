using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Services;
using Sigemas.Noyau;

namespace Sigemas.Donnees.Tests;

public class ExerciceTests : BaseDeTest
{
    [Fact]
    public void Ouvrir_PremiereExercice_ParametresInitiaux()
    {
        using var db = NouveauContexte();
        var c = new ServiceExercice(db).Ouvrir(2027);
        using var db2 = NouveauContexte();
        var relue = db2.Exercices.Single(x => x.Id == c.Id);
        Assert.Equal(233.456m, relue.Parametres.PointIndice);
        Assert.Equal(2027, relue.Parametres.ExerciceN1);
        Assert.Equal(125_000m, relue.Parametres.MontantsForfaitaires["PrimeTenueInitiale"]);
        Assert.Equal(StatutExercice.Ouvert, relue.Statut);
    }

    [Fact]
    public void Ouvrir_ExerciceSuivante_CopieLesParametres()
    {
        using (var db = NouveauContexte())
        {
            var c = new ServiceExercice(db).Ouvrir(2027);
            c.Parametres = c.Parametres with { PointIndice = 240m };
            db.SaveChanges();
        }
        using var db2 = NouveauContexte();
        var suivante = new ServiceExercice(db2).Ouvrir(2028);
        Assert.Equal(240m, suivante.Parametres.PointIndice);
        Assert.Equal(2028, suivante.Parametres.ExerciceN1);
        Assert.Equal(StatutExercice.Ouvert, suivante.Statut);
    }

    [Fact]
    public void Ouvrir_ExerciceSuivante_CopieEpnEtAgents()
    {
        int idEpn2027;
        using (var db = NouveauContexte())
        {
            var c = new ServiceExercice(db).Ouvrir(2027);
            var (_, epn) = AjouterEpn(db, c.Id);
            idEpn2027 = epn.Id;
            db.Agents.Add(ReferentielsTests.NouvelAgent(c.Id, epn.Id, "111111A"));
            db.Agents.Add(ReferentielsTests.NouvelAgent(c.Id, epn.Id, "222222B"));
            db.SaveChanges();
        }
        using var db2 = NouveauContexte();
        var c2028 = new ServiceExercice(db2).Ouvrir(2028);
        var epn2028 = db2.Epns.Single(e => e.ExerciceId == c2028.Id);
        Assert.Equal("INPHB", epn2028.Code);
        Assert.NotEqual(idEpn2027, epn2028.Id);
        var matricules = db2.Agents.Where(a => a.EpnId == epn2028.Id).Select(a => a.Matricule).OrderBy(m => m).ToList();
        Assert.Equal(["111111A", "222222B", MatriculeAuto], matricules);
        Assert.All(db2.Agents.Where(a => a.EpnId == epn2028.Id), a => Assert.Equal(c2028.Id, a.ExerciceId));
    }

    [Fact]
    public void Ouvrir_ExerciceExistant_Refuse()
    {
        using var db = NouveauContexte();
        var service = new ServiceExercice(db);
        service.Ouvrir(2027);
        Assert.Throws<ErreurMetier>(() => service.Ouvrir(2027));
    }

    [Fact]
    public void Cloturer_PasseEnStatutClos()
    {
        using var db = NouveauContexte();
        var service = new ServiceExercice(db);
        var c = service.Ouvrir(2027);
        service.Cloturer(c.Id);
        using var db2 = NouveauContexte();
        Assert.Equal(StatutExercice.Clos, db2.Exercices.Single().Statut);
    }
}
