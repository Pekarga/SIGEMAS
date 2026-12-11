using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Services;
using Sigemas.Noyau;

namespace Sigemas.Donnees.Tests;

public class AnnulationTests : BaseDeTest
{
    private (int CampagneId, int EpnId, int MouvementId) Preparer(bool valider = false)
    {
        using var db = NouveauContexte();
        var c = new ServiceCampagne(db).Ouvrir(2027);
        var (_, epn) = AjouterEpn(db, c.Id);
        var service = new ServiceMouvements(db);
        var id = service.Ajouter(c.Id, epn.Id, null, new MontantForfaitaire(TypeMouvement.Arrieres, Sens.Entree,
            new(2027, 1, 1), CleCompte.Permanent("669900"), 1_000_000m, Periode.Encours)).Id;
        service.JoindrePiece(id, "arrete.pdf", [1]);
        if (valider) service.Valider(id);
        return (c.Id, epn.Id, id);
    }

    [Fact]
    public void Annuler_AvecMotif_StatutAnnuleEtPieceConservee()
    {
        var (_, _, id) = Preparer();
        using (var db = NouveauContexte("aya")) new ServiceMouvements(db).Annuler(id, "Doublon de saisie");
        using var db2 = NouveauContexte();
        var m = db2.Mouvements.Single(x => x.Id == id);
        Assert.Equal((StatutMouvement.Annule, "Doublon de saisie"), (m.Statut, m.MotifAnnulation));
        Assert.Single(db2.Pieces, p => p.MouvementId == id);
    }

    [Fact]
    public void Ajouter_RetientLAuteur()
    {
        var (_, _, id) = Preparer();
        using var db = NouveauContexte();
        Assert.Equal(db.Utilisateurs.Single(u => u.Identifiant == "admin").Id, db.Mouvements.Single(x => x.Id == id).CreePar);
    }

    [Fact]
    public void Annuler_SansMotif_Refuse()
    {
        var (_, _, id) = Preparer();
        using var db = NouveauContexte();
        Assert.Equal("Le motif d'annulation est obligatoire.",
            Assert.Throws<ErreurMetier>(() => new ServiceMouvements(db).Annuler(id, "  ")).Message);
    }

    [Fact]
    public void Annuler_DejaAnnule_Refuse()
    {
        var (_, _, id) = Preparer();
        using var db = NouveauContexte();
        var service = new ServiceMouvements(db);
        service.Annuler(id, "Doublon");
        Assert.Equal("Ce mouvement est déjà annulé.", Assert.Throws<ErreurMetier>(() => service.Annuler(id, "encore")).Message);
    }

    [Fact]
    public void Valider_MouvementAnnule_Refuse()
    {
        var (_, _, id) = Preparer();
        using var db = NouveauContexte();
        var service = new ServiceMouvements(db);
        service.Annuler(id, "Doublon");
        Assert.Equal("Ce mouvement est annulé.", Assert.Throws<ErreurMetier>(() => service.Valider(id)).Message);
    }

    [Fact]
    public void Annuler_EpnNonAffecte_Refuse()
    {
        var (c, _, _) = Preparer();
        int autre;
        using (var db = NouveauContexte())
        {
            var (_, epn) = AjouterEpn(db, c, "ENSEA");
            autre = new ServiceMouvements(db).Ajouter(c, epn.Id, AgentDe(epn.Id), MouvementsTests.Glissement).Id;
        }
        using var db2 = NouveauContexte("aya");
        Assert.Throws<Sigemas.Donnees.Securite.AccesRefuse>(() => new ServiceMouvements(db2).Annuler(autre, "pas à moi"));
    }

    [Fact]
    public void Fiche_MouvementAnnule_NeCompteePasMaisVisible()
    {
        var (c, e, id) = Preparer(valider: true);
        using (var db = NouveauContexte()) new ServiceMouvements(db).Annuler(id, "Arrêté retiré");
        using var db2 = NouveauContexte();
        var r = new ServiceFiche(db2).Calculer(c, e);
        Assert.Equal(0m, r.Fiche.Lignes.Single(x => x.Compte.Cle == CleCompte.Permanent("669900")).Entrees);
        Assert.Equal(StatutMouvement.Annule, r.Mouvements.Single(m => m.MouvementId == id).Statut);
    }

    [Fact]
    public void Annuler_Journalise()
    {
        var (_, _, id) = Preparer();
        using (var db = NouveauContexte()) new ServiceMouvements(db).Annuler(id, "Doublon de saisie");
        using var db2 = NouveauContexte();
        var ligne = db2.Journal.Single(j => j.Action == ActionJournal.Annulation && j.IdObjet == id.ToString());
        Assert.Contains("Doublon de saisie", ligne.NouvelleValeur);
        Assert.Equal("INPHB", ligne.CodeEpn);
    }
}
