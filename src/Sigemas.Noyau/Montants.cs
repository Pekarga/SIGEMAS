namespace Sigemas.Noyau;

/// <summary>Règles d'arrondi des montants en FCFA.</summary>
public static class Montants
{
    /// <summary>Arrondi à l'unité, demi vers le haut (comme ARRONDI d'Excel).</summary>
    public static decimal Arrondir(decimal valeur) => Math.Round(valeur, 0, MidpointRounding.AwayFromZero);
}
