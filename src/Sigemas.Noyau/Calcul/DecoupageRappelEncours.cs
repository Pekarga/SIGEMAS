namespace Sigemas.Noyau.Calcul;

/// <summary>RG-03 : nombre de mois de rappel (jusqu'au 31/12/N) et d'encours (N+1).</summary>
public static class DecoupageRappelEncours
{
    public static (decimal MoisRappel, decimal MoisEncours) Calculer(DateOnly dateEffet, ParametresExercice p)
    {
        var rappel = Duree.EnMois(dateEffet, p.ReferenceRappel);
        var encours = dateEffet <= p.ReferenceRappel ? 12m : Duree.EnMois(dateEffet, p.ReferenceEncours);
        return (rappel, encours);
    }
}
