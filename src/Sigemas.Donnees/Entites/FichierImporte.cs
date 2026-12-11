namespace Sigemas.Donnees.Entites;

public enum TypeImport { Budget, Solde, Paquet }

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
}
