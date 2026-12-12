using Sigemas.Donnees.Entites;
using Sigemas.Noyau;

namespace Sigemas.Donnees.Securite;

/// <summary>Utilisateur connecté sur un poste, avec les EPN qu'il peut traiter (les siens et ceux de son équipe).</summary>
public sealed record Session(
    int UtilisateurId, string Identifiant, Profil Profil, string Poste,
    IReadOnlySet<string> Epn, IReadOnlySet<int> MembresEquipe)
{
    /// <summary>EPN du chargé d'étude (ses affectations) ; complété quand il ajoute un EPN sur son poste.</summary>
    public IReadOnlySet<string> Epn { get; } = new HashSet<string>(Epn, StringComparer.OrdinalIgnoreCase);

    /// <summary>Chef d'équipe : comptes, affectations, référentiel des EPN, clôture, cadrage ; voit et valide tous les EPN du poste.</summary>
    public bool GereLePoste => Profil == Profil.ChefEquipe;

    public bool PeutSaisir(string codeEpn) => GereLePoste || Epn.Contains(codeEpn);

    public bool PeutValider(string codeEpn) => GereLePoste;

    internal void AjouterEpn(string codeEpn) => ((HashSet<string>)Epn).Add(codeEpn);
}

/// <summary>Action refusée faute de droits ou de session.</summary>
public sealed class AccesRefuse(string message) : ErreurMetier(message);

/// <summary>Vérifications de droits communes aux services.</summary>
internal static class Droits
{
    public static Session Exiger(SigemasContext db)
        => db.Session ?? throw new AccesRefuse("Aucune session ouverte : connectez-vous avant de modifier des données.");

    public static void ExigerChefEquipe(SigemasContext db)
    {
        if (!Exiger(db).GereLePoste) throw new AccesRefuse("Action réservée au chef d'équipe.");
    }

    public static void ExigerSaisie(SigemasContext db, int epnId)
    {
        var session = Exiger(db);
        var code = db.Epns.Where(e => e.Id == epnId).Select(e => e.Code).SingleOrDefault()
            ?? throw new ErreurMetier($"EPN {epnId} introuvable.");
        if (!session.PeutSaisir(code)) throw new AccesRefuse($"L'EPN {code} ne vous est pas affecté.");
    }
}
