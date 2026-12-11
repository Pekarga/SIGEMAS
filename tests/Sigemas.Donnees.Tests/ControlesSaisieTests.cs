using Sigemas.Donnees.Services;
using Sigemas.Noyau;
using Sigemas.Noyau.Controles;

namespace Sigemas.Donnees.Tests;

public class ControlesSaisieTests : BaseDeTest
{
    static readonly SituationAgent Retraite = new(TypeMouvement.Retraite, Sens.Sortie, new(2026, 5, 10), Categorie.B,
        new Bulletin(300_000m, 30_000m, 400_000m), []);

    private (int CampagneId, int EpnId, int AgentId) Preparer()
    {
        using var db = NouveauContexte();
        var c = new ServiceCampagne(db).Ouvrir(2027);
        var (_, epn) = AjouterEpn(db, c.Id);
        return (c.Id, epn.Id, AgentDe(epn.Id));
    }

    private IReadOnlyList<Anomalie> Controler(int c, int e)
    {
        using var db = NouveauContexte("aya");
        return new ServiceControles(db).ControlerMouvements(c, e);
    }

    [Fact]
    public void CI01_GlissementSansAgent_Bloque()
    {
        var (c, e, _) = Preparer();
        using var db = NouveauContexte();
        Assert.Equal("Choisissez l'agent concerné par ce mouvement.",
            Assert.Throws<ErreurMetier>(() => new ServiceMouvements(db).Ajouter(c, e, null, MouvementsTests.Glissement)).Message);
    }

    [Fact]
    public void CI01_DateTropAncienne_Bloque()
    {
        var (c, e, a) = Preparer();
        using var db = NouveauContexte();
        Assert.Equal("La date d'effet est antérieure au 01/01/2021.",
            Assert.Throws<ErreurMetier>(() => new ServiceMouvements(db).Ajouter(c, e, a, MouvementsTests.Glissement with { DateEffet = new(2020, 12, 31) })).Message);
        new ServiceMouvements(db).Ajouter(c, e, a, MouvementsTests.Glissement with { DateEffet = new(2021, 1, 1) });
    }

    [Fact]
    public void CI03_Doublon_DeuxAlertes()
    {
        var (c, e, a) = Preparer();
        int[] ids;
        using (var db = NouveauContexte())
        {
            var s = new ServiceMouvements(db);
            ids = [s.Ajouter(c, e, a, MouvementsTests.Glissement).Id, s.Ajouter(c, e, a, MouvementsTests.Glissement).Id];
        }
        var anomalies = Controler(c, e).Where(x => x.Code == "CI-03").ToList();
        Assert.Equal(ids.Select(i => $"M:{i}"), anomalies.Select(x => x.Cle).Order());
        Assert.All(anomalies, x => Assert.Equal((NiveauControle.Alerte, "Doublon possible : même agent, même type, même date d'effet."), (x.Niveau, x.Message)));
    }

    [Fact]
    public void CI03_UnAnnule_PasDAlerte()
    {
        var (c, e, a) = Preparer();
        using (var db = NouveauContexte())
        {
            var s = new ServiceMouvements(db);
            s.Ajouter(c, e, a, MouvementsTests.Glissement);
            s.Annuler(s.Ajouter(c, e, a, MouvementsTests.Glissement).Id, "Doublon");
        }
        Assert.DoesNotContain(Controler(c, e), x => x.Code == "CI-03");
    }

    [Fact]
    public void CI04_EntreeApresRetraite_Alerte()
    {
        var (c, e, a) = Preparer();
        int glissement;
        using (var db = NouveauContexte())
        {
            var s = new ServiceMouvements(db);
            s.Ajouter(c, e, a, Retraite);
            glissement = s.Ajouter(c, e, a, MouvementsTests.Glissement).Id;
        }
        var anomalie = Assert.Single(Controler(c, e), x => x.Code == "CI-04");
        Assert.Equal(($"M:{glissement}", "Entrée après la sortie de l'agent (retraite ou décès)."), (anomalie.Cle, anomalie.Message));
    }

    [Fact]
    public void CI05_RatioHorsPlage_Alerte()
    {
        var (c, e, a) = Preparer();
        using (var db = NouveauContexte())
            new ServiceMouvements(db).Ajouter(c, e, a, MouvementsTests.Glissement with { Bulletin = new Bulletin(0m, 200_000m, 500_000m) });
        var anomalie = Assert.Single(Controler(c, e), x => x.Code == "CI-05");
        Assert.Equal((NiveauControle.Alerte, "Ratio d'imposition 40,0 % hors de la plage 0 % à 35 %."), (anomalie.Niveau, anomalie.Message));
    }

    [Fact]
    public void SaisieSaine_AucuneAnomalie()
    {
        var (c, e, a) = Preparer();
        using (var db = NouveauContexte())
        {
            var s = new ServiceMouvements(db);
            s.Ajouter(c, e, a, MouvementsTests.Glissement);
            s.Ajouter(c, e, a, Retraite with { DateEffet = new(2027, 3, 1) });
        }
        Assert.Empty(Controler(c, e));
    }

    [Fact]
    public void ControlerFiche_CumuleSaisieEtFiche()
    {
        var (c, e, a) = Preparer();
        using (var db = NouveauContexte())
        {
            var s = new ServiceMouvements(db);
            var id = s.Ajouter(c, e, a, MouvementsTests.Glissement with { Bulletin = new Bulletin(0m, 200_000m, 500_000m) }).Id;
            s.JoindrePiece(id, "arrete.pdf", [1]);
            s.Valider(id);
        }
        using var db2 = NouveauContexte("aya");
        var codes = new ServiceControles(db2).ControlerFiche(c, e).Select(x => x.Code).ToHashSet();
        Assert.Contains("CI-05", codes);
        Assert.Contains("CI-11", codes);
        Assert.DoesNotContain("CI-09", codes);
    }
}
