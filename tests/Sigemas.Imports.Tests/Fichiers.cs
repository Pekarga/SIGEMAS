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

    private static readonly double[] ColonnesSigobe = [330, 390, 450, 510, 540, 595, 650, 705, 760, 790, 835];

    private static readonly double[] ColonnesRecettes = [330, 400, 470, 520, 590, 660, 740];

    private static (double, string, bool)[] Montants(string? avant, params string[] valeurs)
        => (avant is null ? [] : new[] { G(60, avant) }).Concat(valeurs.Select((v, i) => D((valeurs.Length == 7 ? ColonnesRecettes : ColonnesSigobe)[i], v))).ToArray();

    /// <summary>
    /// « Situation d'exécution Annexe EPN » de SIGOBE (EPN 32060001), à l'image de l'export réel : 11 colonnes dont deux taux
    /// à point décimal, libellés repliés dont les montants sont sur la ligne suivante, bloc « Biens et services » à ignorer.
    /// </summary>
    public static byte[] AnnexeSigobe(string dateComptable = "30/06/2026", string exercice = "2026") => Pdf(
        [G(300, "Situation d'exécution Annexe EPN")],
        [G(40, $"Exercice : {exercice}")],
        [G(40, $"Date Comptable : {dateComptable}")],
        [G(40, "Section : 335 Ministère de la Santé")],
        [G(40, "EPN : 32060001 Centre Hospitalier Universitaire de Yopougon")],
        [D(330, "Voté"), D(390, "Actuel (A)"), D(450, "Deng Saisie (B)"), D(510, "Eng ViseCf"), D(540, "(%)"), D(595, "Liquid Visecf"), D(650, "OP Emis"),
            D(705, "OP Visecf"), D(760, "OP PEC"), D(790, "(%)"), D(835, "Disponible (A-B)")],
        Montants("1 Personnel", "2 690 507 810", "2 690 507 810", "2 443 648 556", "2 252 825 978", "90.82", "2 252 825 978", "2 252 825 978", "2 252 825 978", "2 252 825 978", "83.73", "246 859 254"),
        [G(60, "90073290059 Prendre en charge les charges fiscales et")],
        Montants(null, "397 656 203", "406 001 605", "394 594 902", "363 338 490", "97.19", "363 338 490", "363 338 490", "363 338 490", "363 338 490", "89.49", "11 406 703"),
        [G(60, "sociales du CHU de YOPOUGON")],
        Montants(null, "19 544 144", "14 544 144", "14 326 024", "13 125 711", "98.5", "13 125 711", "13 125 711", "13 125 711", "13 125 711", "90.25", "218 120")
            .Prepend(G(80, "629131 Impôts sur salaires part patronale")).ToArray(),
        [G(80, "648110 Pensions de retraite des fonctionnaires CGRAE /")],
        Montants(null, "85 105 688", "89 105 688", "88 593 575", "81 418 825", "99.43", "81 418 825", "81 418 825", "81 418 825", "81 418 825", "91.37", "512 113"),
        [G(80, "Part Salarié")],
        Montants(null, "305 075 751", "275 075 751", "261 097 242", "238 963 201", "94.92", "238 963 201", "238 963 201", "238 963 201", "238 963 201", "86.87", "- 1 500")
            .Prepend(G(80, "661200 Fonctionnaires de catégorie B")).ToArray(),
        Montants(null, "89 069 928", "119 069 928", "118 237 644", "108 588 173", "99.3", "108 588 173", "108 588 173", "108 588 173", "108 588 173", "91.2", "832 284")
            .Prepend(G(80, "669900 Autres dépenses de personnel")).ToArray(),
        Montants("2 Biens et services", "2 059 301 150", "2 059 301 150", "1 958 007 954", "1 906 352 303", "95.08", "1 718 523 546", "1 565 308 066", "1 490 868 140", "1 355 894 585", "65.84", "101 293 196"),
        Montants(null, "27 000 000", "81 803 300", "81 800 000", "81 800 000", "100", "81 800 000", "81 800 000", "81 800 000", "81 800 000", "100", "3 300")
            .Prepend(G(80, "601200 Achats de carburants et lubrifiants")).ToArray(),
        Montants(null, "1 000", "1 000", "0", "0", "0", "0", "0", "0", "0", "0", "1 000")
            .Prepend(G(80, "669900 Autres dépenses de personnel")).ToArray());

    /// <summary>« Situation d'exécution des recettes - EPN » de SIGOBE : aucun compte de dépenses de personnel.</summary>
    public static byte[] RecettesSigobe() => Pdf(
        [G(300, "SITUATION D'EXECUTION DES RECETTES - EPN")],
        [G(40, "Exercice : 2026")],
        [G(40, "Unité Administrative : 32060001 Centre Hospitalier Universitaire de Yopougon")],
        Montants(null, "21 600 000", "21 600 000", "27 408 422", "126.89", "27 408 422", "26 342 672", "- 5 808 422")
            .Prepend(G(80, "701290 Autres productions vendues")).ToArray());

    private static string F(decimal m) => m.ToString("#,##0", System.Globalization.CultureInfo.GetCultureInfo("fr-FR")).Replace('\u202f', ' ').Replace('\u00a0', ' ');

    private static (double, string, bool)[] LigneRecette(string? titre, string? code, decimal vote, decimal emise, decimal pec)
    {
        var m = Montants(titre, F(vote), F(vote), F(emise), (emise / vote * 100).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture), F(emise), F(pec), F(vote - emise));
        return code is null ? m : m.Prepend(G(80, code)).ToArray();
    }

    /// <summary>Situation d'exécution des recettes complète : blocs 01 budget général, 02 ressources propres, 03 autres ressources.</summary>
    public static byte[] RecettesCompletes(string exercice, string date, decimal facteur = 1m) => Pdf(
        [G(300, "SITUATION D'EXECUTION DES RECETTES - EPN")],
        [G(40, $"Exercice : {exercice}")],
        [G(40, $"Date Comptable : {date}")],
        [G(40, "Unité Administrative : 32060001 Centre Hospitalier Universitaire de Yopougon")],
        LigneRecette("01 Ressources du budget général", null, 2_659_808_960m, 2_659_808_960m, 2_659_808_960m),
        LigneRecette(null, "731100 Transferts reçus du budget général- Dépenses de personnel", 2_659_808_960m, 2_659_808_960m, 2_659_808_960m),
        LigneRecette("02 Ressources propres", null, 928_400_000m, Math.Round(577_872_905m * facteur), Math.Round(543_314_140m * facteur)),
        LigneRecette(null, "701110 Ventes de marchandises non taxables", 50_000_000m, Math.Round(25_116_109m * facteur), Math.Round(25_116_109m * facteur)),
        LigneRecette(null, "701210 Production vendue non taxable", 878_400_000m, Math.Round(552_756_796m * facteur), Math.Round(518_198_031m * facteur)),
        LigneRecette("03 Autres ressources", null, 390_000_000m, 390_000_000m, 390_000_000m),
        LigneRecette(null, "759290 Autres recettes sur gestions antérieures", 390_000_000m, 390_000_000m, 390_000_000m));
}
