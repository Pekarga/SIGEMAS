namespace Sigemas.Noyau.Fiches;

/// <summary>Données budgétaires d'un compte pour un EPN (saisies ou importées).</summary>
public sealed record LigneBudget(decimal Vote, decimal Actuel, decimal Execution, decimal Demande, decimal Ajustement, string? Observation)
{
    public static LigneBudget Vide { get; } = new(0m, 0m, 0m, 0m, 0m, null);
}

/// <summary>Ligne de la fiche budgétaire (M8).</summary>
public sealed record LigneFiche(
    CompteBudgetaire Compte, decimal Vote, decimal Actuel, decimal Execution,
    decimal Sorties, decimal Entrees, decimal Ajustement, decimal Demande, string? Observation)
{
    /// <summary>RG-01 : Budget actuel N − Sorties + Entrées.</summary>
    public decimal Projection => Actuel - Sorties + Entrees;

    /// <summary>RG-01 : Projection + Ajustements.</summary>
    public decimal Projet => Projection + Ajustement;

    /// <summary>Écart entre le projet retenu par la DCB et le projet proposé par l'EPN (ABDEL, 14/12).</summary>
    public decimal Ecart => Projet - Demande;
}

/// <summary>Ligne de total (sous-total de rubrique, total de population ou total général).</summary>
public sealed record TotalFiche(
    string Libelle, decimal Vote, decimal Actuel, decimal Execution, decimal Sorties, decimal Entrees,
    decimal Projection, decimal Ajustement, decimal Projet, decimal Demande)
{
    /// <summary>Projet retenu − projet proposé par l'EPN.</summary>
    public decimal Ecart => Projet - Demande;

    public static TotalFiche Sommer(string libelle, IEnumerable<LigneFiche> lignes)
    {
        var l = lignes.ToList();
        return new TotalFiche(libelle,
            l.Sum(x => x.Vote), l.Sum(x => x.Actuel), l.Sum(x => x.Execution), l.Sum(x => x.Sorties), l.Sum(x => x.Entrees),
            l.Sum(x => x.Projection), l.Sum(x => x.Ajustement), l.Sum(x => x.Projet), l.Sum(x => x.Demande));
    }
}

/// <summary>Fiche budgétaire d'un EPN par compte, avec ses totaux.</summary>
public sealed record FicheBudgetaire(
    IReadOnlyList<LigneFiche> Lignes,
    IReadOnlyList<TotalFiche> SousTotaux,
    IReadOnlyList<TotalFiche> TotauxPopulation,
    TotalFiche TotalGeneral);
