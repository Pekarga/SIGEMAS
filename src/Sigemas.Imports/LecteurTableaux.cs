using System.Globalization;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using Sigemas.Noyau;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;

namespace Sigemas.Imports;

/// <summary>Ligne utile d'un fichier importé : un code de compte, son libellé et les montants trouvés, par colonne.</summary>
/// <param name="Illisibles">Valeurs qui ressemblent à un montant mais ne se lisent pas sans ambiguïté (« 250,000 », « 1.234.567 »).</param>
/// <param name="Bloc">Catégorie d'un état SIGOBE où se trouve la ligne (« 02 Ressources propres », « 1 Personnel »).</param>
public sealed record LigneLue(int Numero, string Code, Population Population, string Libelle, IReadOnlyDictionary<int, decimal> Montants,
    IReadOnlyList<string> Illisibles, string? Bloc = null);

/// <param name="Colonnes">Colonnes contenant des montants : numéro → intitulé affiché (« C · Budget voté 2026 », « Colonne 2 »).</param>
/// <param name="OngletsAvecComptes">Nombre d'onglets du classeur contenant des codes de compte (1 pour un PDF).</param>
public sealed record TableauLu(IReadOnlyList<string> Onglets, string? Onglet, bool EstPdf, IReadOnlyDictionary<int, string> Colonnes,
    IReadOnlyList<LigneLue> Lignes, int OngletsAvecComptes = 1, ModeleFichier Modele = ModeleFichier.Libre, EnTeteFichier? EnTete = null);

/// <summary>Mise en page reconnue : états SIGOBE « Situation d'exécution annexe EPN » (dépenses) et « … des recettes ».</summary>
public enum ModeleFichier { Libre, SigobeAnnexe, SigobeRecettes }

/// <summary>Ce que l'en-tête d'un état SIGOBE dit de lui-même.</summary>
public sealed record EnTeteFichier(int? Exercice, string? CodeEpn, string? NomEpn, DateOnly? DateComptable);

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

    /// <summary>« 250,000 » ou « 1,250,000 » : virgule suivie de 3 chiffres, milliers à l'anglaise ou décimales ? On ne devine pas.</summary>
    [GeneratedRegex(@"^-?\d{1,3}(,\d{3})+$")]
    private static partial Regex VirguleAmbigue();

    [GeneratedRegex(@"^-?[\d\s.,]*\d[\d\s.,]*$")]
    private static partial Regex ResembleAUnMontant();

    /// <param name="preferes">Mots recherchés dans le nom des onglets quand aucun n'est choisi (« BP », « SOLDE »…).</param>
    public static TableauLu Lire(string nomFichier, byte[] contenu, string? onglet = null, IReadOnlyList<string>? preferes = null)
    {
        var extension = Path.GetExtension(nomFichier).ToLowerInvariant();
        try
        {
            return extension switch
            {
                ".xlsx" or ".xlsm" => LireExcel(contenu, onglet, preferes ?? []),
                ".pdf" => LirePdf(contenu),
                ".docx" => LireWord(contenu),
                _ => throw new ErreurMetier("Format de fichier non pris en charge : utilisez un classeur Excel (.xlsx), un PDF ou un document Word (.docx)."),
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

    /// <summary>Taux des états SIGOBE : « 98.5 », « 90.25 » ; un ou deux chiffres après le point ne peuvent pas être des milliers.</summary>
    [GeneratedRegex(@"^-?\d+\.\d{1,2}$")]
    private static partial Regex DecimalAPoint();

    /// <summary>« - 5 808 422 » : signe moins détaché du nombre (états SIGOBE).</summary>
    [GeneratedRegex(@"^-\s+(?=\d)")]
    private static partial Regex MoinsDetache();

    internal static bool LireNombre(string texte, out decimal valeur)
    {
        valeur = 0m;
        var t = MoinsDetache().Replace(texte.Trim(), "-");
        if (DecimalAPoint().IsMatch(t)) return decimal.TryParse(t, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out valeur);
        if (VirguleAmbigue().IsMatch(t) || !NombreFrancais().IsMatch(t)) return false;
        return decimal.TryParse(t.Replace(" ", "").Replace(" ", "").Replace(" ", ""), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, Fr, out valeur);
    }

    private static (string Code, Population? Forcee)? Code(string texte)
    {
        var m = CodeCompte().Match(texte.Trim());
        return m.Success ? (m.Groups[1].Value, m.Groups[2].Success ? Population.Permanent : null) : null;
    }

    private static TableauLu LireExcel(byte[] contenu, string? onglet, IReadOnlyList<string> preferes)
    {
        using var wb = new XLWorkbook(new MemoryStream(contenu));
        var onglets = wb.Worksheets.Select(w => w.Name).ToList();
        var avecComptes = wb.Worksheets.Where(w => LignesExcel(w).Count > 0).ToList();
        IXLWorksheet? feuille;
        if (onglet is not null)
            feuille = wb.Worksheets.FirstOrDefault(w => w.Name == onglet) ?? throw new ErreurMetier($"L'onglet « {onglet} » n'existe pas dans ce classeur.");
        else
            feuille = avecComptes.FirstOrDefault(w => preferes.Any(p => w.Name.Contains(p, StringComparison.OrdinalIgnoreCase)))
                ?? avecComptes.FirstOrDefault() ?? wb.Worksheets.First();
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
        return new TableauLu(onglets, feuille.Name, false, colonnes, lignes, avecComptes.Count);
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
            var illisibles = new List<string>();
            foreach (var c in cellules.Where(c => c.Address.ColumnNumber > colCode))
            {
                var texte = Texte(c);
                if (Montant(c) is decimal m) montants[c.Address.ColumnNumber] = m;
                else if (ResembleAUnMontant().IsMatch(texte)) illisibles.Add(texte);
                else if (libelle.Length == 0 && texte.Length > 1 && montants.Count == 0) libelle = texte;
            }
            resultat.Add(new LigneLue(r.RowNumber(), code, forcee ?? population, libelle, montants, illisibles));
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

    /// <summary>
    /// Document Word : lignes des tableaux qui portent un code de compte. Les colonnes sont numérotées dans l'ordre des cellules
    /// (1, 2, 3…) et prennent l'intitulé de la ligne d'en-tête du tableau ; la population vient des titres (paragraphes ou lignes sans code).
    /// </summary>
    private static TableauLu LireWord(byte[] contenu)
    {
        using var doc = DocumentFormat.OpenXml.Packaging.WordprocessingDocument.Open(new MemoryStream(contenu), false);
        var corps = doc.MainDocumentPart?.Document?.Body ?? throw new ErreurMetier("Document Word vide.");
        static string TexteDe(DocumentFormat.OpenXml.OpenXmlElement e) => string.Concat(e.Descendants<DocumentFormat.OpenXml.Wordprocessing.Text>().Select(t => t.Text)).Trim();
        var lignes = new List<LigneLue>();
        var colonnes = new Dictionary<int, string>();
        var population = Population.Permanent;
        var numero = 0;
        foreach (var element in corps.Elements())
        {
            if (element is DocumentFormat.OpenXml.Wordprocessing.Paragraph p)
            {
                if (PopulationDuTitre(TexteDe(p)) is Population titre) population = titre;
                continue;
            }
            if (element is not DocumentFormat.OpenXml.Wordprocessing.Table table) continue;
            Dictionary<int, string>? entete = null;
            foreach (var rangee in table.Elements<DocumentFormat.OpenXml.Wordprocessing.TableRow>())
            {
                numero++;
                var cellules = rangee.Elements<DocumentFormat.OpenXml.Wordprocessing.TableCell>().Select(TexteDe).ToList();
                var index = cellules.FindIndex(c => Code(c) is not null);
                if (index < 0 || index > 2)
                {
                    if (PopulationDuTitre(string.Join(" ", cellules)) is Population titre) population = titre;
                    else if (entete is null && cellules.Any(c => c.Length > 0) && cellules.All(c => !LireNombre(c, out _)))
                        entete = cellules.Select((c, i) => (c, i)).ToDictionary(x => x.i + 1, x => x.c);
                    continue;
                }
                var (code, forcee) = Code(cellules[index])!.Value;
                var montants = new Dictionary<int, decimal>();
                var illisibles = new List<string>();
                var libelle = "";
                for (var i = index + 1; i < cellules.Count; i++)
                {
                    var texte = cellules[i];
                    if (texte.Length == 0) continue;
                    if (LireNombre(texte, out var m)) montants[i + 1] = m;
                    else if (ResembleAUnMontant().IsMatch(texte)) illisibles.Add(texte);
                    else if (libelle.Length == 0 && montants.Count == 0) libelle = texte;
                }
                foreach (var c in montants.Keys.Where(c => !colonnes.ContainsKey(c)))
                    colonnes[c] = entete?.GetValueOrDefault(c) is { Length: > 0 } t ? t : $"Colonne {c}";
                lignes.Add(new LigneLue(numero, code, forcee ?? population, libelle, montants, illisibles));
            }
        }
        if (lignes.Count == 0) throw new ErreurMetier("Aucun code de compte trouvé dans les tableaux de ce document Word.");
        return new TableauLu(["Document"], null, false, colonnes.OrderBy(c => c.Key).ToDictionary(c => c.Key, c => c.Value), lignes);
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
        var brutes = new List<(int Numero, string Code, Population Population, string Libelle, List<(double Droite, decimal Montant)> Montants, List<string> Illisibles, string? Bloc)>();
        var population = Population.Permanent;
        var horsPersonnel = false;
        string? bloc = null;
        bool QueDesNombres(List<CellulePdf> l) => l.Count > 0 && l.All(c => LireNombre(c.Texte, out _) || c.Texte == "-");
        bool SansNombre(List<CellulePdf> l) => l.All(c => !LireNombre(c.Texte, out _) && !ResembleAUnMontant().IsMatch(c.Texte));
        bool AvecCode(List<CellulePdf> l) => l.Any(c => Code(c.Texte) is not null);
        for (var i = 0; i < lignesTexte.Count; i++)
        {
            var cellules = lignesTexte[i];
            var index = cellules.FindIndex(c => Code(c.Texte) is not null);
            if (index < 0)
            {
                var premier = string.Join(" ", cellules.Select(c => c.Texte));
                // États SIGOBE : seule la catégorie « 1 Personnel » intéresse la fiche ; « 2 Biens et services », « 4 Investissements »… sont ignorées.
                if (TitreDeBloc().Match(premier) is { Success: true } t) bloc = t.Groups[1].Value.Trim();
                if (CategorieHorsPersonnel().IsMatch(premier)) horsPersonnel = true;
                else if (CategoriePersonnel().IsMatch(premier)) horsPersonnel = false;
                if (PopulationDuTitre(string.Join(" ", cellules.Select(c => c.Texte))) is Population p) population = p;
                continue;
            }
            var (code, forcee) = Code(cellules[index].Texte)!.Value;
            var montants = new List<(double, decimal)>();
            var libelle = new List<string>();
            var illisibles = new List<string>();
            void Lire(IEnumerable<CellulePdf> suite)
            {
                foreach (var c in suite)
                {
                    if (LireNombre(c.Texte, out var m)) { montants.Add((c.Droite, m)); bords.Add(c.Droite); }
                    else if (ResembleAUnMontant().IsMatch(c.Texte) && c.Texte != "-") illisibles.Add(c.Texte);
                    else if (montants.Count == 0) libelle.Add(c.Texte);
                }
            }
            Lire(cellules.Skip(index + 1));
            if (montants.Count == 0 && illisibles.Count == 0)
            {
                // Libellé replié sur plusieurs lignes : les montants sont sur une ligne suivante, sans texte.
                var suite = new List<string>();
                for (var j = i + 1; j < Math.Min(lignesTexte.Count, i + 4) && !AvecCode(lignesTexte[j]); j++)
                {
                    if (QueDesNombres(lignesTexte[j]))
                    {
                        libelle.AddRange(suite);
                        Lire(lignesTexte[j]);
                        i = j;
                        if (i + 1 < lignesTexte.Count && !AvecCode(lignesTexte[i + 1]) && SansNombre(lignesTexte[i + 1])
                            && !char.IsDigit(lignesTexte[i + 1][0].Texte[0]))
                            libelle.AddRange(lignesTexte[++i].Select(c => c.Texte));
                        break;
                    }
                    if (!SansNombre(lignesTexte[j])) break;
                    suite.AddRange(lignesTexte[j].Select(c => c.Texte));
                }
            }
            if (horsPersonnel) continue;
            brutes.Add((i + 1, code, forcee ?? population, string.Join(" ", libelle), montants, illisibles, bloc));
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
            return new LigneLue(b.Numero, b.Code, b.Population, b.Libelle, d, b.Illisibles, b.Bloc);
        }).ToList();
        var texte = string.Join("\n", lignesTexte.Take(12).Select(l => string.Join(" ", l.Select(c => c.Texte))));
        var modele = Sans(texte).Contains("situation d'execution annexe epn") ? ModeleFichier.SigobeAnnexe
            : Sans(texte).Contains("execution des recettes") ? ModeleFichier.SigobeRecettes : ModeleFichier.Libre;
        string[] noms = modele switch
        {
            ModeleFichier.SigobeAnnexe => ["Voté", "Actuel (A)", "Dépenses engagées saisies (B)", "Engagements visés CF", "Taux d'engagement (%)",
                "Liquidations visées CF", "OP émis", "OP visés CF", "OP pris en charge", "Taux de prise en charge (%)", "Disponible (A-B)"],
            ModeleFichier.SigobeRecettes => ["Budget voté", "Budget actuel (A)", "Recette émise (B)", "Taux (B/A)", "Recette visée CB", "Recette PEC", "Disponible (A-B)"],
            _ => [],
        };
        var colonnes = Enumerable.Range(1, centres.Count).ToDictionary(c => c, c => noms.Length == centres.Count ? noms[c - 1] : $"Colonne {c}");
        return new TableauLu([], null, true, colonnes, lignes, 1, noms.Length == centres.Count ? modele : ModeleFichier.Libre, EnTete(texte));
    }

    [GeneratedRegex(@"^\d\s+(Biens et services|Investissements?|Transferts)\b", RegexOptions.IgnoreCase)]
    private static partial Regex CategorieHorsPersonnel();

    /// <summary>« 02 Ressources propres 950 000 000 … » : numéro de catégorie, intitulé, puis les montants.</summary>
    [GeneratedRegex(@"^(\d{1,2}\s+\p{L}[^\d]*)")]
    private static partial Regex TitreDeBloc();

    [GeneratedRegex(@"^\d\s+Personnel\b", RegexOptions.IgnoreCase)]
    private static partial Regex CategoriePersonnel();

    [GeneratedRegex(@"Exercice\s*:\s*(\d{4})")]
    private static partial Regex ExerciceEnTete();

    [GeneratedRegex(@"Date Comptable\s*:\s*(\d{2}/\d{2}/\d{4})")]
    private static partial Regex DateEnTete();

    [GeneratedRegex(@"(?:EPN|Unité Administrative)\s*:\s*(\d{6,})\s+([^\n]+)")]
    private static partial Regex EpnEnTete();

    private static EnTeteFichier? EnTete(string texte)
    {
        var x = ExerciceEnTete().Match(texte);
        var d = DateEnTete().Match(texte);
        var e = EpnEnTete().Match(texte);
        if (!x.Success && !d.Success && !e.Success) return null;
        return new EnTeteFichier(x.Success ? int.Parse(x.Groups[1].Value, CultureInfo.InvariantCulture) : null,
            e.Success ? e.Groups[1].Value : null, e.Success ? e.Groups[2].Value.Trim() : null,
            d.Success && DateOnly.TryParseExact(d.Groups[1].Value, "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null);
    }

    /// <summary>Minuscules sans accents, apostrophes droites.</summary>
    private static string Sans(string texte)
    {
        var decompose = texte.ToLowerInvariant().Replace('’', '\'').Normalize(System.Text.NormalizationForm.FormD);
        return new string(decompose.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());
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

    /// <summary>
    /// Un groupe de 3 chiffres ne se colle qu'à un nombre ; un mot proche d'un libellé s'y colle, même un nombre
    /// (« Prime exceptionnelle 2026 ») : seuls les nombres séparés du libellé par un vrai écart sont des montants.
    /// </summary>
    private static bool Fusionnable(string avant, string mot)
    {
        if (Code(avant) is not null || Code(mot) is not null) return false;
        if (LireNombre(avant, out _)) return Regex.IsMatch(mot, @"^\d{3}(,\d+)?$") && !avant.Contains(',') && !avant.Contains('.');
        return true;
    }
}
