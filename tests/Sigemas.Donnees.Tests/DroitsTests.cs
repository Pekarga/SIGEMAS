using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Securite;
using Sigemas.Donnees.Services;
using Sigemas.Noyau;

namespace Sigemas.Donnees.Tests;

public class DroitsTests : BaseDeTest
{
    private (int CampagneId, int Inphb, int Ensea) Preparer()
    {
        using var db = NouveauContexte();
        var c = new ServiceCampagne(db).Ouvrir(2027);
        var (_, inphb) = AjouterEpn(db, c.Id, "INPHB");
        var (_, ensea) = AjouterEpn(db, c.Id, "ENSEA");
        return (c.Id, inphb.Id, ensea.Id);
    }

    [Fact]
    public void Ecriture_SansSession_Refusee()
    {
        using var db = ContexteSansSession();
        var e = Assert.Throws<AccesRefuse>(() => new ServiceCampagne(db).Ouvrir(2027));
        Assert.Equal("Aucune session ouverte : connectez-vous avant de modifier des données.", e.Message);
    }

    [Fact]
    public void Ecriture_SansSession_RefuseeMemeHorsService()
    {
        using var db = ContexteSansSession();
        db.Sections.Add(new Section { Code = "999", Libelle = "Test" });
        Assert.Throws<AccesRefuse>(() => db.SaveChanges());
    }

    [Fact]
    public void ChargeEtude_EpnNonAffecte_Refuse()
    {
        var (c, _, ensea) = Preparer();
        using var db = NouveauContexte("aya");
        var e = Assert.Throws<AccesRefuse>(() => new ServiceMouvements(db).Ajouter(c, ensea, AgentDe(ensea), MouvementsTests.Glissement));
        Assert.Equal("L'EPN ENSEA ne vous est pas affecté.", e.Message);
    }

    [Fact]
    public void ChargeEtude_EpnAffecte_Autorise()
    {
        var (c, inphb, _) = Preparer();
        using var db = NouveauContexte("aya");
        var id = new ServiceMouvements(db).Ajouter(c, inphb, AgentDe(inphb), MouvementsTests.Glissement).Id;
        new ServiceMouvements(db).JoindrePiece(id, "arrete.pdf", [1]);
        new ServiceMouvements(db).Valider(id);
    }

    [Fact]
    public void ChargeEtude_PieceSurEpnNonAffecte_Refuse()
    {
        var (c, _, ensea) = Preparer();
        int id;
        using (var db = NouveauContexte()) id = new ServiceMouvements(db).Ajouter(c, ensea, AgentDe(ensea), MouvementsTests.Glissement).Id;
        using var db2 = NouveauContexte("aya");
        Assert.Throws<AccesRefuse>(() => new ServiceMouvements(db2).JoindrePiece(id, "arrete.pdf", [1]));
    }

    [Fact]
    public void ChefEquipe_EpnDeSonEquipe_PeutValider()
    {
        using var db = NouveauContexte();
        Assert.True(SessionDe(db, "chef").PeutValider("INPHB"));
        Assert.False(SessionDe(db, "chef").PeutValider("ENSEA"));
        Assert.False(SessionDe(db, "aya").PeutValider("INPHB"));
        Assert.True(SessionDe(db, "admin").PeutValider("ENSEA"));
    }

    [Fact]
    public void ChargeEtude_OuvrirCampagne_Refuse()
    {
        using var db = NouveauContexte("aya");
        Assert.Equal("Action réservée à l'administrateur.", Assert.Throws<AccesRefuse>(() => new ServiceCampagne(db).Ouvrir(2027)).Message);
    }

    [Fact]
    public void ChargeEtude_CreerCompte_Refuse()
    {
        using var db = NouveauContexte("aya");
        Assert.Throws<AccesRefuse>(() => new ServiceComptes(db).Creer("x", "X", Profil.ChargeEtude, "Budget2027!"));
    }

    [Fact]
    public void PremierAdministrateur_SansSession_UneSeuleFois()
    {
        using var db = ContexteSansSession(avecUtilisateurs: false);
        var admin = new ServiceComptes(db).CreerPremierAdministrateur("root", "Administrateur", "Budget2027!");
        Assert.Equal(Profil.Administrateur, admin.Profil);
        Assert.Throws<ErreurMetier>(() => new ServiceComptes(db).CreerPremierAdministrateur("root2", "Autre", "Budget2027!"));
    }

    [Fact]
    public void Cloturer_DejaCloturee_SansErreur()
    {
        var (c, _, _) = Preparer();
        using var db = NouveauContexte();
        new ServiceCampagne(db).Cloturer(c);
        new ServiceCampagne(db).Cloturer(c);
    }

    [Fact]
    public void Cloturer_Inconnue_ErreurMetier()
    {
        using var db = NouveauContexte();
        Assert.Equal("Campagne 999 introuvable.", Assert.Throws<ErreurMetier>(() => new ServiceCampagne(db).Cloturer(999)).Message);
    }
}
