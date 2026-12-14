using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Securite;
using Sigemas.Noyau;

namespace Sigemas.Donnees.Services;

/// <summary>Ligne de la revue des accès (§7.2).</summary>
public sealed record LigneRevueAcces(string Identifiant, string NomComplet, Profil Profil, bool Actif, string? ChefEquipe, IReadOnlyList<string> Epn, int Id = 0);

/// <summary>Comptes utilisateurs, affectations et connexion.</summary>
public class ServiceComptes(SigemasContext db)
{
    private const string RefusConnexion = "Identifiant ou mot de passe incorrect.";

    public Utilisateur Creer(string identifiant, string nomComplet, Profil profil, string motDePasse, int? chefEquipeId = null)
    {
        Droits.ExigerChefEquipe(db);
        return Ajouter(identifiant, nomComplet, profil, motDePasse, chefEquipeId);
    }

    /// <summary>
    /// Premier compte du poste, à l'installation, sans session : chargé d'étude sur son propre poste, ou chef d'équipe
    /// sur le poste de consolidation. Refusé dès qu'un utilisateur existe.
    /// </summary>
    public Utilisateur CreerPremierCompte(string identifiant, string nomComplet, Profil profil, string motDePasse)
    {
        if (db.Utilisateurs.Any()) throw new ErreurMetier("Le premier compte de ce poste existe déjà.");
        Utilisateur? u = null;
        db.ExecuterEnInstallation(() => u = Ajouter(identifiant, nomComplet, profil, motDePasse, null));
        return u!;
    }

    private Utilisateur Ajouter(string identifiant, string nomComplet, Profil profil, string motDePasse, int? chefEquipeId)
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

    /// <summary>Adresse de messagerie d'un compte : la sienne, ou celle de tout compte pour le chef d'équipe.</summary>
    public void DefinirCourriel(int utilisateurId, string? courriel)
    {
        var session = Droits.Exiger(db);
        if (utilisateurId != session.UtilisateurId && !session.GereLePoste)
            throw new AccesRefuse("Seul le chef d'équipe peut changer l'adresse d'un autre compte.");
        var u = db.Utilisateurs.Single(x => x.Id == utilisateurId);
        u.Courriel = Adresse(courriel);
        db.SaveChanges();
    }

    /// <summary>Chargé d'étude : adresse de son chef d'équipe, destinataire de ses paquets.</summary>
    public void DefinirCourrielChef(string? courriel)
    {
        var session = Droits.Exiger(db);
        var u = db.Utilisateurs.Single(x => x.Id == session.UtilisateurId);
        u.CourrielChef = Adresse(courriel);
        db.SaveChanges();
    }

    private static string? Adresse(string? courriel)
    {
        if (string.IsNullOrWhiteSpace(courriel)) return null;
        var a = courriel.Trim();
        var arobase = a.IndexOf('@');
        if (arobase <= 0 || arobase == a.Length - 1 || a.Contains(' ') || a.Length > 200)
            throw new ErreurMetier($"Adresse de messagerie invalide : « {a} ».");
        return a;
    }

    public void Affecter(int utilisateurId, string codeEpn)
    {
        Droits.ExigerChefEquipe(db);
        if (db.Affectations.Any(a => a.UtilisateurId == utilisateurId && a.CodeEpn == codeEpn)) return;
        db.Affectations.Add(new Affectation { UtilisateurId = utilisateurId, CodeEpn = codeEpn });
        db.SaveChanges();
    }

    public void Desaffecter(int utilisateurId, string codeEpn)
    {
        Droits.ExigerChefEquipe(db);
        db.Affectations.RemoveRange(db.Affectations.Where(a => a.UtilisateurId == utilisateurId && a.CodeEpn == codeEpn));
        db.SaveChanges();
    }

    /// <summary>Rattache un chargé d'étude à un chef d'équipe (null : aucun) ; le chef voit et consolide les EPN de son équipe.</summary>
    public void RattacherAChef(int utilisateurId, int? chefId)
    {
        Droits.ExigerChefEquipe(db);
        if (chefId is int c)
        {
            var chef = Charger(c);
            if (chef.Profil != Profil.ChefEquipe) throw new ErreurMetier($"{chef.NomComplet} n'est pas chef d'équipe.");
        }
        Charger(utilisateurId).ChefEquipeId = chefId;
        db.SaveChanges();
    }

    public void Reactiver(int utilisateurId)
    {
        Droits.ExigerChefEquipe(db);
        Charger(utilisateurId).Actif = true;
        db.SaveChanges();
    }

    public void Desactiver(int utilisateurId)
    {
        Droits.ExigerChefEquipe(db);
        Charger(utilisateurId).Actif = false;
        db.SaveChanges();
    }

    /// <summary>Par le chef d'équipe, ou par l'utilisateur pour lui-même.</summary>
    public void ChangerMotDePasse(int utilisateurId, string nouveau)
    {
        var session = Droits.Exiger(db);
        if (!session.GereLePoste && session.UtilisateurId != utilisateurId)
            throw new AccesRefuse("Vous ne pouvez changer que votre propre mot de passe.");
        Charger(utilisateurId).HacheMotDePasse = MotDePasse.Hacher(nouveau);
        db.SaveChanges();
    }

    public Session Connecter(string identifiant, string motDePasse, string poste)
    {
        var id = Normaliser(identifiant);
        var u = db.Utilisateurs.AsNoTracking().SingleOrDefault(x => x.Identifiant == id);
        var reussie = u is not null && u.Actif && MotDePasse.Verifier(motDePasse, u.HacheMotDePasse);
        db.ExecuterSousIdentite(id, poste, () => db.Journaliser(new BrouillonJournal(
            reussie ? ActionJournal.Connexion : ActionJournal.EchecConnexion, nameof(Utilisateur), () => id, () => null, null, null)));
        if (!reussie) throw new ErreurMetier(RefusConnexion);
        return OuvrirSession(u!, poste);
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
            affectations[u.Id].Order().ToList(), u.Id)).ToList();
    }

    private Utilisateur Charger(int utilisateurId)
        => db.Utilisateurs.SingleOrDefault(u => u.Id == utilisateurId) ?? throw new ErreurMetier($"Utilisateur {utilisateurId} introuvable.");

    private static string Normaliser(string identifiant) => identifiant.Trim().ToLowerInvariant();
}
