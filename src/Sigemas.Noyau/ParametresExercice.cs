namespace Sigemas.Noyau;

/// <summary>M2 : paramètres d'un exercice. Seule source des taux et valeurs utilisés par les calculs.</summary>
public sealed record ParametresExercice(
    int ExerciceN1,
    decimal PointIndice,
    decimal TauxResidence,
    decimal TauxCgraePatronal,
    decimal TauxCgraeSalarie,
    decimal TauxImpotPatronal,
    decimal TauxTaxeApprentissage,
    decimal TauxTfpc,
    IReadOnlyDictionary<string, decimal> MontantsForfaitaires,
    decimal SeuilVariation = 0.10m,
    decimal RatioMin = 0m,
    decimal RatioMax = 0.35m,
    decimal TauxInteressement = 0.15m,
    int MoisReference = 6,
    decimal TauxCnpsSalarie = 0.063m,
    decimal TauxCnpsRetraite = 0.077m,
    decimal TauxCnpsMaternite = 0.0075m,
    decimal TauxCnpsPrestationsFamiliales = 0.05m,
    decimal PlafondCnpsRetraite = 3_375_000m,
    decimal PlafondCnpsPrestations = 70_000m,
    decimal TauxImpotPatronalContractuel = 0.015m)
{
    /// <summary>Dernier jour du mois de référence de l'exécution N (guide DCB : mai ou juin).</summary>
    public DateOnly FinMoisReference => new(ExerciceN1 - 1, MoisReference, DateTime.DaysInMonth(ExerciceN1 - 1, MoisReference));

    /// <summary>31/12/N : fin de la période de rappel.</summary>
    public DateOnly ReferenceRappel => new(ExerciceN1 - 1, 12, 31);

    /// <summary>31/12/N+1 : fin de la période d'encours.</summary>
    public DateOnly ReferenceEncours => new(ExerciceN1, 12, 31);

    /// <summary>Valeurs de départ du cahier des charges, pour la toute première exercice.</summary>
    public static ParametresExercice Initiaux(int exerciceN1) => new(
        exerciceN1,
        PointIndice: 233.456m,
        TauxResidence: 0.15m,
        TauxCgraePatronal: 0.1667m,
        TauxCgraeSalarie: 0.0833m,
        TauxImpotPatronal: 0.012m,
        TauxTaxeApprentissage: 0.004m,
        TauxTfpc: 0.012m,
        MontantsForfaitaires: new Dictionary<string, decimal>
        {
            ["PrimeTenueInitiale"] = 125_000m,
            ["PrimeTenueRenouvellement"] = 65_000m,
        });

    /// <summary>Copie des paramètres pour un autre exercice (ouverture d'une nouvel exercice).</summary>
    public ParametresExercice PourExercice(int exerciceN1) => this with
    {
        ExerciceN1 = exerciceN1,
        MontantsForfaitaires = new Dictionary<string, decimal>(MontantsForfaitaires),
    };
}
