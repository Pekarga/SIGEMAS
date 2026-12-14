namespace Sigemas.Donnees.Entites;

/// <summary>Budget final et exécution d'une année antérieure (historique sur 5 ans de la fiche), saisis en attendant l'import SIGOBE.</summary>
public class ExecutionAnterieure : IAppartientAExercice
{
    public int Id { get; set; }
    public int ExerciceId { get; set; }
    public int EpnId { get; set; }
    public int Annee { get; set; }
    public decimal BudgetFinal { get; set; }
    public decimal Execution { get; set; }
}

/// <summary>Textes libres de la fiche : évènements majeurs, commentaire général et prise en compte des observations DCB.</summary>
public class ComplementFiche : IAppartientAExercice
{
    public int Id { get; set; }
    public int ExerciceId { get; set; }
    public int EpnId { get; set; }
    public string? Evenements { get; set; }
    public string? Commentaire { get; set; }

    /// <summary>Prise en compte des observations de la DCB (colonne du récapitulatif).</summary>
    public string? PriseEnCompte { get; set; }
}
