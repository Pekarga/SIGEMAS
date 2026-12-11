using System.Diagnostics;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Services;
using Sigemas.Noyau;

namespace Sigemas.Donnees.Tests;

public class FicheTests : BaseDeTest
{
    static readonly SituationAgent Retraite = new(TypeMouvement.Retraite, Sens.Sortie, new(2026, 5, 10), Categorie.B,
        new Bulletin(300_000m, 30_000m, 400_000m), [new IndemniteMensuelle("663200", 50_000m)]);

    private (int CampagneId, int EpnId, int AutreEpnId) Preparer()
    {
        using var db = NouveauContexte();
        var c = new ServiceCampagne(db).Ouvrir(2027);
        var (_, epn) = AjouterEpn(db, c.Id);
        var (_, autre) = AjouterEpn(db, c.Id, "ENSEA");
        var agent = ReferentielsTests.NouvelAgent(c.Id, epn.Id, "123456A");
        db.Agents.Add(agent);
        db.LignesBudget.Add(new LigneBudgetSaisie { CampagneId = c.Id, EpnId = epn.Id, Code = "661100", Population = Population.Permanent, Actuel = 10_000_000m });
        db.SaveChanges();
        var service = new ServiceMouvements(db);
        foreach (var id in new[]
                 {
                     service.Ajouter(c.Id, epn.Id, agent.Id, MouvementsTests.Glissement).Id,
                     service.Ajouter(c.Id, epn.Id, AgentDe(epn.Id), Retraite).Id,
                     service.Ajouter(c.Id, autre.Id, AgentDe(autre.Id), MouvementsTests.Glissement).Id,
                 })
        {
            service.JoindrePiece(id, "arrete.pdf", [1]);
            service.Valider(id);
        }
        return (c.Id, epn.Id, autre.Id);
    }

    [Fact]
    public void Calculer_GlissementEtRetraite_FicheCoherente()
    {
        var (c, e, _) = Preparer();
        using var db = NouveauContexte();
        var r = new ServiceFiche(db).Calculer(c, e);
        var l = r.Fiche.Lignes.Single(x => x.Compte.Cle == CleCompte.Permanent("661100"));
        Assert.Equal(114_398m + 228_796m, l.Entrees);
        Assert.Equal(10_000_000m + 343_194m, l.Projection);
        Assert.Equal(3_030_120m, r.Fiche.Lignes.Single(x => x.Compte.Cle == CleCompte.Permanent("661200")).Sorties);
        Assert.Equal(60, r.Fiche.Lignes.Count);
        Assert.Equal(2, r.Mouvements.Count);
        var g = r.Mouvements.Single(m => m.Type == TypeMouvement.GlissementCategoriel);
        Assert.Equal((188_944m, 377_891m, 566_835m), (g.Rappel, g.Encours, g.Total));
        Assert.Equal(("KOUASSI Aya", "123456A"), (g.NomAgent, g.Matricule));
        Assert.Equal(MatriculeAuto, r.Mouvements.Single(m => m.Type == TypeMouvement.Retraite).Matricule);
    }

    [Fact]
    public void Calculer_AutreEpn_NonCompte()
    {
        var (c, _, autre) = Preparer();
        using var db = NouveauContexte();
        var r = new ServiceFiche(db).Calculer(c, autre);
        Assert.Single(r.Mouvements);
        Assert.Equal(0m, r.Fiche.TotalGeneral.Sorties);
        Assert.Equal(566_835m, r.Fiche.TotalGeneral.Entrees);
    }

    [Fact]
    public void Calculer_CampagneCloturee_Possible()
    {
        var (c, e, _) = Preparer();
        using (var db = NouveauContexte()) new ServiceCampagne(db).Cloturer(c);
        using var db2 = NouveauContexte();
        Assert.Equal(2, new ServiceFiche(db2).Calculer(c, e).Mouvements.Count);
    }

    [Fact]
    public void Calculer_UtiliseLesParametresDeLaCampagne()
    {
        var (c, e, _) = Preparer();
        using (var db = NouveauContexte())
        {
            var campagne = db.Campagnes.Single(x => x.Id == c);
            campagne.Parametres = campagne.Parametres with { PointIndice = 0m };
            db.SaveChanges();
        }
        using var db2 = NouveauContexte();
        var l = new ServiceFiche(db2).Calculer(c, e).Fiche.Lignes.Single(x => x.Compte.Cle == CleCompte.Permanent("661100"));
        Assert.Equal(0m, l.Entrees);
    }

    [Fact]
    public void Calculer_500Mouvements_MoinsDUneSeconde()
    {
        var (c, e, _) = Preparer();
        using (var db = NouveauContexte())
        {
            for (int i = 0; i < 500; i++)
                db.Mouvements.Add(new MouvementSaisi
                {
                    CampagneId = c, EpnId = e, Type = TypeMouvement.GlissementCategoriel, Sens = Sens.Entree, Statut = StatutMouvement.Valide,
                    DonneesJson = MouvementSaisi.EnJson(MouvementsTests.Glissement with { NouvelIndice = 1100 + i }), CreeLe = DateTime.UtcNow,
                });
            db.SaveChanges();
        }
        using var db2 = NouveauContexte();
        var service = new ServiceFiche(db2);
        service.Calculer(c, e);
        var chrono = Stopwatch.StartNew();
        var r = service.Calculer(c, e);
        chrono.Stop();
        Assert.Equal(502, r.Mouvements.Count);
        Assert.True(chrono.ElapsedMilliseconds < 1_000, $"{chrono.ElapsedMilliseconds} ms");
    }

    [Fact]
    public void Calculer_Brouillon_NeComptePasDansLaFiche()
    {
        var (c, e, _) = Preparer();
        using (var db = NouveauContexte())
            new ServiceMouvements(db).Ajouter(c, e, null, new MontantForfaitaire(TypeMouvement.Arrieres, Sens.Entree,
                new(2027, 1, 1), CleCompte.Permanent("669900"), 1_000_000m, Periode.Encours));
        using var db2 = NouveauContexte();
        var r = new ServiceFiche(db2).Calculer(c, e);
        Assert.Equal(0m, r.Fiche.Lignes.Single(x => x.Compte.Cle == CleCompte.Permanent("669900")).Entrees);
        var brouillon = r.Mouvements.Single(m => m.Type == TypeMouvement.Arrieres);
        Assert.Equal((StatutMouvement.Brouillon, 1_000_000m), (brouillon.Statut, brouillon.Total));
    }
}
