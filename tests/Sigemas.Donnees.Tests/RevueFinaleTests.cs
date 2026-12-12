using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Securite;
using Sigemas.Donnees.Services;
using Sigemas.Noyau;

namespace Sigemas.Donnees.Tests;

/// <summary>Corrections issues de la revue finale du lot L0.</summary>
public class RevueFinaleTests : BaseDeTest
{
    private (int ExerciceId, int EpnId) Preparer()
    {
        using var db = NouveauContexte();
        var c = new ServiceExercice(db).Ouvrir(2027);
        var (_, epn) = AjouterEpn(db, c.Id);
        db.LignesBudget.Add(new LigneBudgetSaisie { ExerciceId = c.Id, EpnId = epn.Id, Code = "661100", Population = Population.Permanent });
        db.SaveChanges();
        return (c.Id, epn.Id);
    }

    [Fact]
    public void ConnexionEchouee_NEnregistrePasLesModificationsEnAttente()
    {
        Preparer();
        using (var db = ContexteSansSession())
        {
            db.LignesBudget.Single().Ajustement = 99m;
            Assert.Throws<AccesRefuse>(() => db.SaveChanges());
            Assert.Throws<ErreurMetier>(() => new ServiceComptes(db).Connecter("inconnu", "x", "POSTE"));
        }
        using var db2 = NouveauContexte();
        Assert.Equal(0m, db2.LignesBudget.Single().Ajustement);
    }

    [Fact]
    public void EcrireJournal_AvecModificationEnAttente_Refuse()
    {
        Preparer();
        using (var db = NouveauContexte())
        {
            db.LignesBudget.Single().Ajustement = 99m;
            Assert.Throws<ErreurMetier>(() => new ServiceJournal(db).Ecrire(ActionJournal.Export, "Fiche", "1", null, null));
        }
        using var db2 = NouveauContexte();
        Assert.Equal(0m, db2.LignesBudget.Single().Ajustement);
    }

    [Fact]
    public void Verifier_DerniereLigneSupprimee_SignaleLaRupture()
    {
        Preparer();
        using var db = NouveauContexte();
        var derniere = db.Journal.Max(j => j.Id);
        db.Database.ExecuteSql($"DELETE FROM Journal WHERE Id = {derniere}");
        var r = new ServiceJournal(db).Verifier();
        Assert.False(r.Integre);
        Assert.Equal(derniere, r.PremiereLigneEnRupture);
    }

    [Fact]
    public void Verifier_ChaineRecalculeeDepuisUneLigne_SignaleLaRupture()
    {
        Preparer();
        using var db = NouveauContexte();
        var lignes = db.Journal.AsNoTracking().OrderBy(j => j.Id).ToList();
        var precedente = lignes[^2].EmpreintePrecedente;
        foreach (var l in lignes.TakeLast(2))
        {
            if (l == lignes[^2]) l.NouvelleValeur = "falsifié";
            var e = Sigemas.Noyau.Audit.Empreinte.Calculer(precedente, l.Contenu());
            db.Database.ExecuteSql($"UPDATE Journal SET NouvelleValeur = {l.NouvelleValeur}, EmpreintePrecedente = {precedente}, Empreinte = {e} WHERE Id = {l.Id}");
            precedente = e;
        }
        Assert.False(new ServiceJournal(db).Verifier().Integre);
    }

    [Fact]
    public void RefusParUneGarde_LeContexteResteUtilisable()
    {
        var (c, e) = Preparer();
        int agent = AgentDe(e);
        using (var db = NouveauContexte("aya"))
        {
            var s = new ServiceMouvements(db);
            var id = s.Ajouter(c, e, agent, MouvementsTests.Glissement).Id;
            s.JoindrePiece(id, "arrete.pdf", [1]);
            s.Valider(id);
        }
        using (var db = NouveauContexte())
        {
            foreach (var l in db.Comptes.AsNoTracking().Where(x => x.Code != "661100" || x.Population != Population.Permanent).ToList())
                db.LignesBudget.Add(new LigneBudgetSaisie { ExerciceId = c, EpnId = e, Code = l.Code, Population = l.Population, Actuel = 100_000_000m });
            db.LignesBudget.Single(x => x.Code == "661100" && x.Population == Population.Permanent).Actuel = 100_000_000m;
            db.SaveChanges();
        }
        using (var db = NouveauContexte("chef"))
        {
            new ServiceValidation(db).Valider(c, e);
            Assert.Throws<ErreurMetier>(() => new ServiceMouvements(db).Ajouter(c, e, agent, MouvementsTests.Glissement with { DateEffet = new(2026, 9, 1) }));
            new ServiceValidation(db).Rouvrir(c, e, "Correction");
            db.SaveChanges();
        }
        using var db2 = NouveauContexte();
        Assert.Single(db2.Mouvements);
    }

    [Fact]
    public void EchecEcritureJournal_RienNEstEnregistreEtLeContexteRepart()
    {
        Preparer();
        using (var db = NouveauContexte())
        {
            db.Horloge = new HorlogeEnPanne();
            db.LignesBudget.Single().Ajustement = 7m;
            Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
            db.Horloge = TimeProvider.System;
            Assert.Equal(0m, db.LignesBudget.Single().Ajustement);   // le contexte ne garde pas une valeur annulée en base
            db.SaveChanges();
            Assert.DoesNotContain(db.ChangeTracker.Entries(), x => x.State != EntityState.Unchanged);
        }
        using var db2 = NouveauContexte();
        Assert.Equal(0m, db2.LignesBudget.Single().Ajustement);
        Assert.True(new ServiceJournal(db2).Verifier().Integre);
    }

    [Fact]
    public void Fiche_EpnNonAffecte_Refuse()
    {
        var (c, _) = Preparer();
        int ensea;
        using (var db = NouveauContexte()) ensea = AjouterEpn(db, c, "ENSEA").Epn.Id;
        using var db2 = NouveauContexte("aya");
        Assert.Throws<AccesRefuse>(() => new ServiceFiche(db2).Calculer(c, ensea));
        Assert.Throws<AccesRefuse>(() => new ServiceValidation(db2).DerniereVersion(c, ensea));
    }

    private sealed class HorlogeEnPanne : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => throw new InvalidOperationException("horloge en panne");
    }
}
