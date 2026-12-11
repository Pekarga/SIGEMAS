using System.Globalization;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using Sigemas.Noyau;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;

namespace Sigemas.Imports;

/// <summary>Ligne utile d'un fichier importé : un code de compte, son libellé et les montants trouvés, par colonne.</summary>
public sealed record LigneLue(int Numero, string Code, Population Population, string Libelle, IReadOnlyDictionary<int, decimal> Montants);

/// <param name="Colonnes">Colonnes contenant des montants : numéro → intitulé affiché (« C · Budget voté 2026 », « Colonne 2 »).</param>
public sealed record TableauLu(IReadOnlyList<string> Onglets, string? Onglet, bool EstPdf, IReadOnlyDictionary<int, string> Colonnes, IReadOnlyList<LigneLue> Lignes);

/// <summary>
/// Lit un classeur Excel ou un PDF et en extrait les lignes portant un code de compte à 6 chiffres (suffixe « -1 » toléré :
/// convention des classeurs pour le compte du personnel permanent). La population vient du bloc où se trouve la ligne.
/// </summary>
public static partial class LecteurTableaux
{
    private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");

    [GeneratedRegex(@"^(\d{6})(-1)?$")]
    private static partial Regex CodeCompte();

    [GeneratedRegex(@"^-?\d{1,3}([   ]\d{3})+(,\d+)?$|^-?\d+(,\d+)?$")]
    private static partial Regex NombreFrancais();

    public static TableauLu Lire(string nomFichier, byte[] contenu, string? onglet = null)
    {
        var extension = Path.GetExtension(nomFichier).ToLowerInvariant();
        try
        {
            return extension switch
            {
                ".xlsx" or ".xlsm" => LireExcel(contenu, onglet),
                ".pdf" => LirePdf(contenu),
                _ => throw new ErreurMetier("Format de fichier non pris en charge : utilisez un classeur Excel (.xlsx) ou un PDF."),
            };
        }
        catch (ErreurMetier) { throw; }
        catch (Exception)
        {
            throw new ErreurMetier($"Le fichier « {Path.GetFileName(nomFichier)} » est illisible ou endommagé.");
        }
    }

    /// <summary>Population du bloc qui commence par cette ligne de titre, ou null si la ligne n'en annonce pas.</summary>
    internal static Population? PopulationDuTitre(string texte)
    {
        var t = texte.ToLower(Fr);
        if (t.Contains("contrat") || t.Contains("contractuel") || t.Contains("non permanent")) return Population.Contractuel;
        if (t.Contains("permanent") || t.Contains("fiscales") || t.Contains("fonctionnaire")) return Population.Permanent;
        return null;
    }

    internal static bool LireNombre(string texte, out decimal valeur)
    {
        valeur = 0m;
        var t = texte.Trim();
        if (!NombreFrancais().IsMatch(t)) return false;
        return decimal.TryParse(t.Replace(" ", "").Replace(" ", "").Replace(" ", ""), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, Fr, out valeur);
    }

    private static (string Code, Population? Forcee)? Code(string texte)
    {
        var m = CodeCompte().Match(texte.Trim());
        return m.Success ? (m.Groups[1].Value, m.Groups[2].Success ? Population.Permanent : null) : null;
    }

    private static TableauLu LireExcel(byte[] contenu, string? onglet)
    {
        using var wb = new XLWorkbook(new MemoryStream(contenu));
        var onglets = wb.Worksheets.Select(w => w.Name).ToList();
        IXLWorksheet? feuille = null;
        if (onglet is not null)
            feuille = wb.Worksheets.FirstOrDefault(w => w.Name == onglet) ?? throw new ErreurMetier($"L'onglet « {onglet} » n'existe pas dans ce classeur.");
        else
            feuille = wb.Worksheets.FirstOrDefault(w => LignesExcel(w).Count > 0) ?? wb.Worksheets.First();
        var lignes = LignesExcel(feuille);
        if (lignes.Count == 0) throw new ErreurMetier($"Aucun code de compte trouvé dans l'onglet « {feuille.Name} ».");

        var premiere = lignes.Min(l => l.Numero);
        // Toutes les colonnes à droite du libellé, même vides dans un modèle non rempli, avec leur intitulé.
        var derniere = Math.Max(feuille.LastColumnUsed()?.ColumnNumber() ?? 3, lignes.SelectMany(l => l.Montants.Keys).DefaultIfEmpty(3).Max());
        var colonnes = Enumerable.Range(3, Math.Max(1, derniere - 2)).Union(lignes.SelectMany(l => l.Montants.Keys)).Distinct().Order().ToDictionary(c => c, c =>
        {
            var intitule = string.Join(" ", Enumerable.Range(Math.Max(1, premiere - 6), Math.Min(6, premiere - 1))
                .Select(r => Texte(feuille.Cell(r, c))).Where(s => s.Length > 0 && !s.StartsWith('(') && !LireNombre(s, out _)));
            var lettre = XLHelper.GetColumnLetterFromNumber(c);
            return intitule.Length > 0 ? $"{lettre} · {intitule}" : $"Colonne {lettre}";
        });
        return new TableauLu(onglets, feuille.Name, false, colonnes, lignes);
    }

    private static List<LigneLue> LignesExcel(IXLWorksheet f)
    {
        var resultat = new List<LigneLue>();
        var population = Population.Permanent;
        foreach (var r in f.RowsUsed())
        {
            var cellules = r.CellsUsed().ToList();
            var cellCode = cellules.Where(c => c.Address.ColumnNumber <= 3).Select(c => (Cellule: c, Code: Code(Texte(c)))).FirstOrDefault(x => x.Code is not null);
            if (cellCode.Code is not (var code, var forcee))
            {
                var titre = string.Join(" ", cellules.Where(c => c.Address.ColumnNumber <= 3).Select(Texte));
                if (PopulationDuTitre(titre) is Population p) population = p;
                continue;
            }
            var colCode = cellCode.Cellule.Address.ColumnNumber;
            string libelle = "";
            var montants = new Dictionary<int, decimal>();
            foreach (var c in cellules.Where(c => c.Address.ColumnNumber > colCode))
            {
                if (Montant(c) is decimal m) montants[c.Address.ColumnNumber] = m;
                else if (libelle.Length == 0 && Texte(c) is { Length: > 1 } t && montants.Count == 0) libelle = t;
            }
            resultat.Add(new LigneLue(r.RowNumber(), code, forcee ?? population, libelle, montants));
        }
        return resultat;
    }

    private static string Texte(IXLCell c)
    {
        try { return c.GetFormattedString().Trim(); }
        catch { return ""; }
    }

    private static decimal? Montant(IXLCell c)
    {
        XLCellValue v;
        try { v = c.HasFormula ? (c.CachedValue.IsBlank ? c.Value : c.CachedValue) : c.Value; }
        catch { return null; }
        if (v.IsNumber) return (decimal)v.GetNumber();
        if (v.IsText && LireNombre(v.GetText(), out var m)) return m;
        return null;
    }

    private sealed record CellulePdf(string Texte, double Gauche, double Droite);

    private static TableauLu LirePdf(byte[] contenu)
    {
        using var doc = PdfDocument.Open(contenu);
        var lignesTexte = new List<List<CellulePdf>>();
        foreach (var page in doc.GetPages())
        {
            var mots = page.GetWords().Where(w => !string.IsNullOrWhiteSpace(w.Text)).ToList();
            foreach (var ligne in mots.GroupBy(w => Math.Round(w.BoundingBox.Bottom / 3)).OrderByDescending(g => g.Key))
                lignesTexte.Add(Cellules(ligne.OrderBy(w => w.BoundingBox.Left).ToList()));
        }
        if (lignesTexte.Count == 0) throw new ErreurMetier("Aucun texte lisible dans ce PDF (document scanné ?).");

        // Les montants sont alignés à droite : on regroupe leurs bords droits en colonnes.
        var bords = new List<double>();
        var brutes = new List<(int Numero, string Code, Population Population, string Libelle, List<(double Droite, decimal Montant)> Montants)>();
        var population = Population.Permanent;
        for (var i = 0; i < lignesTexte.Count; i++)
        {
            var cellules = lignesTexte[i];
            var index = cellules.FindIndex(c => Code(c.Texte) is not null);
            if (index < 0)
            {
                if (PopulationDuTitre(string.Join(" ", cellules.Select(c => c.Texte))) is Population p) population = p;
                continue;
            }
            var (code, forcee) = Code(cellules[index].Texte)!.Value;
            var montants = new List<(double, decimal)>();
            var libelle = new List<string>();
            foreach (var c in cellules.Skip(index + 1))
            {
                if (LireNombre(c.Texte, out var m)) { montants.Add((c.Droite, m)); bords.Add(c.Droite); }
                else if (montants.Count == 0) libelle.Add(c.Texte);
            }
            brutes.Add((i + 1, code, forcee ?? population, string.Join(" ", libelle), montants));
        }
        if (brutes.Count == 0) throw new ErreurMetier("Aucun code de compte trouvé dans ce PDF.");

        var centres = new List<double>();
        foreach (var b in bords.Order())
            if (centres.Count == 0 || b - centres[^1] > 6) centres.Add(b);
        int Colonne(double droite) => centres.FindLastIndex(c => c <= droite + 6) + 1;

        var lignes = brutes.Select(b =>
        {
            var d = new Dictionary<int, decimal>();
            foreach (var (droite, montant) in b.Montants) d[Colonne(droite)] = d.GetValueOrDefault(Colonne(droite)) + montant;
            return new LigneLue(b.Numero, b.Code, b.Population, b.Libelle, d);
        }).ToList();
        var colonnes = Enumerable.Range(1, centres.Count).ToDictionary(c => c, c => $"Colonne {c}");
        return new TableauLu([], null, true, colonnes, lignes);
    }

    /// <summary>Regroupe les mots proches (« 1 », « 250 », « 000 ») en une cellule ; un grand écart ouvre une nouvelle cellule.</summary>
    private static List<CellulePdf> Cellules(List<Word> mots)
    {
        var cellules = new List<CellulePdf>();
        foreach (var m in mots)
        {
            var hauteur = Math.Max(4, m.BoundingBox.Height);
            if (cellules.Count > 0 && m.BoundingBox.Left - cellules[^1].Droite < hauteur * 0.6
                && Fusionnable(cellules[^1].Texte, m.Text))
                cellules[^1] = cellules[^1] with { Texte = cellules[^1].Texte + " " + m.Text, Droite = m.BoundingBox.Right };
            else
                cellules.Add(new CellulePdf(m.Text, m.BoundingBox.Left, m.BoundingBox.Right));
        }
        return cellules;
    }

    /// <summary>Un groupe de 3 chiffres ne se colle qu'à un nombre ; un mot ne se colle qu'à un mot (libellé).</summary>
    private static bool Fusionnable(string avant, string mot)
    {
        var avantNombre = LireNombre(avant, out _);
        var motNombre = Regex.IsMatch(mot, @"^\d{3}(,\d+)?$");
        if (avantNombre) return motNombre && !avant.Contains(',');
        return !LireNombre(mot, out _) && Code(avant) is null && Code(mot) is null;
    }
}
