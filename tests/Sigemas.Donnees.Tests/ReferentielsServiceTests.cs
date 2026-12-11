using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Securite;
using Sigemas.Donnees.Services;
using Sigemas.Noyau;

namespace Sigemas.Donnees.Tests;

public class ReferentielsServiceTests : BaseDeTest
{
    private int Campagne()
    {
        using var db = NouveauContexte();
        var c = new ServiceCampagne(db).Ouvrir(2027);
        AjouterEpn(db, c.Id);
        AjouterEpn(db, c.Id, "ENSEA");
        return c.Id;
    }

    [Fact]
    public void EpnAccessibles_ChargeEtude_SeulementLesSiens()
    {
        var c = Campagne();
        using var db = NouveauContexte("aya");
        Assert.Equal(["INPHB"], new ServiceReferentiels(db).EpnAccessibles(c).Select(e => e.Code));
        using var admin = NouveauContexte();
        Assert.Equal(["ENSEA", "INPHB"], new ServiceReferentiels(admin).EpnAccessibles(c).Select(e => e.Code));
    }

    [Fact]
    public void Campagnes_ExerciceDecroissant()
    {
        Campagne();
        using var db = NouveauContexte();
        new ServiceCampagne(db).Ouvrir(2028);
        Assert.Equal([2028, 2027], new ServiceReferentiels(db).Campagnes().Select(c => c.ExerciceN1));
    }

    [Fact]
    public void AjouterEpn_CreeLaSection()
    {
        var c = Campagne();
        using (var db = NouveauContexte())
            new ServiceReferentiels(db).AjouterEpn(c, "313", "Ministère de la Santé", "CHU-T", "CHU-T", "CHU de Treichville", TypeEpn.EPA);
        using var db2 = NouveauContexte();
        var epn = db2.Epns.Single(e => e.Code == "CHU-T");
        Assert.Equal("313", db2.Sections.Single(s => s.Id == epn.SectionId).Code);
    }

    [Fact]
    public void AjouterEpn_CodeEnDouble_Refuse()
    {
        var c = Campagne();
        using var db = NouveauContexte();
        Assert.Equal("L'EPN INPHB existe déjà dans cette campagne.", Assert.Throws<ErreurMetier>(() =>
            new ServiceReferentiels(db).AjouterEpn(c, "333", "x", "INPHB", "INPHB", "x", TypeEpn.EPA)).Message);
    }

    [Fact]
    public void AjouterEpn_ChargeEtude_Refuse()
    {
        var c = Campagne();
        using var db = NouveauContexte("aya");
        Assert.Throws<AccesRefuse>(() => new ServiceReferentiels(db).AjouterEpn(c, "313", "Santé", "X", "X", "X", TypeEpn.EPA));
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
