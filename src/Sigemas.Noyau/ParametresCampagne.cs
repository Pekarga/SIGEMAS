namespace Sigemas.Noyau;

/// <summary>M2 : paramètres d'une campagne. Seule source des taux et valeurs utilisés par les calculs.</summary>
public sealed record ParametresCampagne(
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
    decimal RatioMax = 0.35m)
{
    /// <summary>31/12/N : fin de la période de rappel.</summary>
    public DateOnly ReferenceRappel => new(ExerciceN1 - 1, 12, 31);

    /// <summary>31/12/N+1 : fin de la période d'encours.</summary>
    public DateOnly ReferenceEncours => new(ExerciceN1, 12, 31);

    /// <summary>Valeurs de départ du cahier des charges, pour la toute première campagne.</summary>
    public static ParametresCampagne Initiaux(int exerciceN1) => new(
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

    /// <summary>Copie des paramètres pour un autre exercice (ouverture d'une nouvelle campagne).</summary>
    public ParametresCampagne PourExercice(int exerciceN1) => this with
    {
        ExerciceN1 = exerciceN1,
        MontantsForfaitaires = new Dictionary<string, decimal>(MontantsForfaitaires),
    };
}
