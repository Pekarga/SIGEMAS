namespace Sigemas.Donnees.Entites;

/// <summary>Profils du cahier des charges (§2).</summary>
public enum Profil { ChargeEtude, ChefEquipe, Administrateur }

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
}

/// <summary>EPN affecté à un utilisateur, par code (vaut pour toutes les campagnes).</summary>
public class Affectation
{
    public int Id { get; set; }
    public int UtilisateurId { get; set; }
    public required string CodeEpn { get; set; }
}
