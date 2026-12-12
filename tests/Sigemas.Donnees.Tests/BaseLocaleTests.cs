using Sigemas.Donnees.Entites;
using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees.Seed;
using Sigemas.Donnees.Services;

namespace Sigemas.Donnees.Tests;

/// <summary>Base SQLite locale du poste (décision ABDEL du 11/12/2026) : créée par les migrations.</summary>
public class BaseLocaleTests : IDisposable
{
    private readonly string _dossier = Directory.CreateTempSubdirectory("sigemas-").FullName;

    [Fact]
    public void BaseLocale_CreeeParLesMigrations_RelueApresFermeture()
    {
        var fichier = Path.Combine(_dossier, "sigemas.db");
        using (var db = SigemasContext.Sqlite(fichier))
        {
            Assert.Equal("Microsoft.EntityFrameworkCore.Sqlite", db.Database.ProviderName);
            db.Database.Migrate();
            ChargeurNomenclature.Initialiser(db);
            var comptes = new ServiceComptes(db);
            comptes.CreerPremierCompte("admin", "Administrateur", Profil.ChefEquipe, "Budget2027!");
            db.Session = comptes.Connecter("admin", "Budget2027!", "POSTE-TEST");
            new ServiceExercice(db).Ouvrir(2027);
        }
        Assert.True(File.Exists(fichier));
        using var relue = SigemasContext.Sqlite(fichier);
        Assert.Empty(relue.Database.GetPendingMigrations());
        Assert.Equal(60, relue.Comptes.Count());
        Assert.Equal(233.456m, relue.Exercices.Single().Parametres.PointIndice);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        Directory.Delete(_dossier, recursive: true);
        GC.SuppressFinalize(this);
    }
}
