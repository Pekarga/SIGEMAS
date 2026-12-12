using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Securite;
using Sigemas.Donnees.Services;
using Sigemas.Noyau;

namespace Sigemas.Donnees.Tests;

public class DroitsTests : BaseDeTest
{
    private (int ExerciceId, int Inphb, int Ensea) Preparer()
    {
        using var db = NouveauContexte();
        var c = new ServiceExercice(db).Ouvrir(2027);
        var (_, inphb) = AjouterEpn(db, c.Id, "INPHB");
        var (_, ensea) = AjouterEpn(db, c.Id, "ENSEA");
        return (c.Id, inphb.Id, ensea.Id);
    }

    [Fact]
    public void Ecriture_SansSession_Refusee()
    {
        using var db = ContexteSansSession();
        var e = Assert.Throws<AccesRefuse>(() => new ServiceExercice(db).Ouvrir(2027));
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
    public void DeuxProfilsSeulement()
        => Assert.Equal([Profil.ChargeEtude, Profil.ChefEquipe], Enum.GetValues<Profil>());

    [Fact]
    public void ChefEquipe_GereLePoste_EtValideTousLesEpn()
    {
        using var db = NouveauContexte();
        Assert.True(SessionDe(db, "chef").PeutValider("INPHB"));
        Assert.True(SessionDe(db, "chef").PeutValider("ENSEA"));
        Assert.True(SessionDe(db, "chef").GereLePoste);
        Assert.False(SessionDe(db, "aya").PeutValider("INPHB"));
        Assert.False(SessionDe(db, "aya").GereLePoste);
    }

    [Fact]
    public void ChargeEtude_OuvreLExerciceSurSonPoste()
    {
        using var db = NouveauContexte("aya");
        Assert.Equal(2027, new ServiceExercice(db).Ouvrir(2027).ExerciceN1);
    }

    [Fact]
    public void ChargeEtude_AjouteUnEpn_QuiLuiEstAffecte()
    {
        int c;
        using (var db = NouveauContexte("aya")) c = new ServiceExercice(db).Ouvrir(2027).Id;
        using (var db = NouveauContexte("aya"))
        {
            var epn = new ServiceReferentiels(db).AjouterEpn(c, "328", "MINISTERE DU PLAN", "26020", "ENSEA", "Ecole Nationale Supérieure de Statistiques", TypeEpn.EPA);
            Assert.True(SessionDe(db, "aya").PeutSaisir("26020"));
            new ServiceReferentiels(db).ModifierEpn(epn.Id, "328", "MINISTERE DU PLAN", "26020", "ENSEA", "ENSEA d'Abidjan", TypeEpn.EPA, null);
        }
    }

    [Fact]
    public void ChargeEtude_ModifieUnEpnQuiNeLuiEstPasAffecte_Refuse()
    {
        var (_, _, ensea) = Preparer();
        using var db = NouveauContexte("aya");
        Assert.Equal("L'EPN ENSEA ne vous est pas affecté.", Assert.Throws<AccesRefuse>(() =>
            new ServiceReferentiels(db).ModifierEpn(ensea, "333", "X", "ENSEA", "ENSEA", "Autre nom", TypeEpn.EPA, null)).Message);
    }

    [Fact]
    public void ChargeEtude_Cloturer_ReserveAuChefDEquipe()
    {
        var (c, _, _) = Preparer();
        using var db = NouveauContexte("aya");
        Assert.Equal("Action réservée au chef d'équipe.", Assert.Throws<AccesRefuse>(() => new ServiceExercice(db).Cloturer(c)).Message);
    }

    [Fact]
    public void ChargeEtude_CreerCompte_Refuse()
    {
        using var db = NouveauContexte("aya");
        Assert.Throws<AccesRefuse>(() => new ServiceComptes(db).Creer("x", "X", Profil.ChargeEtude, "Budget2027!"));
    }

    [Theory]
    [InlineData(Profil.ChargeEtude)]
    [InlineData(Profil.ChefEquipe)]
    public void PremierCompte_SansSession_ProfilChoisi_UneSeuleFois(Profil profil)
    {
        using var db = ContexteSansSession(avecUtilisateurs: false);
        Assert.Equal(profil, new ServiceComptes(db).CreerPremierCompte("root", "Premier", profil, "Budget2027!").Profil);
        Assert.Equal("Le premier compte de ce poste existe déjà.",
            Assert.Throws<ErreurMetier>(() => new ServiceComptes(db).CreerPremierCompte("root2", "Autre", profil, "Budget2027!")).Message);
    }

    [Fact]
    public void Cloturer_DejaClos_SansErreur()
    {
        var (c, _, _) = Preparer();
        using var db = NouveauContexte();
        new ServiceExercice(db).Cloturer(c);
        new ServiceExercice(db).Cloturer(c);
    }

    [Fact]
    public void Cloturer_Inconnue_ErreurMetier()
    {
        using var db = NouveauContexte();
        Assert.Equal("Exercice 999 introuvable.", Assert.Throws<ErreurMetier>(() => new ServiceExercice(db).Cloturer(999)).Message);
    }
}
