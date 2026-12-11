using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Securite;
using Sigemas.Noyau;
using Sigemas.Noyau.Controles;

namespace Sigemas.Donnees.Services;

/// <summary>Validation des fiches (CI-13, CI-14), commentaires d'alerte et réouverture motivée.</summary>
public sealed class ServiceValidation(SigemasContext db)
{
    /// <summary>Justifie une alerte ; un nouveau commentaire remplace le précédent pour la même occurrence.</summary>
    public void Commenter(int campagneId, int epnId, string code, string cle, string texte)
    {
        if (string.IsNullOrWhiteSpace(texte)) throw new ErreurMetier("Le commentaire est obligatoire.");
        Droits.ExigerSaisie(db, epnId);
        var session = Droits.Exiger(db);
        var c = db.CommentairesAlerte.SingleOrDefault(x => x.CampagneId == campagneId && x.EpnId == epnId && x.Code == code && x.Cle == cle);
        if (c is null)
            db.CommentairesAlerte.Add(c = new CommentaireAlerte { CampagneId = campagneId, EpnId = epnId, Code = code, Cle = cle, Texte = "" });
        (c.Texte, c.Auteur, c.Le) = (texte.Trim(), session.UtilisateurId, db.Horloge.GetUtcNow().UtcDateTime);
        db.SaveChanges();
    }

    public VersionFiche Valider(int campagneId, int epnId)
    {
        var (session, code) = ExigerValideur(epnId);
        if (DerniereVersion(campagneId, epnId)?.Statut == StatutFiche.Validee)
            throw new ErreurMetier("La fiche de cet EPN est déjà validée.");

        var mouvements = db.Mouvements.AsNoTracking()
            .Where(m => m.CampagneId == campagneId && m.EpnId == epnId && m.Statut != StatutMouvement.Annule).ToList();
        if (mouvements.Any(m => m.CreePar == session.UtilisateurId))
            throw new ErreurMetier("Vous avez saisi des mouvements de cet EPN : la validation revient à une autre personne.");

        var causes = new List<string>();
        causes.AddRange(mouvements.Where(m => m.Statut == StatutMouvement.Brouillon)
            .Select(m => $"Mouvement {m.Id} sans pièce justificative (brouillon)."));
        var commentes = db.CommentairesAlerte.AsNoTracking()
            .Where(x => x.CampagneId == campagneId && x.EpnId == epnId)
            .Select(x => new { x.Code, x.Cle }).AsEnumerable().Select(x => (x.Code, x.Cle)).ToHashSet();
        foreach (var a in new ServiceControles(db).ControlerFiche(campagneId, epnId))
        {
            if (a.Niveau == NiveauControle.Bloquant) causes.Add($"[{a.Code}] {a.Message}");
            else if (!commentes.Contains((a.Code, a.Cle))) causes.Add($"[{a.Code}] {a.Message} (alerte à commenter)");
        }
        if (causes.Count > 0)
            throw new ErreurMetier("Validation impossible :" + Environment.NewLine + string.Join(Environment.NewLine, causes.Select(c => "- " + c)));

        var parametres = db.Campagnes.AsNoTracking().Single(c => c.Id == campagneId).Parametres;
        var fiche = new ServiceFiche(db).Calculer(campagneId, epnId).Fiche;
        var version = new VersionFiche
        {
            CampagneId = campagneId, EpnId = epnId,
            Numero = (db.VersionsFiche.Where(v => v.CampagneId == campagneId && v.EpnId == epnId).Max(v => (int?)v.Numero) ?? 0) + 1,
            Statut = StatutFiche.Validee, ValideePar = session.UtilisateurId, ValideeLe = db.Horloge.GetUtcNow().UtcDateTime,
            ParametresJson = JsonSerializer.Serialize(parametres, SigemasContext.OptionsJson),
            FicheJson = JsonSerializer.Serialize(fiche.Lignes.Select(l => new
            {
                l.Compte.Cle.Code, Population = l.Compte.Cle.Population.ToString(), l.Vote, l.Actuel, l.Execution,
                l.Sorties, l.Entrees, l.Ajustement, l.Projet, l.Demande,
            }), SigemasContext.OptionsJson),
        };
        db.VersionsFiche.Add(version);
        db.SaveChanges();
        new ServiceJournal(db).Ecrire(ActionJournal.Validation, nameof(VersionFiche), version.Id.ToString(), code, $"Version {version.Numero}");
        return version;
    }

    public void Rouvrir(int campagneId, int epnId, string motif)
    {
        if (string.IsNullOrWhiteSpace(motif)) throw new ErreurMetier("Le motif de réouverture est obligatoire.");
        var (_, code) = ExigerValideur(epnId);
        var version = db.VersionsFiche.Where(v => v.CampagneId == campagneId && v.EpnId == epnId)
            .OrderByDescending(v => v.Numero).FirstOrDefault();
        if (version?.Statut != StatutFiche.Validee) throw new ErreurMetier("La fiche de cet EPN n'est pas validée.");
        (version.Statut, version.MotifReouverture) = (StatutFiche.Rouverte, motif.Trim());
        db.SaveChanges();
        new ServiceJournal(db).Ecrire(ActionJournal.Reouverture, nameof(VersionFiche), version.Id.ToString(), code, motif.Trim());
    }

    public VersionFiche? DerniereVersion(int campagneId, int epnId)
    {
        Droits.ExigerSaisie(db, epnId);
        return db.VersionsFiche.AsNoTracking().Where(v => v.CampagneId == campagneId && v.EpnId == epnId)
            .OrderByDescending(v => v.Numero).FirstOrDefault();
    }

    private (Session Session, string CodeEpn) ExigerValideur(int epnId)
    {
        var session = Droits.Exiger(db);
        var code = db.Epns.Where(e => e.Id == epnId).Select(e => e.Code).SingleOrDefault()
            ?? throw new ErreurMetier($"EPN {epnId} introuvable.");
        if (!session.PeutValider(code)) throw new AccesRefuse("Validation réservée au chef d'équipe de cet EPN et à l'administrateur.");
        return (session, code);
    }
}
