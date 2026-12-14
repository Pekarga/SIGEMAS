namespace Sigemas.Etats;

/// <summary>Noms d'onglets et de fichiers sûrs, quel que soit le code saisi pour l'EPN.</summary>
public static class NomsFichiers
{
    private static readonly char[] Interdits = [.. Path.GetInvalidFileNameChars(), '/', '\\', ':', '*', '?', '"', '<', '>', '|', '[', ']'];

    public static string Nettoyer(string texte) => new([.. texte.Select(c => Interdits.Contains(c) || char.IsControl(c) ? '-' : c)]);

    public static string Fiche(string codeEpn, int exerciceN1, string extension) => $"Fiche_{Nettoyer(codeEpn)}_{exerciceN1}.{extension}";

    public static string Courrier(string codeEpn, int exerciceN1) => $"Courrier_{Nettoyer(codeEpn)}_{exerciceN1}.docx";

    public static string Comparaison(int exerciceA, int exerciceB, Sigemas.Donnees.Services.AxeComparaison axe, string extension) =>
        $"Comparaison_{exerciceA}_{exerciceB}_{axe switch { Sigemas.Donnees.Services.AxeComparaison.Epn => "EPN", Sigemas.Donnees.Services.AxeComparaison.Section => "Ministeres", _ => "Comptes" }}.{extension}";

    public static string Recap(int exerciceN1, string? codeSection, string extension) =>
        codeSection is null ? $"Recapitulatif_{exerciceN1}.{extension}" : $"Synthese_{Nettoyer(codeSection)}_{exerciceN1}.{extension}";

    /// <summary>Nom d'onglet Excel : 31 caractères au plus, sans / \ : * ? [ ].</summary>
    public static string Onglet(string texte)
    {
        var nom = Nettoyer(texte).Trim('\'');
        return nom.Length <= 31 ? nom : nom[..31];
    }
}
