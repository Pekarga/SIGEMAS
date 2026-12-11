using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Seed;

namespace Sigemas.Donnees.Tests;

/// <summary>Base SQLite en mémoire, créée par les migrations comme sur un poste, nomenclature chargée.</summary>
public abstract class BaseDeTest : IDisposable
{
    private readonly SqliteConnection _connexion;

    protected BaseDeTest()
    {
        _connexion = new SqliteConnection("DataSource=:memory:");
        _connexion.Open();
        using var db = NouveauContexte();
        db.Database.Migrate();
        ChargeurNomenclature.Initialiser(db);
    }

    /// <summary>Nouveau contexte sur la même base (comme une nouvelle session de l'application).</summary>
    protected SigemasContext NouveauContexte()
    {
        var b = new DbContextOptionsBuilder<SigemasContext>().UseSqlite(_connexion);
        SigemasContext.Configurer(b);
        return new SigemasContext(b.Options);
    }

    protected static (Section Section, Epn Epn) AjouterEpn(SigemasContext db, int campagneId, string code = "INPHB")
    {
        var section = db.Sections.FirstOrDefault(s => s.Code == "333")
            ?? db.Sections.Add(new Section { Code = "333", Libelle = "Ministère de l'Enseignement Supérieur et de la Recherche Scientifique" }).Entity;
        db.SaveChanges();
        var epn = new Epn { CampagneId = campagneId, Sigle = code, Code = code, Nom = "Institut " + code, Type = TypeEpn.EPA, SectionId = section.Id };
        db.Epns.Add(epn);
        db.SaveChanges();
        return (section, epn);
    }

    public void Dispose()
    {
        _connexion.Dispose();
        GC.SuppressFinalize(this);
    }
}
