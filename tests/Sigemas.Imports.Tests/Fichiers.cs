using ClosedXML.Excel;
using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace Sigemas.Imports.Tests;

/// <summary>Fichiers d'essai fabriqués à la volée, à l'image des classeurs d'ABDEL.</summary>
internal static class Fichiers
{
    /// <summary>Classeur au format de la fiche « OIPR_BP » : A code, B libellé, C voté, D actuel, E exécution.</summary>
    public static byte[] ClasseurFiche(Action<IXLWorksheet>? retouche = null, string onglet = "OIPR_BP_2027", string? avant = null)
    {
        using var wb = new XLWorkbook();
        if (avant is not null) Ligne(wb.AddWorksheet(avant), 5, "661100", "Rappel glissement", 1, 2, 3);
        var f = wb.AddWorksheet(onglet);
        wb.AddWorksheet("Autre");
        f.Cell("C7").Value = "Budget voté 2026";
        f.Cell("D7").Value = "Budget actuel 2026";
        f.Cell("E7").Value = "Exécution au 30/06/2026";
        f.Cell("A10").Value = "Charges fiscales et sociales";
        Ligne(f, 11, "629131", "Impôts sur salaires part patronale", 100, 120, 50);
        f.Cell("A12").Value = "Salaires et accessoires du personnel permanent";
        Ligne(f, 13, 661100, "Fonctionnaires de catégorie A", 900, 1000, 400);
        Ligne(f, 14, "663300-1", "Indemnités de résidence", 10, 20, 5);
        f.Cell("A15").Value = "Sous-Total Primes et indemnités";
        f.Cell("C15").FormulaA1 = "SUM(C14:C14)";
        f.Cell("A16").Value = "Salaires et accessoires du Personnel sous contrat";
        Ligne(f, 17, "662110", "Salaires et appointements du personnel sous contrat", 300, 300, 140);
        Ligne(f, 18, "663300", "Indemnités de résidence", 7, 8, 3);
        retouche?.Invoke(f);
        using var flux = new MemoryStream();
        wb.SaveAs(flux);
        return flux.ToArray();
    }

    public static void Ligne(IXLWorksheet f, int ligne, XLCellValue code, string libelle, params XLCellValue[] montants)
    {
        f.Cell(ligne, 1).Value = code;
        f.Cell(ligne, 2).Value = libelle;
        for (var i = 0; i < montants.Length; i++) f.Cell(ligne, 3 + i).Value = montants[i];
    }

    /// <summary>PDF d'une page : chaque ligne est une suite de (x en points, texte) ; les montants sont alignés à droite sur x.</summary>
    public static byte[] Pdf(params (double X, string Texte, bool Droite)[][] lignes)
    {
        Sigemas.Etats.ResolveurPolices.Installer();
        var doc = new PdfDocument();
        var page = doc.AddPage();
        page.Orientation = PdfSharp.PageOrientation.Landscape;
        using (var g = XGraphics.FromPdfPage(page))
        {
            var police = new XFont(Sigemas.Etats.ResolveurPolices.Famille, 8);
            var y = 60.0;
            foreach (var l in lignes)
            {
                foreach (var (x, texte, droite) in l)
                {
                    var largeur = g.MeasureString(texte, police).Width;
                    g.DrawString(texte, police, XBrushes.Black, droite ? x - largeur : x, y);
                }
                y += 14;
            }
        }
        using var flux = new MemoryStream();
        doc.Save(flux, false);
        return flux.ToArray();
    }

    public static (double, string, bool) G(double x, string t) => (x, t, false);
    public static (double, string, bool) D(double x, string t) => (x, t, true);
}
