using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees.Securite;
using Sigemas.Donnees.Services;
using Sigemas.Noyau;

namespace Sigemas.Donnees.Tests;

/// <summary>Lot L3 : budget par compte et compléments de la fiche (historique d'exécution, évènements, commentaire).</summary>
public class BudgetTests : BaseDeTest
{
    private static readonly CleCompte Cat = CleCompte.Permanent("661100");

    private (int C, int E) Preparer()
    {
        using var db = NouveauContexte();
        var c = new ServiceExercice(db).Ouvrir(2027).Id;
        return (c, AjouterEpn(db, c).Epn.Id);
    }

    private void Ligne(string qui, int c, int e, decimal actuel, decimal ajustement = 0m, string? observation = null, decimal vote = 0m)
    {
        using var db = NouveauContexte(qui);
        new ServiceBudget(db).EnregistrerLigne(c, e, Cat, vote, actuel, 0m, 0m, ajustement, observation);
    }

    [Fact]
    public void ReprendreProjetEpn_LeProjetRetenuEgaleLaDemande()
    {
        var (c, e) = Preparer();
        var res = CleCompte.Permanent("663300");
        using (var db = NouveauContexte())
        {
            new ServiceBudget(db).EnregistrerLigne(c, e, Cat, 0m, 1_000_000m, 0m, 1_300_000m, 0m, null);
            new ServiceBudget(db).EnregistrerLigne(c, e, res, 0m, 200_000m, 0m, 0m, 0m, null); // pas de demande : inchangé
        }
        using (var db = NouveauContexte("aya")) Assert.Equal(1, new ServiceBudget(db).ReprendreProjetEpn(c, e));
        using var db2 = NouveauContexte();
        var f = new ServiceFiche(db2).Calculer(c, e).Fiche;
        var l = f.Lignes.Single(x => x.Compte.Cle == Cat);
        Assert.Equal((300_000m, 1_300_000m, 0m, "Repris du projet de l'EPN"), (l.Ajustement, l.Projet, l.Ecart, l.Observation));
        Assert.Equal((0m, 200_000m), f.Lignes.Single(x => x.Compte.Cle == res) is var r ? (r.Ajustement, r.Projet) : default);
        Assert.Contains(db2.Journal.ToList(), j => j.NouvelleValeur == "Projet de l'EPN repris sur 1 compte(s)");
    }

    [Fact]
    public void ReprendreProjetEpn_EpnNonAffecte_Refuse()
    {
        var (c, _) = Preparer();
        int autre;
        using (var db = NouveauContexte()) autre = AjouterEpn(db, c, "ENSEA").Epn.Id;
        using var aya = NouveauContexte("aya");
        Assert.Throws<AccesRefuse>(() => new ServiceBudget(aya).ReprendreProjetEpn(c, autre));
    }

    [Fact]
    public void EnregistrerLigne_PuisFiche_ColonnesRemplies()
    {
        var (c, e) = Preparer();
        Ligne("admin", c, e, 1_000_000m, -50_000m, "Départs non remplacés", vote: 900_000m);
        using var db = NouveauContexte();
        var l = new ServiceFiche(db).Calculer(c, e).Fiche.Lignes.Single(x => x.Compte.Cle == Cat);
        Assert.Equal((900_000m, 1_000_000m, -50_000m, 950_000m, "Départs non remplacés"), (l.Vote, l.Actuel, l.Ajustement, l.Projet, l.Observation));
    }

    [Fact]
    public void EnregistrerLigne_DeuxFois_MetAJour()
    {
        var (c, e) = Preparer();
        Ligne("admin", c, e, 1_000_000m);
        Ligne("admin", c, e, 2_000_000m);
        using var db = NouveauContexte();
        Assert.Equal(2_000_000m, db.LignesBudget.Single().Actuel);
    }

    [Fact]
    public void EnregistrerLigne_MontantNegatif_Refuse()
    {
        var (c, e) = Preparer();
        Assert.Equal("Les montants voté, actuel, exécution et demande ne peuvent pas être négatifs.",
            Assert.Throws<ErreurMetier>(() => Ligne("admin", c, e, -1m)).Message);
    }

    [Fact]
    public void EnregistrerLigne_CompteInconnu_Refuse()
    {
        var (c, e) = Preparer();
        using var db = NouveauContexte();
        Assert.Equal("Compte 999999 inconnu.", Assert.Throws<ErreurMetier>(
            () => new ServiceBudget(db).EnregistrerLigne(c, e, CleCompte.Permanent("999999"), 0, 1, 0, 0, 0, null)).Message);
    }

    [Fact]
    public void EnregistrerLigne_AjustementParChargeEtude_Refuse()
    {
        var (c, e) = Preparer();
        Assert.Equal("Ajustements et observations réservés au chef d'équipe.",
            Assert.Throws<AccesRefuse>(() => Ligne("aya", c, e, 1_000m, ajustement: 10m)).Message);
    }

    [Fact]
    public void EnregistrerLigne_ChargeEtude_GardeLAjustementDuChef()
    {
        var (c, e) = Preparer();
        Ligne("chef", c, e, 1_000m, ajustement: 10m, observation: "vu");
        Ligne("aya", c, e, 2_000m, ajustement: 10m, observation: "vu");
        using var db = NouveauContexte();
        var l = db.LignesBudget.Single();
        Assert.Equal((2_000m, 10m, "vu"), (l.Actuel, l.Ajustement, l.Observation));
    }

    [Fact]
    public void EnregistrerLigne_EpnNonAffecte_Refuse()
    {
        using var db0 = NouveauContexte();
        var c = new ServiceExercice(db0).Ouvrir(2027).Id;
        var autre = AjouterEpn(db0, c, "ENSEA").Epn.Id;
        Assert.Throws<AccesRefuse>(() => Ligne("aya", c, autre, 1m));
    }

    [Fact]
    public void EnregistrerLigne_FicheValidee_Refuse()
    {
        var (c, e) = Preparer();
        Ligne("aya", c, e, 1_000m);
        using (var db = NouveauContexte("chef")) new ServiceValidation(db).Valider(c, e);
        Assert.Equal(GardeFicheValidee.Refus, Assert.Throws<ErreurMetier>(() => Ligne("aya", c, e, 2_000m)).Message);
        using var db2 = NouveauContexte();
        Assert.Equal(GardeFicheValidee.Refus, Assert.Throws<ErreurMetier>(() => new ServiceBudget(db2).EnregistrerComplement(c, e, "x", null, null)).Message);
    }

    [Fact]
    public void EnregistrerHistorique_RemplaceLesAnnees()
    {
        var (c, e) = Preparer();
        using (var db = NouveauContexte("aya"))
        {
            var s = new ServiceBudget(db);
            s.EnregistrerHistorique(c, e, [(2021, 3_039_540_585m, 3_028_855_130m), (2022, 1m, 1m)]);
            s.EnregistrerHistorique(c, e, [(2024, 1_789_970_686m, 1_775_933_623m)]);
        }
        using var db2 = NouveauContexte();
        var h = new ServiceBudget(db2).Complements(c, e).Historique;
        Assert.Equal([(2024, 1_789_970_686m, 1_775_933_623m)], h.Select(x => (x.Annee, x.BudgetFinal, x.Execution)));
    }

    [Theory]
    [InlineData(2020)]
    [InlineData(2026)]
    public void EnregistrerHistorique_AnneeHorsPlage_Refuse(int annee)
    {
        var (c, e) = Preparer();
        using var db = NouveauContexte();
        Assert.Equal("L'historique d'exécution porte sur les années 2021 à 2025.",
            Assert.Throws<ErreurMetier>(() => new ServiceBudget(db).EnregistrerHistorique(c, e, [(annee, 1m, 1m)])).Message);
    }

    [Fact]
    public void EnregistrerComplement_RelectureIdentique()
    {
        var (c, e) = Preparer();
        using (var db = NouveauContexte("aya"))
        {
            new ServiceBudget(db).EnregistrerComplement(c, e, "Transfert de 12 agents en 2026", "Projet conforme au cadrage", null);
            new ServiceBudget(db).EnregistrerComplement(c, e, "Transfert de 12 agents en 2026", "Projet revu", "Repris");
        }
        using var db2 = NouveauContexte();
        var k = new ServiceBudget(db2).Complements(c, e).Complement!;
        Assert.Equal(("Transfert de 12 agents en 2026", "Projet revu", "Repris"), (k.Evenements, k.Commentaire, k.PriseEnCompte));
        Assert.Equal(1, db2.ComplementsFiche.AsNoTracking().Count());
    }
}

public class BudgetArrondiTests : BaseDeTest
{
    [Fact]
    public void EnregistrerLigne_MontantsArrondisAuFranc_ChargeEtudePeutResaisir()
    {
        int c, e;
        using (var db = NouveauContexte())
        {
            c = new ServiceExercice(db).Ouvrir(2027).Id;
            e = AjouterEpn(db, c).Epn.Id;
        }
        using (var db = NouveauContexte("chef"))
            new ServiceBudget(db).EnregistrerLigne(c, e, CleCompte.Permanent("661100"), 0, 1_000.6m, 0, 0, 10.4567m, null);
        using (var db = NouveauContexte())
        {
            var l = db.LignesBudget.Single();
            Assert.Equal((1_001m, 10m), (l.Actuel, l.Ajustement));
        }
        using var db2 = NouveauContexte("aya");
        new ServiceBudget(db2).EnregistrerLigne(c, e, CleCompte.Permanent("661100"), 0, 2_000m, 0, 0, 10m, null);
    }
}
