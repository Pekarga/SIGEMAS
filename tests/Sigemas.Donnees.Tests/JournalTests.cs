using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Securite;
using Sigemas.Donnees.Services;
using Sigemas.Noyau;

namespace Sigemas.Donnees.Tests;

public class JournalTests : BaseDeTest
{
    private (int CampagneId, int EpnId) Preparer()
    {
        using var db = NouveauContexte();
        var c = new ServiceCampagne(db).Ouvrir(2027);
        var (_, epn) = AjouterEpn(db, c.Id, "INPHB");
        return (c.Id, epn.Id);
    }

    [Fact]
    public void Journal_CreationMouvement_UneLigneAvecUtilisateurEtPoste()
    {
        var (c, e) = Preparer();
        int id;
        using (var db = NouveauContexte("aya"))
        {
            db.Session = db.Session! with { Poste = "POSTE-DCB-07" };
            id = new ServiceMouvements(db).Ajouter(c, e, AgentDe(e), MouvementsTests.Glissement).Id;
        }
        using var db2 = NouveauContexte();
        var ligne = db2.Journal.Single(j => j.TypeObjet == "MouvementSaisi" && j.IdObjet == id.ToString());
        Assert.Equal(("aya", "POSTE-DCB-07", ActionJournal.Creation, "INPHB"), (ligne.Utilisateur, ligne.Poste, ligne.Action, ligne.CodeEpn));
        Assert.Contains("GlissementCategoriel", ligne.NouvelleValeur);
    }

    [Fact]
    public void Journal_Modification_AncienneEtNouvelleValeur()
    {
        var (c, e) = Preparer();
        using (var db = NouveauContexte())
        {
            db.LignesBudget.Add(new LigneBudgetSaisie { CampagneId = c, EpnId = e, Code = "661100", Population = Population.Permanent });
            db.SaveChanges();
            db.LignesBudget.Single().Ajustement = 10m;
            db.SaveChanges();
        }
        using var db2 = NouveauContexte();
        var ligne = db2.Journal.Single(j => j.TypeObjet == "LigneBudgetSaisie" && j.Action == ActionJournal.Modification);
        Assert.Contains("\"Ajustement\":0", ligne.AncienneValeur);
        Assert.Contains("\"Ajustement\":10", ligne.NouvelleValeur);
        Assert.DoesNotContain("Actuel", ligne.NouvelleValeur);
    }

    [Fact]
    public void Journal_ModifierUneLigne_Refuse()
    {
        Preparer();
        using var db = NouveauContexte();
        db.Journal.First().Utilisateur = "pirate";
        Assert.Equal("Le journal ne peut être ni modifié ni supprimé.", Assert.Throws<ErreurMetier>(() => db.SaveChanges()).Message);
    }

    [Fact]
    public void Journal_SupprimerUneLigne_Refuse()
    {
        Preparer();
        using var db = NouveauContexte();
        db.Journal.Remove(db.Journal.First());
        Assert.Throws<ErreurMetier>(() => db.SaveChanges());
    }

    [Fact]
    public void Verifier_JournalIntact_Integre()
    {
        Preparer();
        using var db = NouveauContexte();
        var r = new ServiceJournal(db).Verifier();
        Assert.True(r.Integre);
        Assert.Null(r.PremiereLigneEnRupture);
        Assert.True(r.NombreDeLignes >= 5);
    }

    [Fact]
    public void Verifier_LigneSupprimeeEnSql_SignaleLaRupture()
    {
        Preparer();
        using var db = NouveauContexte();
        db.Database.ExecuteSqlRaw("DELETE FROM Journal WHERE Id = 3");
        var r = new ServiceJournal(db).Verifier();
        Assert.False(r.Integre);
        Assert.Equal(4, r.PremiereLigneEnRupture);
    }

    [Fact]
    public void Verifier_ValeurModifieeEnSql_SignaleLaRupture()
    {
        Preparer();
        using var db = NouveauContexte();
        db.Database.ExecuteSqlRaw("UPDATE Journal SET NouvelleValeur = 'falsifié' WHERE Id = 2");
        Assert.Equal(2, new ServiceJournal(db).Verifier().PremiereLigneEnRupture);
    }

    [Fact]
    public void Connexion_EchoueeEtReussie_Journalisees()
    {
        using (var db = ContexteSansSession())
        {
            var s = new ServiceComptes(db);
            Assert.Throws<ErreurMetier>(() => s.Connecter("aya", "mauvais!!", "POSTE-A"));
            s.Connecter("aya", MotDePasseTest, "POSTE-A");
        }
        using var db2 = NouveauContexte();
        var lignes = db2.Journal.Where(j => j.Action == ActionJournal.Connexion || j.Action == ActionJournal.EchecConnexion).OrderBy(j => j.Id).ToList();
        Assert.Equal([ActionJournal.EchecConnexion, ActionJournal.Connexion], lignes.Select(l => l.Action));
        Assert.All(lignes, l => Assert.Equal(("aya", "POSTE-A"), (l.Utilisateur, l.Poste)));
        Assert.True(new ServiceJournal(db2).Verifier().Integre);
    }

    [Fact]
    public void Consulter_ParEpnEtAction()
    {
        var (c, e) = Preparer();
        using (var db = NouveauContexte("aya")) new ServiceMouvements(db).Ajouter(c, e, AgentDe(e), MouvementsTests.Glissement);
        using var db2 = NouveauContexte("chef");
        var lignes = new ServiceJournal(db2).Consulter("INPHB", "aya", null, null, ActionJournal.Creation);
        Assert.Single(lignes);
        Assert.Empty(new ServiceJournal(db2).Consulter("INPHB", null, DateTime.UtcNow.AddDays(1), null, null));
    }

    [Fact]
    public void Consulter_ChargeEtude_Refuse()
    {
        using var db = NouveauContexte("aya");
        Assert.Throws<AccesRefuse>(() => new ServiceJournal(db).Consulter(null, null, null, null, null));
    }

    [Fact]
    public void Ecrire_ExportJournalise()
    {
        using var db = NouveauContexte();
        new ServiceJournal(db).Ecrire(ActionJournal.Export, "FicheBudgetaire", "INPHB-2027", "INPHB", "fiche.pdf");
        Assert.Equal("fiche.pdf", db.Journal.Single(j => j.Action == ActionJournal.Export).NouvelleValeur);
        Assert.True(new ServiceJournal(db).Verifier().Integre);
    }
}
