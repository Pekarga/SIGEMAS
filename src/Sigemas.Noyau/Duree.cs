namespace Sigemas.Noyau;

/// <summary>RG-03 : durée d'un mouvement en mois.</summary>
public static class Duree
{
    /// <summary>
    /// Reproduit DATEDIF(effet; fin; "M") + (JOUR(fin) − JOUR(effet)) / 30.
    /// Renvoie 0 si la date d'effet est postérieure à la date de fin.
    /// </summary>
    public static decimal EnMois(DateOnly dateEffet, DateOnly dateFin)
    {
        if (dateEffet > dateFin) return 0m;
        int moisEntiers = (dateFin.Year - dateEffet.Year) * 12 + (dateFin.Month - dateEffet.Month);
        if (dateFin.Day < dateEffet.Day) moisEntiers--;
        return moisEntiers + (dateFin.Day - dateEffet.Day) / 30m;
    }
}
