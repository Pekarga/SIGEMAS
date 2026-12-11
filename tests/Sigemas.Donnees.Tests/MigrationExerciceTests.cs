using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Sigemas.Donnees.Entites;

namespace Sigemas.Donnees.Tests;

/// <summary>Une base créée avant le passage de « campagne » à « exercice » se met à jour sans perte.</summary>
public class MigrationExerciceTests
{
    [Fact]
    public void BaseExistante_CampagnesDevenuesExercices()
    {
        using var connexion = new SqliteConnection("DataSource=:memory:");
        connexion.Open();
        var b = new DbContextOptionsBuilder<SigemasContext>().UseSqlite(connexion);
        using (var db = new SigemasContext(b.Options))
        {
            var migrations = db.Database.GetMigrations().ToList();
            var avant = migrations[migrations.FindIndex(m => m.EndsWith("_Exercice")) - 1];
            db.GetService<IMigrator>().Migrate(avant);
            db.Database.ExecuteSqlRaw("INSERT INTO Campagnes (ExerciceN1, Statut, Parametres) VALUES (2026, 'Cloturee', '{{}}'), (2027, 'Ouverte', '{{}}')");
            db.Database.ExecuteSqlRaw("INSERT INTO Sections (Code, Libelle) VALUES ('333', 'Sup')");
            db.Database.ExecuteSqlRaw("INSERT INTO Epns (CampagneId, Sigle, Code, Nom, Type, SectionId) VALUES (2, 'X', 'X', 'X', 'EPA', 1)");
        }
        using var db2 = new SigemasContext(b.Options);
        db2.Database.Migrate();
        var statuts = db2.Database.SqlQueryRaw<string>("SELECT Statut AS Value FROM Exercices ORDER BY ExerciceN1").ToList();
        Assert.Equal(["Clos", "Ouvert"], statuts);
        Assert.Equal(2, db2.Database.SqlQueryRaw<int>("SELECT ExerciceId AS Value FROM Epns").Single());
    }
}
