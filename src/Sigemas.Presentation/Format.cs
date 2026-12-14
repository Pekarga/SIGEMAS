using System.Globalization;

namespace Sigemas.Presentation;

/// <summary>Affichage et lecture des montants en français (FCFA, séparateur de milliers, virgule décimale).</summary>
public static class Format
{
    public static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");

    public static string Montant(decimal m) => m.ToString("N0", Fr);

    /// <summary>Montant à remettre dans un champ de saisie : décimales conservées, pour ne rien arrondir en réenregistrant.</summary>
    public static string MontantEditable(decimal m) => m.ToString("#,##0.###", Fr);

    public static bool LireMontant(string? texte, out decimal montant)
    {
        montant = 0m;
        if (string.IsNullOrWhiteSpace(texte)) return false;
        // Seule la virgule sépare les décimales : « 125.000 » est ambigu (125 ou 125 000), on le refuse.
        if (texte.Contains('.')) return false;
        var nettoye = new string(texte.Where(c => !char.IsWhiteSpace(c) && c != ' ' && c != ' ').ToArray());
        return decimal.TryParse(nettoye, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, Fr, out montant);
    }

    /// <summary>Montant lu ou <see cref="Sigemas.Noyau.ErreurMetier"/> « Montant illisible : … ».</summary>
    public static decimal ExigerMontant(string? texte, string? libelle = null)
        => LireMontant(texte, out var m) ? m
            : throw new Sigemas.Noyau.ErreurMetier(libelle is null ? $"Montant illisible : {texte}" : $"{libelle} : montant illisible ({texte}).");
}
