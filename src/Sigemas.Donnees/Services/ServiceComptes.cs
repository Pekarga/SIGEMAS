using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Securite;
using Sigemas.Noyau;

namespace Sigemas.Donnees.Services;

/// <summary>Ligne de la revue des accès (§7.2).</summary>
public sealed record LigneRevueAcces(string Identifiant, string NomComplet, Profil Profil, bool Actif, string? ChefEquipe, IReadOnlyList<string> Epn);

/// <summary>Comptes utilisateurs, affectations et connexion.</summary>
public class ServiceComptes(SigemasContext db)
{
    private const string RefusConnexion = "Identifiant ou mot de passe incorrect.";

    public Utilisateur Creer(string identifiant, string nomComplet, Profil profil, string motDePasse, int? chefEquipeId = null)
    {
        var id = Normaliser(identifiant);
        if (db.Utilisateurs.Any(u => u.Identifiant == id)) throw new ErreurMetier($"L'identifiant {id} existe déjà.");
        var u = new Utilisateur
        {
            Identifiant = id, NomComplet = nomComplet, Profil = profil, ChefEquipeId = chefEquipeId,
            HacheMotDePasse = MotDePasse.Hacher(motDePasse), CreeLe = DateTime.UtcNow,
        };
        db.Utilisateurs.Add(u);
        db.SaveChanges();
        return u;
    }

    public void Affecter(int utilisateurId, string codeEpn)
    {
        if (db.Affectations.Any(a => a.UtilisateurId == utilisateurId && a.CodeEpn == codeEpn)) return;
        db.Affectations.Add(new Affectation { UtilisateurId = utilisateurId, CodeEpn = codeEpn });
        db.SaveChanges();
    }

    public void Desaffecter(int utilisateurId, string codeEpn)
    {
        db.Affectations.RemoveRange(db.Affectations.Where(a => a.UtilisateurId == utilisateurId && a.CodeEpn == codeEpn));
        db.SaveChanges();
    }

    public void Desactiver(int utilisateurId)
    {
        Charger(utilisateurId).Actif = false;
        db.SaveChanges();
    }

    public void ChangerMotDePasse(int utilisateurId, string nouveau)
    {
        Charger(utilisateurId).HacheMotDePasse = MotDePasse.Hacher(nouveau);
        db.SaveChanges();
    }

    public Session Connecter(string identifiant, string motDePasse, string poste)
    {
        var id = Normaliser(identifiant);
        var u = db.Utilisateurs.AsNoTracking().SingleOrDefault(x => x.Identifiant == id);
        if (u is null || !u.Actif || !MotDePasse.Verifier(motDePasse, u.HacheMotDePasse))
            throw new ErreurMetier(RefusConnexion);
        return OuvrirSession(u, poste);
    }

    /// <summary>Session d'un utilisateur actif, sans mot de passe (usage interne et tests).</summary>
    internal Session OuvrirSession(Utilisateur u, string poste)
    {
        var membres = u.Profil == Profil.ChefEquipe
            ? db.Utilisateurs.AsNoTracking().Where(x => x.ChefEquipeId == u.Id).Select(x => x.Id).ToHashSet()
            : [];
        var concernes = membres.Append(u.Id).ToList();
        var epn = db.Affectations.AsNoTracking()
            .Where(a => concernes.Contains(a.UtilisateurId))
            .Select(a => a.CodeEpn)
            .ToHashSet();
        return new Session(u.Id, u.Identifiant, u.Profil, poste, epn, membres);
    }

    public IReadOnlyList<LigneRevueAcces> RevueDesAcces()
    {
        var utilisateurs = db.Utilisateurs.AsNoTracking().OrderBy(u => u.Identifiant).ToList();
        var noms = utilisateurs.ToDictionary(u => u.Id, u => u.Identifiant);
        var affectations = db.Affectations.AsNoTracking().ToList().ToLookup(a => a.UtilisateurId, a => a.CodeEpn);
        return utilisateurs.Select(u => new LigneRevueAcces(
            u.Identifiant, u.NomComplet, u.Profil, u.Actif,
            u.ChefEquipeId is int c ? noms.GetValueOrDefault(c) : null,
            affectations[u.Id].Order().ToList())).ToList();
    }

    private Utilisateur Charger(int utilisateurId)
        => db.Utilisateurs.SingleOrDefault(u => u.Id == utilisateurId) ?? throw new ErreurMetier($"Utilisateur {utilisateurId} introuvable.");

    private static string Normaliser(string identifiant) => identifiant.Trim().ToLowerInvariant();
}
