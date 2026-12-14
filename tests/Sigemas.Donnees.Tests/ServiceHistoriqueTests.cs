using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees.Services;
using Sigemas.Noyau;

namespace Sigemas.Donnees.Tests;

public class ServiceHistoriqueTests : BaseDeTest
{
    private (int C27, int C28) Preparer(decimal actuel2028 = 1_500m)
    {
        using var db = NouveauContexte();
        var c27 = new ServiceExercice(db).Ouvrir(2027).Id;
        var inphb = AjouterEpn(db, c27).Epn.Id;
        var ensea = AjouterEpn(db, c27, "ENSEA").Epn.Id;
        new ServiceBudget(db).EnregistrerLigne(c27, inphb, CleCompte.Permanent("661100"), 0m, 1_000m, 0m, 0m, 0m, null);
        new ServiceBudget(db).EnregistrerLigne(c27, ensea, CleCompte.Permanent("661200"), 0m, 400m, 0m, 0m, 0m, null);
        new ServiceExercice(db).Cloturer(c27);
        var c28 = new ServiceExercice(db).Ouvrir(2028).Id;
        var inphb28 = db.Epns.Single(e => e.ExerciceId == c28 && e.Code == "INPHB").Id;
        new ServiceBudget(db).EnregistrerLigne(c28, inphb28, CleCompte.Permanent("661100"), 0m, actuel2028, 0m, 0m, 0m, null);
        return (c27, c28);
    }

    [Fact]
    public void Cloturer_FigeLesFichesDesEpn()
    {
        var (c27, _) = Preparer();
        using var db = NouveauContexte();
        var figees = db.FichesFigees.AsNoTracking().Where(f => f.ExerciceId == c27).OrderBy(f => f.CodeEpn).ToList();
        Assert.Equal(["ENSEA", "INPHB"], figees.Select(f => f.CodeEpn));
        Assert.Equal("333", figees[0].CodeSection);
    }

    [Fact]
    public void Montants_ExerciceClos_LitLesMontantsFiges()
    {
        var (c27, _) = Preparer();
        using (var db = NouveauContexte()) db.Database.ExecuteSqlRaw("UPDATE LignesBudget SET Actuel = 999999 WHERE ExerciceId = {0}", c27);
        using var db2 = NouveauContexte();
        var m = new ServiceHistorique(db2).Montants(c27);
        Assert.Equal(1_000m, m.Where(x => x.CodeEpn == "INPHB").Sum(x => x.Montants.Projet));
    }

    [Fact]
    public void Comparer_ParEpn()
    {
        var (c27, c28) = Preparer();
        using var db = NouveauContexte();
        var r = new ServiceHistorique(db).Comparer(c27, c28, AxeComparaison.Epn, null);
        Assert.Equal((2027, 2028), (r.ExerciceA, r.ExerciceB));
        var inphb = r.Lignes.Single(l => l.Cle == "INPHB");
        Assert.Equal((1_000m, 1_500m, true), (inphb.A.Projet, inphb.B.Projet, inphb.Depasse));
        var ensea = r.Lignes.Single(l => l.Cle == "ENSEA");
        Assert.Equal((400m, 0m), (ensea.A.Projet, ensea.B.Projet));
        Assert.Equal(1_400m, r.Total.A.Projet);
    }

    [Fact]
    public void Comparer_ParSectionEtParCompte()
    {
        var (c27, c28) = Preparer();
        using var db = NouveauContexte();
        var s = new ServiceHistorique(db);
        var section = Assert.Single(s.Comparer(c27, c28, AxeComparaison.Section, null).Lignes);
        Assert.Equal(("333", 1_400m, 1_500m), (section.Cle, section.A.Projet, section.B.Projet));
        var comptes = s.Comparer(c27, c28, AxeComparaison.Compte, null).Lignes;
        Assert.Equal(["661100 (Permanent)", "661200 (Permanent)"], comptes.Select(l => l.Cle));
        Assert.Contains("Fonctionnaires de catégorie A", comptes[0].Libelle);
    }

    [Fact]
    public void Comparer_FiltreSurUnEpn()
    {
        var (c27, c28) = Preparer();
        using var db = NouveauContexte();
        var l = Assert.Single(new ServiceHistorique(db).Comparer(c27, c28, AxeComparaison.Compte, "INPHB").Lignes);
        Assert.Equal("661100 (Permanent)", l.Cle);
    }

    [Fact]
    public void Comparer_ChargeEtude_SonPerimetre()
    {
        var (c27, c28) = Preparer();
        using var db = NouveauContexte("aya");
        Assert.Equal(["INPHB"], new ServiceHistorique(db).Comparer(c27, c28, AxeComparaison.Epn, null).Lignes.Select(l => l.Cle));
    }

    [Fact]
    public void ControlerFiche_EcartAvecLExercicePrecedent_Ci12()
    {
        var (_, c28) = Preparer();
        using var db = NouveauContexte();
        var e = db.Epns.Single(x => x.ExerciceId == c28 && x.Code == "INPHB").Id;
        var a = Assert.Single(new ServiceControles(db).ControlerFiche(c28, e), x => x.Code == "CI-12");
        Assert.Contains("+50,0 %", a.Message);
        Assert.Contains("2027", a.Message);
    }

    [Fact]
    public void ControlerFiche_DansLeSeuil_PasDeCi12()
    {
        var (_, c28) = Preparer(actuel2028: 1_050m);
        using var db = NouveauContexte();
        var e = db.Epns.Single(x => x.ExerciceId == c28 && x.Code == "INPHB").Id;
        Assert.DoesNotContain(new ServiceControles(db).ControlerFiche(c28, e), x => x.Code == "CI-12");
    }

    [Fact]
    public void ControlerFiche_SansExercicePrecedent_PasDeCi12()
    {
        using var db = NouveauContexte();
        var c = new ServiceExercice(db).Ouvrir(2027).Id;
        var e = AjouterEpn(db, c).Epn.Id;
        new ServiceBudget(db).EnregistrerLigne(c, e, CleCompte.Permanent("661100"), 0m, 1_000m, 0m, 0m, 0m, null);
        Assert.DoesNotContain(new ServiceControles(db).ControlerFiche(c, e), x => x.Code == "CI-12");
    }
}
