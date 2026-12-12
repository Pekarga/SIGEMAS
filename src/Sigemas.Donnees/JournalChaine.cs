using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Securite;
using Sigemas.Noyau;
using Sigemas.Noyau.Audit;

namespace Sigemas.Donnees;

/// <summary>Ligne de journal à écrire, avant horodatage et empreinte.</summary>
internal sealed record BrouillonJournal(
    ActionJournal Action, string TypeObjet, Func<string> IdObjet, Func<string?> CodeEpn, string? AncienneValeur, string? NouvelleValeur);

/// <summary>
/// Journalise toute écriture métier (création, modification, annulation) et refuse toute écriture sans session
/// ainsi que toute retouche du journal. Les lignes sont chaînées par empreintes SHA-256 dans l'ordre des Id.
/// </summary>
internal static class JournalChaine
{
    public const string RefusRetouche = "Le journal ne peut être ni modifié ni supprimé.";
    public const string UtilisateurInstallation = "(installation)";
    private static readonly string[] Masques = [nameof(Utilisateur.HacheMotDePasse)];

    /// <summary>Contrôle les changements en attente et prépare les lignes de journal (avant l'enregistrement).</summary>
    public static List<BrouillonJournal> Capturer(SigemasContext db)
    {
        db.ChangeTracker.DetectChanges();
        var entrees = db.ChangeTracker.Entries()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted).ToList();
        if (entrees.Any(e => e.Entity is EntreeJournal)) throw new ErreurMetier(RefusRetouche);
        if (entrees.Count == 0) return [];
        if (db.Identite is null) Droits.Exiger(db);
        return entrees.Select(e => Brouillon(db, e)).ToList();
    }

    private static BrouillonJournal Brouillon(SigemasContext db, EntityEntry e)
    {
        var proprietes = e.Properties.Where(p => !p.Metadata.IsPrimaryKey()).ToList();
        var (action, ancienne, nouvelle) = e.State switch
        {
            EntityState.Added => (ActionJournal.Creation, null, EnJson(proprietes, p => p.CurrentValue)),
            EntityState.Deleted => (ActionJournal.Annulation, EnJson(proprietes, p => p.OriginalValue), null),
            _ => Modification(proprietes.Where(p => p.IsModified && !Equals(p.OriginalValue, p.CurrentValue)).ToList()),
        };
        return new BrouillonJournal(action, e.Metadata.ClrType.Name,
            () => string.Join("-", e.Properties.Where(p => p.Metadata.IsPrimaryKey()).Select(p => Convert.ToString(p.CurrentValue ?? p.OriginalValue, System.Globalization.CultureInfo.InvariantCulture))),
            () => CodeEpn(db, e.Entity), ancienne, nouvelle);
    }

    private static (ActionJournal, string?, string?) Modification(List<PropertyEntry> changees)
    {
        var annule = changees.Any(p => p.Metadata.Name == "Statut" && p.CurrentValue?.ToString() == "Annule");
        return (annule ? ActionJournal.Annulation : ActionJournal.Modification,
            EnJson(changees, p => p.OriginalValue), EnJson(changees, p => p.CurrentValue));
    }

    private static string EnJson(IEnumerable<PropertyEntry> proprietes, Func<PropertyEntry, object?> valeur)
        => JsonSerializer.Serialize(proprietes.ToDictionary(p => p.Metadata.Name, p => Representer(p, valeur(p))), SigemasContext.OptionsJson);

    private static object? Representer(PropertyEntry p, object? v)
    {
        if (Masques.Contains(p.Metadata.Name)) return "***";
        if (v is byte[] octets) return $"[{octets.Length} octets]";
        var conv = p.Metadata.GetValueConverter();
        return conv is null || v is null ? v : conv.ConvertToProvider(v);
    }

    private static string? CodeEpn(SigemasContext db, object entite) => entite switch
    {
        Epn epn => epn.Code,
        Affectation a => a.CodeEpn,
        _ when entite.GetType().GetProperty("EpnId")?.GetValue(entite) is int id
            => db.Epns.AsNoTracking().Where(x => x.Id == id).Select(x => x.Code).SingleOrDefault(),
        _ => null,
    };

    /// <summary>Id et empreinte de la dernière ligne du journal en base.</summary>
    public static (long Id, string Empreinte)? Dernier(SigemasContext db)
        => db.Journal.AsNoTracking().OrderByDescending(j => j.Id).Select(j => new { j.Id, j.Empreinte })
            .AsEnumerable().Select(j => ((long, string)?)(j.Id, j.Empreinte)).FirstOrDefault();

    /// <summary>Ajoute les lignes au journal, chaînées à la dernière existante, sous l'identité courante.</summary>
    public static void Ecrire(SigemasContext db, IReadOnlyList<BrouillonJournal> brouillons)
    {
        if (brouillons.Count == 0) return;
        var (utilisateur, poste) = db.Identite ?? (db.Session!.Identifiant, db.Session.Poste);
        var derniere = db.Journal.AsNoTracking().OrderByDescending(j => j.Id).Select(j => new { j.Id, j.Empreinte }).FirstOrDefault();
        var id = derniere?.Id ?? 0;
        var precedente = derniere?.Empreinte ?? Empreinte.Origine;
        var maintenant = db.Horloge.GetUtcNow().UtcDateTime;
        foreach (var b in brouillons)
        {
            var ligne = new EntreeJournal
            {
                Id = ++id, HorodatageUtc = maintenant, Utilisateur = utilisateur, Poste = poste, Action = b.Action,
                TypeObjet = b.TypeObjet, IdObjet = b.IdObjet(), CodeEpn = b.CodeEpn(),
                AncienneValeur = b.AncienneValeur, NouvelleValeur = b.NouvelleValeur,
                EmpreintePrecedente = precedente, Empreinte = "",
            };
            ligne.Empreinte = Empreinte.Calculer(precedente, ligne.Contenu());
            precedente = ligne.Empreinte;
            db.Journal.Add(ligne);
        }
    }
}
