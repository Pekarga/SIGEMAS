namespace Sigemas.Donnees.Entites;

/// <summary>Indice d'une grille indiciaire (M1), par grade : A7, B3, C1… La lettre du grade est la catégorie.</summary>
public class IndiceGrille
{
    public int Id { get; set; }
    public required string Grille { get; set; }
    public required string Grade { get; set; }
    public int Indice { get; set; }
}
