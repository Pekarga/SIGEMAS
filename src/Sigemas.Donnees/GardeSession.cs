using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Sigemas.Donnees.Securite;

namespace Sigemas.Donnees;

/// <summary>Aucune écriture sans session ouverte (hors installation : nomenclature, premier administrateur).</summary>
public sealed class GardeSession : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Verifier(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Verifier(eventData.Context);
        return ValueTask.FromResult(result);
    }

    private static void Verifier(DbContext? contexte)
    {
        if (contexte is not SigemasContext db || db.Session is not null || db.EnInstallation) return;
        if (db.ChangeTracker.Entries().Any(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
            Droits.Exiger(db);
    }
}
