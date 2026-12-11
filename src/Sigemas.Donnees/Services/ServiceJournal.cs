using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Securite;
using Sigemas.Noyau.Audit;

namespace Sigemas.Donnees.Services;

public sealed record ResultatVerification(bool Integre, long? PremiereLigneEnRupture, int NombreDeLignes);

/// <summary>Piste d'audit (section 7.2) : écriture des actions hors saisie, vérification de la chaîne, consultation.</summary>
public sealed class ServiceJournal(SigemasContext db)
{
    /// <summary>Journalise une action qui ne modifie aucune donnée (export, import, impression…).</summary>
    public void Ecrire(ActionJournal action, string typeObjet, string idObjet, string? codeEpn, string? detail)
        => db.Journaliser(new BrouillonJournal(action, typeObjet, () => idObjet, () => codeEpn, null, detail));

    /// <summary>Recalcule toute la chaîne ; la première ligne dont l'empreinte ne correspond pas est signalée.</summary>
    public ResultatVerification Verifier()
    {
        var precedente = Empreinte.Origine;
        var nombre = 0;
        foreach (var ligne in db.Journal.AsNoTracking().OrderBy(j => j.Id).AsEnumerable())
        {
            nombre++;
            if (ligne.EmpreintePrecedente != precedente || Empreinte.Calculer(precedente, ligne.Contenu()) != ligne.Empreinte)
                return new ResultatVerification(false, ligne.Id, db.Journal.Count());
            precedente = ligne.Empreinte;
        }
        // Repère hors base : lignes finales effacées, ou fin de chaîne recalculée.
        if (db.Ancre?.Lire() is var (idAncre, empreinteAncre))
        {
            var ligne = db.Journal.AsNoTracking().Where(j => j.Id == idAncre).Select(j => j.Empreinte).FirstOrDefault();
            if (ligne != empreinteAncre)
            {
                var rupture = ligne is null ? (db.Journal.Max(j => (long?)j.Id) ?? 0) + 1 : idAncre;
                return new ResultatVerification(false, Math.Min(rupture, idAncre), nombre);
            }
        }
        return new ResultatVerification(true, null, nombre);
    }

    /// <summary>Consultation filtrée, réservée au chef d'équipe et à l'administrateur.</summary>
    public IReadOnlyList<EntreeJournal> Consulter(string? codeEpn, string? utilisateur, DateTime? du, DateTime? au, ActionJournal? action)
    {
        var session = Droits.Exiger(db);
        if (session.Profil == Profil.ChargeEtude) throw new AccesRefuse("Consultation du journal réservée au chef d'équipe et à l'administrateur.");
        var q = db.Journal.AsNoTracking();
        if (codeEpn is not null) q = q.Where(j => j.CodeEpn == codeEpn);
        if (utilisateur is not null) q = q.Where(j => j.Utilisateur == utilisateur);
        if (du is DateTime d) q = q.Where(j => j.HorodatageUtc >= d);
        if (au is DateTime a) q = q.Where(j => j.HorodatageUtc <= a);
        if (action is ActionJournal ac) q = q.Where(j => j.Action == ac);
        return q.OrderBy(j => j.Id).ToList();
    }
}
