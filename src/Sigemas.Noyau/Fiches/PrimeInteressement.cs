namespace Sigemas.Noyau.Fiches;

/// <summary>
/// Prime d'intéressement adossée aux ressources propres (guide DCB ; consigne d'ABDEL : 15 % des recettes recouvrées) :
/// recettes recouvrées de N à la date comptable, extrapolées au 31/12/N, multipliées par le taux.
/// </summary>
public static class PrimeInteressement
{
    /// <summary>Recouvré à la date comptable, ramené à l'année entière au prorata des jours écoulés.</summary>
    public static decimal EstimerFinExercice(DateOnly dateComptable, decimal recouvre)
    {
        var jours = DateTime.IsLeapYear(dateComptable.Year) ? 366 : 365;
        return Montants.Arrondir(recouvre * jours / dateComptable.DayOfYear);
    }

    public static decimal Prime(decimal estimationFinExercice, decimal taux) => Montants.Arrondir(estimationFinExercice * taux);
}
