using System.Text.RegularExpressions;
using ClosedXML.Excel;
using Sigemas.Noyau;

namespace Sigemas.Imports;

/// <summary>Lit une grille indiciaire au format du classeur d'ABDEL : une ligne de grades (A7, A6… D1), les indices en dessous.</summary>
public static partial class ImportGrille
{
    [GeneratedRegex(@"^[A-D]\d$")]
    private static partial Regex Grade();

    public static IReadOnlyList<(string Grade, int Indice)> Lire(byte[] xlsx, string? onglet)
    {
        XLWorkbook wb;
        try { wb = new XLWorkbook(new MemoryStream(xlsx)); }
        catch (Exception) { throw new ErreurMetier("Le classeur de la grille est illisible ou endommagé."); }
        using (wb)
        {
            if (onglet is not null && wb.Worksheets.All(w => w.Name != onglet))
                throw new ErreurMetier($"L'onglet « {onglet} » n'existe pas dans ce classeur.");
            // Sans onglet choisi : le premier qui contient une ligne de grades (le classeur d'ABDEL commence par un « PLAN »).
            var feuilles = onglet is null ? wb.Worksheets.ToList() : [wb.Worksheet(onglet)];
            foreach (var f in feuilles)
                if (LireOnglet(f) is { } grille) return grille;
            throw new ErreurMetier($"Aucune ligne de grades (A7, B3, C1…) trouvée dans l'onglet « {feuilles[0].Name} ».");
        }
    }

    private static List<(string, int)>? LireOnglet(IXLWorksheet f)
    {
            foreach (var r in f.RowsUsed())
            {
                var colonnes = r.CellsUsed().Select(c => (Colonne: c.Address.ColumnNumber, Texte: c.GetString().Trim()))
                    .Where(c => Grade().IsMatch(c.Texte)).ToList();
                if (colonnes.Count < 3) continue;
                var resultat = new List<(string, int)>();
                foreach (var (colonne, grade) in colonnes)
                    // On descend la colonne jusqu'au premier texte (titre d'un autre tableau) : les nombres d'en dessous ne sont pas des indices.
                    foreach (var cellule in f.Column(colonne).CellsUsed().Where(c => c.Address.RowNumber > r.RowNumber()))
                    {
                        if (!cellule.TryGetValue(out double v) || cellule.DataType == XLDataType.Text) break;
                        if (v >= 100 && v < 10_000 && v == Math.Floor(v)) resultat.Add((grade, (int)v));
                    }
                return resultat.Distinct().ToList();
            }
            return null;
    }
}
