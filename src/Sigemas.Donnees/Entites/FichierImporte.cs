namespace Sigemas.Donnees.Entites;

/// <summary>ProjetEpn : projet de masse salariale N+1 proposé par l'EPN (ABDEL, 14/12).</summary>
public enum TypeImport { Budget, Solde, Paquet, Recettes, ProjetEpn }

/// <summary>Fichier importé pour un EPN (CI-07 : empreinte SHA-256), conservé avec son contenu pour le contrôle.</summary>
public class FichierImporte : IAppartientAExercice
{
    public int Id { get; set; }
    public int ExerciceId { get; set; }
    public int EpnId { get; set; }
    public TypeImport Type { get; set; }
    public required string NomFichier { get; set; }
    public required string Empreinte { get; set; }
    public required byte[] Contenu { get; set; }
    public DateTime Le { get; set; }
    public required string Utilisateur { get; set; }
    public int Lignes { get; set; }

    /// <summary>Situation des recettes : exercice, date comptable et ressources propres recouvrées retenues.</summary>
    public int? Annee { get; set; }
    public DateOnly? DateComptable { get; set; }
    public decimal? Montant { get; set; }
}
