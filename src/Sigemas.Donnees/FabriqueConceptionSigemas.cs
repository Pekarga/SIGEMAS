using Microsoft.EntityFrameworkCore.Design;

namespace Sigemas.Donnees;

/// <summary>Utilisée par « dotnet ef » pour générer les migrations SQLite (aucune connexion n'est ouverte).</summary>
public class FabriqueConceptionSigemas : IDesignTimeDbContextFactory<SigemasContext>
{
    public SigemasContext CreateDbContext(string[] args)
        => SigemasContext.Sqlite("sigemas.db");
}
