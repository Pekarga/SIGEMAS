namespace Sigemas.Donnees.Entites;

/// <summary>Profils du cahier des charges (§2).</summary>
/// <summary>Deux profils (ABDEL, 12/12) : le chargé d'étude calcule la masse salariale de ses EPN ; le chef d'équipe gère le poste, valide et consolide.</summary>
public enum Profil { ChargeEtude, ChefEquipe }

/// <summary>Compte d'un agent de la DCB. Désactivé, jamais supprimé.</summary>
public class Utilisateur
{
    public int Id { get; set; }
    /// <summary>Stocké en minuscules.</summary>
    public required string Identifiant { get; set; }
    public required string NomComplet { get; set; }
    public Profil Profil { get; set; }
    public int? ChefEquipeId { get; set; }
    public bool Actif { get; set; } = true;
    public required string HacheMotDePasse { get; set; }
    public DateTime CreeLe { get; set; }

    /// <summary>Adresse de messagerie : destinataire des retours du chef d'équipe.</summary>
    public string? Courriel { get; set; }

    /// <summary>Chargé d'étude : adresse de son chef d'équipe, à qui il envoie ses paquets (le chef n'a pas de compte sur son poste).</summary>
    public string? CourrielChef { get; set; }
}

/// <summary>EPN affecté à un utilisateur, par code (vaut pour toutes les exercices).</summary>
public class Affectation
{
    public int Id { get; set; }
    public int UtilisateurId { get; set; }
    public required string CodeEpn { get; set; }
}
