using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Seed;
using Sigemas.Donnees.Services;
using Sigemas.Noyau;

namespace Sigemas.Donnees.Tests;

public class ReferentielsTests : BaseDeTest
{
    [Fact]
    public void Nomenclature_SoixanteComptes_Avec629134SansFdfp()
    {
        var n = ChargeurNomenclature.Lire();
        Assert.Equal(60, n.Count);
        Assert.Contains(n, c => c.Cle == CleCompte.Permanent("629134"));
        Assert.DoesNotContain(n, c => c.Libelle.Contains("FDFP"));
        Assert.Contains(n, c => c.Cle == new CleCompte("663300", Population.Contractuel));
        Assert.Equal("Impôts sur salaires part patronale", n.Single(c => c.Cle == CleCompte.Permanent("629131")).Libelle);
    }

    [Fact]
    public void Nomenclature_ChargeeEnBaseUneSeuleFois()
    {
        using var db = NouveauContexte();
        ChargeurNomenclature.Initialiser(db);
        Assert.Equal(60, db.Comptes.Count());
        Assert.Equal("Primes et indemnités", db.Comptes.Single(c => c.Code == "663300" && c.Population == Population.Contractuel).VersNoyau().Rubrique);
    }

    [Fact]
    public void Agent_MatriculeEnDoubleDansLeMemeEpn_Refuse()
    {
        using var db = NouveauContexte();
        var campagne = new ServiceCampagne(db).Ouvrir(2027);
        var (_, epn) = AjouterEpn(db, campagne.Id);
        db.Agents.Add(NouvelAgent(campagne.Id, epn.Id, "123456A"));
        db.Agents.Add(NouvelAgent(campagne.Id, epn.Id, "123456A"));
        Assert.Throws<DbUpdateException>(() => db.SaveChanges());
    }

    [Fact]
    public void Agent_IndemnitesConserveesApresRelecture()
    {
        int agentId;
        using (var db = NouveauContexte())
        {
            var campagne = new ServiceCampagne(db).Ouvrir(2027);
            var (_, epn) = AjouterEpn(db, campagne.Id);
            var agent = NouvelAgent(campagne.Id, epn.Id, "123456A");
            db.Agents.Add(agent);
            db.SaveChanges();
            agentId = agent.Id;
        }
        using var db2 = NouveauContexte();
        var relu = db2.Agents.Single(a => a.Id == agentId);
        Assert.Equal([new IndemniteMensuelle("663200", 50_000m), new IndemniteMensuelle("663500", 25_000m)], relu.Indemnites);
        Assert.Equal(Categorie.B, relu.Categorie);
        Assert.Equal(0.075m, relu.Bulletin.Ratio);
    }

    internal static Agent NouvelAgent(int campagneId, int epnId, string matricule) => new()
    {
        CampagneId = campagneId, EpnId = epnId, Matricule = matricule, Nom = "KOUASSI Aya", Emploi = "Professeur",
        Categorie = Categorie.B, Indice = 1050, SoldeBase = 300_000m, Its = 30_000m, BrutImposable = 400_000m,
        Indemnites = [new("663200", 50_000m), new("663500", 25_000m)],
    };
}
