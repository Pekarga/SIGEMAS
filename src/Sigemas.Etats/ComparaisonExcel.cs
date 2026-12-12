using ClosedXML.Excel;
using Sigemas.Donnees.Services;
using Sigemas.Noyau.Fiches;

namespace Sigemas.Etats;

/// <summary>Comparaison de deux exercices en Excel : projets, écart et % en formules, pont de l'écart (Δ actuel − Δ sorties + Δ entrées + Δ ajustements).</summary>
public static class ComparaisonExcel
{
    private static readonly XLColor Gris = XLColor.FromHtml("#D9D9D9");
    private static readonly XLColor Orange = XLColor.FromHtml("#FCE4D6");

    public static void Ecrire(ResultatComparaison r, Identification id, Stream sortie)
    {
        using var wb = new XLWorkbook();
        wb.Style.Font.FontName = "Arial";
        wb.Style.Font.FontSize = 9;
        var f = wb.AddWorksheet("Comparaison");
        string[] entete = ["RÉPUBLIQUE DE CÔTE D'IVOIRE", "Ministère de l'Économie, des Finances et du Budget", "Direction du Contrôle Budgétaire",
            TextesComparaison.Titre(r), TextesComparaison.Perimetre(r)];
        for (var i = 0; i < entete.Length; i++) f.Cell(i + 1, 1).Value = entete[i];
        f.Range("A1:A3").Style.Font.Bold = true;
        f.Cell(4, 1).Style.Font.SetBold().Font.SetFontSize(12);

        const int titres = 7;
        var colonnes = TextesComparaison.Colonnes(r);
        for (var c = 0; c < colonnes.Length; c++) f.Cell(titres, c + 1).Value = colonnes[c];
        var en = f.Range(titres, 1, titres, colonnes.Length);
        en.Style.Font.Bold = true;
        en.Style.Fill.BackgroundColor = Gris;
        en.Style.Alignment.WrapText = true;
        en.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

        var ligne = titres + 1;
        foreach (var l in r.Lignes) Ligne(f, ligne++, l, l.Cle);
        var fin = ligne - 1;
        f.Cell(ligne, 1).Value = "Total";
        f.Cell(ligne, 2).Value = "";
        foreach (var c in new[] { 3, 4, 7, 8, 9, 10 })
            f.Cell(ligne, c).FormulaA1 = r.Lignes.Count > 0 ? $"SUM({Col(c)}{titres + 1}:{Col(c)}{fin})" : "0";
        f.Cell(ligne, 5).FormulaA1 = $"D{ligne}-C{ligne}";
        f.Cell(ligne, 6).FormulaA1 = $"IF(C{ligne}=0,\"\",E{ligne}/C{ligne})";
        f.Cell(ligne, 11).Value = r.Total.Depasse ? "Oui" : "";
        f.Range(ligne, 1, ligne, colonnes.Length).Style.Font.Bold = true;
        f.Range(ligne, 1, ligne, colonnes.Length).Style.Fill.BackgroundColor = Gris;

        var tableau = f.Range(titres, 1, ligne, colonnes.Length);
        tableau.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        tableau.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
        f.Range(titres + 1, 3, ligne, 5).Style.NumberFormat.Format = FicheExcel.FormatMontant;
        f.Range(titres + 1, 7, ligne, 10).Style.NumberFormat.Format = FicheExcel.FormatMontant;
        f.Range(titres + 1, 6, ligne, 6).Style.NumberFormat.Format = "+0.0%;-0.0%;0.0%";
        f.Cell(ligne + 2, 1).Value = "Écart = Δ budget actuel − Δ sorties + Δ entrées + Δ ajustements (équation RG-01).";
        f.Cell(ligne + 3, 1).Value = id.Texte;
        f.Cell(ligne + 3, 1).Style.Font.Italic = true;

        f.Column(1).Width = 20;
        f.Column(2).Width = 40;
        for (var c = 3; c <= 10; c++) f.Column(c).Width = 15;
        f.Column(11).Width = 10;
        f.SheetView.FreezeRows(titres);
        var p = f.PageSetup;
        p.PageOrientation = XLPageOrientation.Landscape;
        p.PaperSize = XLPaperSize.A4Paper;
        p.FitToPages(1, 0);
        p.SetRowsToRepeatAtTop(titres, titres);
        p.Footer.Left.AddText(id.Texte);
        wb.SaveAs(sortie);
    }

    private static void Ligne(IXLWorksheet f, int n, LigneComparaison l, string cle)
    {
        var pont = l.Pont;
        f.Cell(n, 1).Value = cle;
        f.Cell(n, 2).Value = l.Libelle;
        f.Cell(n, 3).Value = l.A.Projet;
        f.Cell(n, 4).Value = l.B.Projet;
        f.Cell(n, 5).FormulaA1 = $"D{n}-C{n}";
        f.Cell(n, 6).FormulaA1 = $"IF(C{n}=0,\"\",E{n}/C{n})";
        f.Cell(n, 7).Value = pont.BudgetActuel;
        f.Cell(n, 8).Value = pont.Sorties;
        f.Cell(n, 9).Value = pont.Entrees;
        f.Cell(n, 10).Value = pont.Ajustements;
        f.Cell(n, 11).Value = l.Depasse ? "Oui" : "";
        if (l.Depasse) f.Range(n, 1, n, 11).Style.Fill.BackgroundColor = Orange;
    }

    private static string Col(int c) => XLHelper.GetColumnLetterFromNumber(c);
}
