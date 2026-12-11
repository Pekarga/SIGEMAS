namespace Sigemas.Donnees.Entites;

public enum StatutFiche { Validee, Rouverte, ARevoir }

/// <summary>
/// Version validée de la fiche d'un EPN (CI-13) : instantané des lignes et des paramètres au moment de la validation.
/// Une réouverture ne l'efface pas ; la validation suivante crée la version N+1.
/// </summary>
public class VersionFiche : IAppartientAExercice
{
    public int Id { get; set; }
    public int ExerciceId { get; set; }
    public int EpnId { get; set; }
    public int Numero { get; set; }
    public StatutFiche Statut { get; set; }
    public int ValideePar { get; set; }
    public DateTime ValideeLe { get; set; }
    public required string ParametresJson { get; set; }
    public required string FicheJson { get; set; }
    public string? MotifReouverture { get; set; }
}

/// <summary>Justification d'une alerte de contrôle, exigée avant la validation de la fiche (CI-13).</summary>
public class CommentaireAlerte : IAppartientAExercice
{
    public int Id { get; set; }
    public int ExerciceId { get; set; }
    public int EpnId { get; set; }
    public required string Code { get; set; }
    public required string Cle { get; set; }
    public required string Texte { get; set; }
    public int Auteur { get; set; }
    public DateTime Le { get; set; }
}
