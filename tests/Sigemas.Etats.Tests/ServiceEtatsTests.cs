using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Services;
using Sigemas.Donnees.Tests;
using Sigemas.Noyau;

namespace Sigemas.Etats.Tests;

public class ServiceEtatsTests : BaseDeTest
{
    private (int C, int E) Preparer()
    {
        using var db = NouveauContexte();
        var c = new ServiceExercice(db).Ouvrir(2027).Id;
        return (c, AjouterEpn(db, c).Epn.Id);
    }

    [Fact]
    public void Fiche_EpnVide_ToutAZero()
    {
        var (c, e) = Preparer();
        using var db = NouveauContexte("aya");
        var etat = new ServiceEtats(db).Fiche(c, e);
        Assert.Equal(("INPHB", 2027, "Section 333 · Ministère de l'Enseignement Supérieur et de la Recherche Scientifique"),
            (etat.EnTete.CodeEpn, etat.EnTete.ExerciceN1, etat.EnTete.Section));
        Assert.All(etat.Lignes, l => Assert.Equal(0m, l.Projet));
        Assert.Equal(60, etat.Lignes.Count(l => l.Genre == GenreLigne.Compte));
        Assert.True(etat.Identification.Provisoire);
        Assert.Equal("aya", etat.Identification.Utilisateur);
        Assert.Equal(6, etat.EnTete.MoisReference);
    }

    [Fact]
    public void Fiche_ReprendLeMoisDeReferenceDeLExercice()
    {
        var (c, e) = Preparer();
        using (var db = NouveauContexte())
            new ServiceExercice(db).ModifierParametres(c, db.Exercices.Single().Parametres with { MoisReference = 5 });
        using var db2 = NouveauContexte("aya");
        Assert.Equal(5, new ServiceEtats(db2).Fiche(c, e).EnTete.MoisReference);
    }

    [Fact]
    public void Fiche_AvecBudgetEtComplements()
    {
        var (c, e) = Preparer();
        using (var db = NouveauContexte())
        {
            var b = new ServiceBudget(db);
            b.EnregistrerLigne(c, e, CleCompte.Permanent("661100"), 0, 1_000_000m, 0, 0, 0, null);
            b.EnregistrerHistorique(c, e, [(2025, 10m, 4m)]);
            b.EnregistrerComplement(c, e, "évènement", "commentaire", null);
        }
        using var db2 = NouveauContexte();
        var etat = new ServiceEtats(db2).Fiche(c, e);
        Assert.Equal(1_000_000m, etat.Lignes.Last().Actuel);
        Assert.Equal(6m, etat.Historique.Single().Disponible);
        Assert.Equal(("évènement", "commentaire"), (etat.Evenements, etat.Commentaire));
    }

    [Fact]
    public void JournaliserExport_EcritUneLigne()
    {
        var (c, e) = Preparer();
        using (var db = NouveauContexte("aya")) new ServiceEtats(db).JournaliserExport(c, e, "Fiche_INPHB_2027.pdf");
        using var db2 = NouveauContexte();
        var j = db2.Journal.AsNoTracking().Where(x => x.Action == ActionJournal.Export).ToList().Single();
        Assert.Equal(("INPHB", "aya"), (j.CodeEpn, j.Utilisateur));
        Assert.Contains("Fiche_INPHB_2027.pdf", j.NouvelleValeur);
    }

    [Fact]
    public void Courrier_EntreesValideesNominatives()
    {
        var (c, e) = Preparer();
        using (var db = NouveauContexte("aya"))
        {
            var s = new ServiceMouvements(db);
            var valide = s.Ajouter(c, e, AgentDe(e), MouvementsTests.Glissement);
            s.JoindrePiece(valide.Id, "arrete.pdf", [1]);
            s.Valider(valide.Id);
            s.Ajouter(c, e, AgentDe(e), MouvementsTests.Glissement with { DateEffet = new(2027, 3, 1) }); // brouillon : absent
        }
        using var db2 = NouveauContexte("aya");
        var courrier = new ServiceEtats(db2).Courrier(c, e);
        var mesure = Assert.Single(courrier.Mesures);
        var ligne = Assert.Single(mesure.Lignes);
        Assert.Equal(MatriculeAuto, ligne.Matricule);
        Assert.True(ligne.Total > 0);
    }
}
