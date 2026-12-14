using Sigemas.Noyau;

namespace Sigemas.Donnees.Entites;

/// <summary>Montants d'une ligne de fiche figés à la clôture de l'exercice.</summary>
public sealed record LigneFigee(string Code, Population Population, string Libelle, decimal Vote, decimal Actuel, decimal Execution,
    decimal Sorties, decimal Entrees, decimal Ajustement, decimal Projet, decimal Demande);

/// <summary>ADR-002 / RG-11 : fiche d'un EPN figée à la clôture de l'exercice, base de l'historique et des comparaisons.</summary>
public class FicheFigee : IAppartientAExercice
{
    public int Id { get; set; }
    public int ExerciceId { get; set; }
    public int EpnId { get; set; }
    public required string CodeEpn { get; set; }
    public required string Sigle { get; set; }
    public required string CodeSection { get; set; }
    public required string LibelleSection { get; set; }
    public required string LignesJson { get; set; }
    public DateTime FigeeLe { get; set; }
}
