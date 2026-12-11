using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Securite;
using Sigemas.Donnees.Services;
using Sigemas.Noyau;

namespace Sigemas.Donnees.Tests;

public class AgentsTests : BaseDeTest
{
    private (int CampagneId, int Inphb, int Ensea) Preparer()
    {
        using var db = NouveauContexte();
        var c = new ServiceCampagne(db).Ouvrir(2027);
        return (c.Id, AjouterEpn(db, c.Id).Epn.Id, AjouterEpn(db, c.Id, "ENSEA").Epn.Id);
    }

    [Fact]
    public void Enregistrer_Creation_PuisRelecture()
    {
        var (c, e, _) = Preparer();
        int id;
        using (var db = NouveauContexte("aya"))
        {
            var a = ReferentielsTests.NouvelAgent(c, e, "300001X");
            a.Nom = "YAO Koffi";
            id = new ServiceAgents(db).Enregistrer(a).Id;
        }
        using var db2 = NouveauContexte("aya");
        var relu = new ServiceAgents(db2).Lister(e).Single(x => x.Id == id);
        Assert.Equal(("300001X", "YAO Koffi", 2), (relu.Matricule, relu.Nom, relu.Indemnites.Count));
    }

    [Fact]
    public void Enregistrer_Modification()
    {
        var (c, e, _) = Preparer();
        var id = AgentDe(e);
        using (var db = NouveauContexte("aya"))
        {
            var a = new ServiceAgents(db).Lister(e).Single(x => x.Id == id);
            a.Indice = 1500;
            new ServiceAgents(db).Enregistrer(a);
        }
        using var db2 = NouveauContexte();
        Assert.Equal(1500, db2.Agents.Single(x => x.Id == id).Indice);
    }

    [Fact]
    public void Enregistrer_MatriculeEnDouble_Refuse()
    {
        var (c, e, _) = Preparer();
        using var db = NouveauContexte("aya");
        Assert.Equal($"Le matricule {MatriculeAuto} existe déjà dans cet EPN.",
            Assert.Throws<ErreurMetier>(() => new ServiceAgents(db).Enregistrer(ReferentielsTests.NouvelAgent(c, e, MatriculeAuto))).Message);
    }

    [Fact]
    public void Enregistrer_EpnNonAffecte_Refuse()
    {
        var (c, _, ensea) = Preparer();
        using var db = NouveauContexte("aya");
        Assert.Throws<AccesRefuse>(() => new ServiceAgents(db).Enregistrer(ReferentielsTests.NouvelAgent(c, ensea, "1")));
    }

    [Fact]
    public void Enregistrer_ItsSuperieurAuBrut_Refuse()
    {
        var (c, e, _) = Preparer();
        using var db = NouveauContexte("aya");
        var a = ReferentielsTests.NouvelAgent(c, e, "2");
        a.Its = 500_000m;
        Assert.Equal("L'ITS ne peut pas dépasser le brut imposable.", Assert.Throws<ErreurMetier>(() => new ServiceAgents(db).Enregistrer(a)).Message);
    }

    [Fact]
    public void Enregistrer_SansNom_Refuse()
    {
        var (c, e, _) = Preparer();
        using var db = NouveauContexte("aya");
        var a = ReferentielsTests.NouvelAgent(c, e, "3");
        a.Nom = " ";
        Assert.Equal("Le nom de l'agent est obligatoire.", Assert.Throws<ErreurMetier>(() => new ServiceAgents(db).Enregistrer(a)).Message);
    }

    [Fact]
    public void Lister_TriParNom()
    {
        var (c, e, _) = Preparer();
        using var db = NouveauContexte("aya");
        var s = new ServiceAgents(db);
        var a = ReferentielsTests.NouvelAgent(c, e, "4");
        a.Nom = "ADOU Marie";
        s.Enregistrer(a);
        Assert.Equal(["ADOU Marie", "KOUASSI Aya"], s.Lister(e).Select(x => x.Nom));
    }
}
