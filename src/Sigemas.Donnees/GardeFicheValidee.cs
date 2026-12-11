using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Sigemas.Donnees.Entites;
using Sigemas.Noyau;

namespace Sigemas.Donnees;

/// <summary>Une fiche validée est verrouillée : ni mouvement, ni budget, ni pièce ne changent avant sa réouverture.</summary>
public sealed class GardeFicheValidee : SaveChangesInterceptor
{
    public const string Refus = "La fiche de cet EPN est validée : demandez sa réouverture avant de la modifier.";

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
        var epns = new HashSet<(int Campagne, int Epn)>();
        foreach (var e in db.ChangeTracker.Entries().Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            switch (e.Entity)
            {
                case MouvementSaisi m:
                    epns.Add((m.CampagneId, m.EpnId));
                    if (e.State != EntityState.Added) epns.Add(((int)e.Property(nameof(m.CampagneId)).OriginalValue!, (int)e.Property(nameof(m.EpnId)).OriginalValue!));
                    break;
                case LigneBudgetSaisie l:
                    epns.Add((l.CampagneId, l.EpnId));
                    if (e.State != EntityState.Added) epns.Add(((int)e.Property(nameof(l.CampagneId)).OriginalValue!, (int)e.Property(nameof(l.EpnId)).OriginalValue!));
                    break;
                case PieceJustificative p:
                    foreach (var id in new[] { p.MouvementId, (int)(e.State == EntityState.Added ? p.MouvementId : e.Property(nameof(p.MouvementId)).OriginalValue!) }.Distinct())
                    {
                        var m = db.Mouvements.AsNoTracking().Where(x => x.Id == id).Select(x => new { x.CampagneId, x.EpnId }).SingleOrDefault();
                        if (m is not null) epns.Add((m.CampagneId, m.EpnId));
                    }
                    break;
            }
        }
        foreach (var (campagne, epn) in epns)
        {
            var statut = db.VersionsFiche.AsNoTracking()
                .Where(v => v.CampagneId == campagne && v.EpnId == epn)
                .OrderByDescending(v => v.Numero).Select(v => (StatutFiche?)v.Statut).FirstOrDefault();
            if (statut == StatutFiche.Validee) throw new ErreurMetier(Refus);
        }
    }
}
