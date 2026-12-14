namespace Sigemas.Donnees.Entites;

/// <summary>M10 : cadrage de la masse salariale des EPN transmis pour l'exercice, et ses composantes.</summary>
public class Cadrage : IAppartientAExercice
{
    public int Id { get; set; }
    public int ExerciceId { get; set; }
    public decimal CadrageTransmis { get; set; }
    public decimal MesuresNouvelles { get; set; }
    public decimal TransfertsSolde { get; set; }
    public decimal MesuresAdditionnelles { get; set; }
    public decimal SortiesCarriere { get; set; }

    public decimal NouveauCadrage => CadrageTransmis + MesuresNouvelles + TransfertsSolde + MesuresAdditionnelles + SortiesCarriere;
}
