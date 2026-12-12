using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using Sigemas.Noyau;

namespace Sigemas.Imports;

/// <summary>EPN (ou autre organisme) lu dans le tableau récapitulatif, avec sa section.</summary>
public sealed record EpnListe(string CodeSection, string LibelleSection, string Code, string Sigle, string Nom);

/// <summary>
/// Reprise de la liste des EPN du tableau récapitulatif de la masse salariale (« Récap_Comtaire ») : en-tête de section
/// « 103 PRESIDENCE … » en colonne B, EPN numérotés en colonne A, bloc « AUTRES ORGANISMES » compris.
/// </summary>
public static partial class LecteurListeEpn
{
    [GeneratedRegex(@"^(\d{3})\s+(.+)$")] private static partial Regex EnTeteSection();
    [GeneratedRegex(@"^(.*?)\s*\(([^()]+)\)\s*$")] private static partial Regex SigleEntreParentheses();

    public static IReadOnlyList<EpnListe> Lire(byte[] contenu)
    {
        using var wb = new XLWorkbook(new MemoryStream(contenu));
        var liste = new List<EpnListe>();
        var codes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var f in wb.Worksheets)
        {
            (string Code, string Libelle)? section = null;
            foreach (var ligne in f.RowsUsed())
            {
                var a = ligne.Cell(1);
                var b = ligne.Cell(2).GetString().Trim();
                if (b.Length == 0) continue;
                if (EnTeteSection().Match(b) is { Success: true } m && a.IsEmpty())
                {
                    section = (m.Groups[1].Value, m.Groups[2].Value.Trim());
                    continue;
                }
                if (section is null || !a.TryGetValue<double>(out var n) || n <= 0 || n != Math.Floor(n)) continue;
                var (sigle, nom) = SigleEtNom(b);
                var racine = Code(sigle);
                var code = racine;
                for (var i = 2; !codes.Add(code); i++) code = $"{racine}-{i}";
                liste.Add(new EpnListe(section.Value.Code, section.Value.Libelle, code, sigle, nom));
            }
            if (liste.Count > 0) break;
        }
        if (liste.Count == 0)
            throw new ErreurMetier("Aucun EPN trouvé : le classeur doit suivre le tableau récapitulatif (section en colonne B, EPN numérotés en colonne A).");
        return liste;
    }

    /// <summary>« Nom (SIGLE) » → (SIGLE, Nom) ; un mot seul est son propre sigle ; sinon initiales des mots en majuscule.</summary>
    private static (string Sigle, string Nom) SigleEtNom(string texte)
    {
        if (SigleEntreParentheses().Match(texte) is { Success: true } m && m.Groups[1].Value.Length > 0)
            return (m.Groups[2].Value.Trim(), m.Groups[1].Value.Trim());
        if (!texte.Contains(' ')) return (texte, texte);
        // Nom court (« CHU Bouaké », « EPHR DIVO ») : gardé tel quel comme sigle.
        var mots = texte.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (mots.Length <= 3 && texte.Length <= 30) return (texte, texte);
        var initiales = new string(texte.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(mot => char.IsUpper(mot[0])).Select(mot => SansAccent(mot[0])).ToArray());
        return (initiales.Length >= 2 ? initiales : texte[..Math.Min(10, texte.Length)].Trim(), texte);
    }

    /// <summary>Code de l'EPN : sigle en majuscules sans accents, espaces remplacés par des tirets.</summary>
    private static string Code(string sigle)
        => string.Join('-', new string(sigle.ToUpperInvariant().Select(SansAccent).ToArray()).Split(' ', StringSplitOptions.RemoveEmptyEntries));

    private static char SansAccent(char c)
        => c.ToString().Normalize(NormalizationForm.FormD).First(x => CharUnicodeInfo.GetUnicodeCategory(x) != UnicodeCategory.NonSpacingMark);
}
