using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Sigemas.Donnees.Entites;
using Sigemas.Noyau;

namespace Sigemas.Donnees;

/// <summary>RG-11 : aucune écriture sur un exercice clos.</summary>
public sealed class GardeExerciceClos : SaveChangesInterceptor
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

        // Un exercice déjà clôturée en base ne se modifie plus : statut relu en base, pas dans le suivi
        // (une entité détachée passée à Update() n'a pas de valeur d'origine fiable).
        var ids = modifiees
            .Where(e => e.Entity is Exercice && e.State is EntityState.Modified or EntityState.Deleted)
            .Select(e => ((Exercice)e.Entity).Id)
            .ToList();

        // Valeur actuelle ET valeur d'origine du ExerciceId : on ne sort pas une ligne d'un exercice clos.
        foreach (var e in modifiees.Where(e => e.Entity is IAppartientAExercice))
        {
            ids.Add(((IAppartientAExercice)e.Entity).ExerciceId);
            if (e.State is EntityState.Modified or EntityState.Deleted)
                ids.Add((int)e.Property(nameof(IAppartientAExercice.ExerciceId)).OriginalValue!);
        }
        ids = ids.Distinct().ToList();
        if (ids.Count == 0) return;
        var cloturee = db.Exercices.AsNoTracking()
            .Where(c => ids.Contains(c.Id) && c.Statut == StatutExercice.Clos)
            .Select(c => (int?)c.ExerciceN1)
            .FirstOrDefault();
        if (cloturee is int exercice) throw Refus(exercice);
    }

    private static ErreurMetier Refus(int exercice) => new($"L'exercice {exercice} est clos : modification impossible.");
}
