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

        // Une campagne déjà clôturée en base ne se modifie plus : statut relu en base, pas dans le suivi
        // (une entité détachée passée à Update() n'a pas de valeur d'origine fiable).
        var ids = modifiees
            .Where(e => e.Entity is Campagne && e.State is EntityState.Modified or EntityState.Deleted)
            .Select(e => ((Campagne)e.Entity).Id)
            .ToList();

        // Valeur actuelle ET valeur d'origine du CampagneId : on ne sort pas une ligne d'une campagne clôturée.
        foreach (var e in modifiees.Where(e => e.Entity is IAppartientACampagne))
        {
            ids.Add(((IAppartientACampagne)e.Entity).CampagneId);
            if (e.State is EntityState.Modified or EntityState.Deleted)
                ids.Add((int)e.Property(nameof(IAppartientACampagne.CampagneId)).OriginalValue!);
        }
        ids = ids.Distinct().ToList();
        if (ids.Count == 0) return;
        var cloturee = db.Campagnes.AsNoTracking()
            .Where(c => ids.Contains(c.Id) && c.Statut == StatutCampagne.Cloturee)
            .Select(c => (int?)c.ExerciceN1)
            .FirstOrDefault();
        if (cloturee is int exercice) throw Refus(exercice);
    }

    private static ErreurMetier Refus(int exercice) => new($"La campagne {exercice} est clôturée : modification impossible.");
}
