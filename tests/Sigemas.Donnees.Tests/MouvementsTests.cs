using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Services;
using Sigemas.Noyau;

namespace Sigemas.Donnees.Tests;

public class MouvementsTests : BaseDeTest
{
    internal static readonly ChangementIndice Glissement = new(TypeMouvement.GlissementCategoriel, Sens.Entree, new(2026, 7, 1),
        Categorie.A, 1000, 1100, new Bulletin(0m, 50_000m, 500_000m));

    private (int CampagneId, int EpnId) Preparer()
    {
        using var db = NouveauContexte();
        var c = new ServiceCampagne(db).Ouvrir(2027);
        var (_, epn) = AjouterEpn(db, c.Id);
        return (c.Id, epn.Id);
    }

    [Fact]
    public void Ajouter_PuisRelire_MemeMouvement()
    {
        var (c, e) = Preparer();
        int id;
        using (var db = NouveauContexte()) id = new ServiceMouvements(db).Ajouter(c, e, null, Glissement).Id;
        using var db2 = NouveauContexte();
        var m = db2.Mouvements.Single(x => x.Id == id);
        Assert.Equal(Glissement, m.VersNoyau());
        Assert.Equal((TypeMouvement.GlissementCategoriel, Sens.Entree, StatutMouvement.Brouillon), (m.Type, m.Sens, m.Statut));
    }

    [Fact]
    public void Ajouter_TousLesGenres_RelusALIdentique()
    {
        var (c, e) = Preparer();
        Mouvement[] mouvements =
        [
            new VariationIndemnite(TypeMouvement.PrimeIndemnite, Sens.Entree, new(2026, 7, 1), new CleCompte("663300", Population.Contractuel), 1m, 2m, Periodicite.Trimestrielle),
            new MontantForfaitaire(TypeMouvement.CapitalDeces, Sens.Entree, new(2027, 1, 1), CleCompte.Permanent("665970"), 1_500_000m, Periode.Encours),
        ];
        using var db = NouveauContexte();
        var service = new ServiceMouvements(db);
        var ids = mouvements.Select(m => service.Ajouter(c, e, null, m).Id).ToList();
        using var db2 = NouveauContexte();
        Assert.Equal(mouvements, ids.Select(id => db2.Mouvements.Single(x => x.Id == id).VersNoyau()));
        var depart = new SituationAgent(TypeMouvement.Retraite, Sens.Sortie, new(2026, 5, 10), Categorie.B,
            new Bulletin(300_000m, 30_000m, 400_000m), [new IndemniteMensuelle("663200", 50_000m)]);
        var relu = (SituationAgent)db2.Mouvements.Single(x => x.Id == new ServiceMouvements(db2).Ajouter(c, e, null, depart).Id).VersNoyau();
        Assert.Equal(depart with { Indemnites = [] }, relu with { Indemnites = [] });
        Assert.Equal(depart.Indemnites, relu.Indemnites);
    }

    [Fact]
    public void Ajouter_SaisieInvalide_Refuse()
    {
        var (c, e) = Preparer();
        using var db = NouveauContexte();
        Assert.Throws<ErreurMetier>(() => new ServiceMouvements(db).Ajouter(c, e, null, Glissement with { NouvelIndice = 900 }));
        Assert.Empty(db.Mouvements);
    }

    [Fact]
    public void Valider_SansPiece_Refuse()
    {
        var (c, e) = Preparer();
        using var db = NouveauContexte();
        var service = new ServiceMouvements(db);
        var id = service.Ajouter(c, e, null, Glissement).Id;
        var ex = Assert.Throws<ErreurMetier>(() => service.Valider(id));
        Assert.Equal("Pièce justificative obligatoire pour valider le mouvement.", ex.Message);
    }

    [Fact]
    public void JoindrePiece_ContenuVide_Refuse()
    {
        var (c, e) = Preparer();
        using var db = NouveauContexte();
        var service = new ServiceMouvements(db);
        var id = service.Ajouter(c, e, null, Glissement).Id;
        Assert.Throws<ErreurMetier>(() => service.JoindrePiece(id, "arrete.pdf", []));
    }

    [Fact]
    public void Valider_AvecPiece_StatutValide()
    {
        var (c, e) = Preparer();
        int id;
        using (var db = NouveauContexte())
        {
            var service = new ServiceMouvements(db);
            id = service.Ajouter(c, e, null, Glissement).Id;
            service.JoindrePiece(id, "arrete.pdf", [1, 2, 3]);
            service.Valider(id);
        }
        using var db2 = NouveauContexte();
        Assert.Equal(StatutMouvement.Valide, db2.Mouvements.Single(x => x.Id == id).Statut);
        var piece = db2.Pieces.Single(p => p.MouvementId == id);
        Assert.Equal("arrete.pdf", piece.NomFichier);
        Assert.Equal([1, 2, 3], piece.Contenu);
    }

    [Fact]
    public void Supprimer_RetireLeMouvementEtSaPiece()
    {
        var (c, e) = Preparer();
        using var db = NouveauContexte();
        var service = new ServiceMouvements(db);
        var id = service.Ajouter(c, e, null, Glissement).Id;
        service.JoindrePiece(id, "arrete.pdf", [1]);
        service.Supprimer(id);
        Assert.Empty(db.Mouvements);
        Assert.Empty(db.Pieces);
    }

    [Fact]
    public void Ajouter_CompteHorsNomenclature_Refuse()
    {
        var (c, e) = Preparer();
        using var db = NouveauContexte();
        var m = new MontantForfaitaire(TypeMouvement.Arrieres, Sens.Entree, new(2027, 1, 1), new CleCompte("661100", Population.Contractuel), 10m, Periode.Encours);
        var ex = Assert.Throws<CompteInconnu>(() => new ServiceMouvements(db).Ajouter(c, e, null, m));
        Assert.Contains("661100", ex.Message);
        Assert.Empty(db.Mouvements);
    }

    [Fact]
    public void Ajouter_EpnDUneAutreCampagne_Refuse()
    {
        var (c, e) = Preparer();
        using var db = NouveauContexte();
        var c2028 = new ServiceCampagne(db).Ouvrir(2028);
        Assert.Throws<ErreurMetier>(() => new ServiceMouvements(db).Ajouter(c2028.Id, e, null, Glissement));
    }

    [Fact]
    public void Ajouter_AgentDUnAutreEpn_Refuse()
    {
        var (c, e) = Preparer();
        using var db = NouveauContexte();
        var (_, autre) = AjouterEpn(db, c, "ENSEA");
        var agent = ReferentielsTests.NouvelAgent(c, autre.Id, "999999Z");
        db.Agents.Add(agent);
        db.SaveChanges();
        Assert.Throws<ErreurMetier>(() => new ServiceMouvements(db).Ajouter(c, e, agent.Id, Glissement));
    }
}
