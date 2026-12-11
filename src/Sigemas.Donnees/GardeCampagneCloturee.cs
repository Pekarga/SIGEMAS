using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Sigemas.Donnees.Entites;
using Sigemas.Noyau;

namespace Sigemas.Donnees;

/// <summary>RG-11 : aucune écriture sur une campagne clôturée.</summary>
public sealed class GardeCampagneCloturee : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (eventData.Context is SigemasContext db) Verifier(db);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (eventData.Context is SigemasContext db) Verifier(db);
        return ValueTask.FromResult(result);
    }

    private static void Verifier(SigemasContext db)
    {
        var modifiees = db.ChangeTracker.Entries()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToList();

        foreach (var e in modifiees.Where(e => e.Entity is Campagne && e.State is EntityState.Modified or EntityState.Deleted))
        {
            if (e.Property(nameof(Campagne.Statut)).OriginalValue is StatutCampagne.Cloturee)
                throw Refus(((Campagne)e.Entity).ExerciceN1);
        }

        var ids = modifiees.Select(e => e.Entity).OfType<IAppartientACampagne>().Select(x => x.CampagneId).Distinct().ToList();
        if (ids.Count == 0) return;
        var cloturee = db.Campagnes.AsNoTracking()
            .Where(c => ids.Contains(c.Id) && c.Statut == StatutCampagne.Cloturee)
            .Select(c => (int?)c.ExerciceN1)
            .FirstOrDefault();
        if (cloturee is int exercice) throw Refus(exercice);
    }

    private static ErreurMetier Refus(int exercice) => new($"La campagne {exercice} est clôturée : modification impossible.");
}
