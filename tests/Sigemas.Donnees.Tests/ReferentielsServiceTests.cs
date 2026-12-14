using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Securite;
using Sigemas.Donnees.Services;
using Sigemas.Noyau;

namespace Sigemas.Donnees.Tests;

public class ReferentielsServiceTests : BaseDeTest
{
    private int Exercice()
    {
        using var db = NouveauContexte();
        var c = new ServiceExercice(db).Ouvrir(2027);
        AjouterEpn(db, c.Id);
        AjouterEpn(db, c.Id, "ENSEA");
        return c.Id;
    }

    [Fact]
    public void EpnAccessibles_ChargeEtude_SeulementLesSiens()
    {
        var c = Exercice();
        using var db = NouveauContexte("aya");
        Assert.Equal(["INPHB"], new ServiceReferentiels(db).EpnAccessibles(c).Select(e => e.Code));
        using var admin = NouveauContexte();
        Assert.Equal(["ENSEA", "INPHB"], new ServiceReferentiels(admin).EpnAccessibles(c).Select(e => e.Code));
    }

    [Fact]
    public void Exercices_ExerciceDecroissant()
    {
        Exercice();
        using var db = NouveauContexte();
        new ServiceExercice(db).Ouvrir(2028);
        Assert.Equal([2028, 2027], new ServiceReferentiels(db).Exercices().Select(c => c.ExerciceN1));
    }

    [Fact]
    public void AjouterEpn_CreeLaSection()
    {
        var c = Exercice();
        using (var db = NouveauContexte())
            new ServiceReferentiels(db).AjouterEpn(c, "313", "Ministère de la Santé", "CHU-T", "CHU-T", "CHU de Treichville", TypeEpn.EPA);
        using var db2 = NouveauContexte();
        var epn = db2.Epns.Single(e => e.Code == "CHU-T");
        Assert.Equal("313", db2.Sections.Single(s => s.Id == epn.SectionId).Code);
    }

    [Fact]
    public void AjouterEpn_CodeEnDouble_Refuse()
    {
        var c = Exercice();
        using var db = NouveauContexte();
        Assert.Equal("L'EPN INPHB existe déjà dans cet exercice.", Assert.Throws<ErreurMetier>(() =>
            new ServiceReferentiels(db).AjouterEpn(c, "333", "x", "INPHB", "INPHB", "x", TypeEpn.EPA)).Message);
    }

    [Fact]
    public void AjouterEpn_ChargeEtude_AffecteDOffice()
    {
        var c = Exercice();
        using (var db = NouveauContexte("aya")) new ServiceReferentiels(db).AjouterEpn(c, "313", "Santé", "X", "X", "X", TypeEpn.EPA);
        using var db2 = NouveauContexte();
        Assert.True(db2.Affectations.Any(a => a.CodeEpn == "X" && db2.Utilisateurs.Any(u => u.Id == a.UtilisateurId && u.Identifiant == "aya")));
    }

    [Fact]
    public void Nomenclature_SoixanteComptesDansLOrdre()
    {
        using var db = NouveauContexte();
        var n = new ServiceReferentiels(db).Nomenclature();
        Assert.Equal(60, n.Count);
        Assert.Equal(n.OrderBy(x => x.Ordre).Select(x => x.Code), n.Select(x => x.Code));
    }
}

public class EpnModificationTests : BaseDeTest
{
    private (int Exercice, int Inphb) Preparer()
    {
        using var db = NouveauContexte();
        var c = new ServiceExercice(db).Ouvrir(2027);
        return (c.Id, AjouterEpn(db, c.Id).Epn.Id);
    }

    [Fact]
    public void ModifierEpn_NomSectionEtChargeEtude()
    {
        var (_, e) = Preparer();
        using (var db = NouveauContexte())
            new ServiceReferentiels(db).ModifierEpn(e, "313", "Santé", "INPHB", "INP-HB", "Institut national polytechnique", TypeEpn.EPIC, "Kouassi Aya");
        using var db2 = NouveauContexte();
        var epn = db2.Epns.Single(x => x.Id == e);
        Assert.Equal(("INP-HB", "Institut national polytechnique", TypeEpn.EPIC, "Kouassi Aya", "313"),
            (epn.Sigle, epn.Nom, epn.Type, epn.ChargeEtude, db2.Sections.Single(s => s.Id == epn.SectionId).Code));
    }

    [Fact]
    public void ModifierEpn_ChangementDeCode_SuitLesAffectations()
    {
        var (_, e) = Preparer();
        using (var db = NouveauContexte())
            new ServiceReferentiels(db).ModifierEpn(e, "333", "", "inp-hb", "INP-HB", "Institut", TypeEpn.EPA, null);
        using var db2 = NouveauContexte("aya");
        Assert.Equal(["INP-HB"], new ServiceReferentiels(db2).EpnAccessibles(db2.Epns.Single(x => x.Id == e).ExerciceId).Select(x => x.Code));
    }

    [Fact]
    public void ModifierEpn_ChargeEtude_SonEpn_Autorise()
    {
        var (_, e) = Preparer();
        using (var db = NouveauContexte("aya")) new ServiceReferentiels(db).ModifierEpn(e, "333", "", "INPHB", "X", "Institut X", TypeEpn.EPA, null);
        using var db2 = NouveauContexte();
        Assert.Equal("Institut X", db2.Epns.Single(x => x.Id == e).Nom);
    }

    [Fact]
    public void SupprimerEpn_AvecDesAgents_Refuse()
    {
        var (_, e) = Preparer();
        using var db = NouveauContexte();
        Assert.Equal("L'EPN INPHB a déjà des agents ou des saisies : il ne peut pas être supprimé.",
            Assert.Throws<ErreurMetier>(() => new ServiceReferentiels(db).SupprimerEpn(e)).Message);
    }

    [Fact]
    public void SupprimerEpn_Vide_Supprime()
    {
        var (c, _) = Preparer();
        using var db = NouveauContexte();
        var r = new ServiceReferentiels(db);
        var id = r.AjouterEpn(c, "333", "", "VIDE", "VIDE", "EPN sans données", TypeEpn.EPA).Id;
        r.SupprimerEpn(id);
        Assert.DoesNotContain(r.EpnAccessibles(c), x => x.Code == "VIDE");
    }
}
