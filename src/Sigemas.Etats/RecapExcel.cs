using ClosedXML.Excel;
using Sigemas.Donnees.Services;
using Sigemas.Noyau.Controles;
using Sigemas.Noyau.Fiches;

namespace Sigemas.Etats;

/// <summary>
/// Écrit le récapitulatif (ou la synthèse d'une section) au format du « Récap » de la DCB : montants des fiches,
/// estimation, subvention, variation, sous-totaux et total en formules ; cadrage ; onglet « Anomalies ».
/// </summary>
public static class RecapExcel
{
    private static readonly XLColor Gris = XLColor.FromHtml("#D9D9D9");
    private static readonly XLColor GrisClair = XLColor.FromHtml("#F2F2F2");

    // A N°, B sigle, C voté, D actuel, E exécution, F estimation, G demande, H projet, I ressources propres,
    // J subvention, K variation, L statut, M commentaires, N prise en compte.
    private const int DerniereColonneMontant = 11, DerniereColonne = 14;

    public static void Ecrire(DonneesRecap d, Identification id, Stream sortie)
    {
        using var wb = new XLWorkbook();
        wb.Style.Font.FontName = "Arial";
        wb.Style.Font.FontSize = 9;
        var f = wb.AddWorksheet(d.Section is null ? "Récapitulatif" : "Synthèse");

        string[] entete = ["RÉPUBLIQUE DE CÔTE D'IVOIRE", "Ministère de l'Économie, des Finances et du Budget", "Direction du Contrôle Budgétaire",
            TextesRecap.Titre(d, id), TextesRecap.Perimetre(d)];
        for (var i = 0; i < entete.Length; i++) f.Cell(i + 1, 1).Value = entete[i];
        f.Range("A1:A3").Style.Font.Bold = true;
        f.Cell(4, 1).Style.Font.SetBold().Font.SetFontSize(12);
        if (id.Provisoire) f.Cell(4, 1).Style.Font.FontColor = XLColor.Red;

        const int ligneTitres = 7;
        var colonnes = TextesRecap.Colonnes(d.ExerciceN1, d.MoisReference);
        for (var c = 0; c < colonnes.Length; c++) f.Cell(ligneTitres, c + 1).Value = colonnes[c];
        StyleEntete(f.Range(ligneTitres, 1, ligneTitres, DerniereColonne));
        f.Row(ligneTitres).Style.Alignment.WrapText = true;
        f.Row(ligneTitres).Height = 40;

        var ligne = ligneTitres + 1;
        var sousTotaux = new List<int>();
        foreach (var s in d.Recap.Sections)
        {
            f.Cell(ligne, 2).Value = $"{s.Code} {s.Libelle}";
            f.Range(ligne, 2, ligne, DerniereColonne).Style.Font.Bold = true;
            ligne++;
            var debut = ligne;
            foreach (var l in s.Lignes) EcrireEpn(f, ligne++, l, d.MoisReference);
            var fin = ligne - 1;
            f.Cell(ligne, 2).Value = $"Sous-total Section {s.Code}";
            for (var c = 3; c <= DerniereColonneMontant; c++)
                f.Cell(ligne, c).FormulaA1 = s.Lignes.Count > 0 ? $"SUM({Col(c)}{debut}:{Col(c)}{fin})" : "0";
            Style(f.Range(ligne, 1, ligne, DerniereColonne), GrisClair);
            sousTotaux.Add(ligne++);
        }

        var total = ligne;
        f.Cell(total, 2).Value = "Total général";
        for (var c = 3; c <= DerniereColonneMontant; c++)
            f.Cell(total, c).FormulaA1 = sousTotaux.Count > 0 ? string.Join("+", sousTotaux.Select(r => $"{Col(c)}{r}")) : "0";
        Style(f.Range(total, 1, total, DerniereColonne), Gris);

        ligne = total + 2;
        if (d.Cadrage is { } k)
        {
            f.Cell(ligne, 2).Value = "Détermination du cadrage";
            f.Cell(ligne, 2).Style.Font.SetBold().Font.SetUnderline();
            ligne++;
            var debut = ligne;
            foreach (var (libelle, montant) in TextesRecap.LignesCadrage(k))
            {
                f.Cell(ligne, 2).Value = libelle;
                f.Cell(ligne++, 8).Value = montant;
            }
            var nouveau = ligne;
            f.Cell(ligne, 2).Value = "Nouveau cadrage";
            f.Cell(ligne++, 8).FormulaA1 = $"SUM(H{debut}:H{nouveau - 1})";
            f.Cell(ligne, 2).Value = $"Projet de budget {d.ExerciceN1}";
            f.Cell(ligne++, 8).FormulaA1 = $"H{total}";
            f.Cell(ligne, 2).Value = "Écart (projet − nouveau cadrage)";
            f.Cell(ligne, 8).FormulaA1 = $"H{ligne - 1}-H{nouveau}";
            f.Range(nouveau, 2, ligne, 8).Style.Font.Bold = true;
            f.Range(debut, 8, ligne, 8).Style.NumberFormat.Format = FicheExcel.FormatMontant;
            ligne += 2;
        }
        f.Cell(ligne, 1).Value = id.Texte;
        f.Cell(ligne, 1).Style.Font.Italic = true;

        f.Range(ligneTitres + 1, 3, total, DerniereColonneMontant).Style.NumberFormat.Format = FicheExcel.FormatMontant;
        f.Range(ligneTitres, 1, total, DerniereColonne).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        f.Range(ligneTitres, 1, total, DerniereColonne).Style.Border.InsideBorder = XLBorderStyleValues.Thin;
        MettreEnPage(f, id, ligneTitres, ligne);
        EcrireAnomalies(wb, d, id);
        wb.SaveAs(sortie);
    }

    private static void EcrireEpn(IXLWorksheet f, int r, LigneRecap l, int mois)
    {
        var t = l.Totaux;
        f.Cell(r, 1).Value = l.Numero;
        f.Cell(r, 2).Value = l.Sigle;
        f.Cell(r, 3).Value = t.Vote;
        f.Cell(r, 4).Value = t.Actuel;
        f.Cell(r, 5).Value = t.Execution;
        f.Cell(r, 6).FormulaA1 = $"E{r}*12/{mois}";
        f.Cell(r, 7).Value = t.Demande;
        f.Cell(r, 8).Value = t.Projet;
        f.Cell(r, 9).Value = t.RessourcesPropres;
        f.Cell(r, 10).FormulaA1 = $"H{r}-I{r}";
        f.Cell(r, 11).FormulaA1 = $"H{r}-D{r}";
        f.Cell(r, 12).Value = l.Statut;
        f.Cell(r, 13).Value = l.Commentaire ?? "";
        f.Cell(r, 14).Value = l.PriseEnCompte ?? "";
    }

    private static string Col(int c) => XLHelper.GetColumnLetterFromNumber(c);

    private static void StyleEntete(IXLRange r)
    {
        r.Style.Font.Bold = true;
        r.Style.Fill.BackgroundColor = Gris;
        r.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        r.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        r.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        r.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
    }

    private static void Style(IXLRange r, XLColor fond)
    {
        r.Style.Fill.BackgroundColor = fond;
        r.Style.Font.Bold = true;
    }

    private static void MettreEnPage(IXLWorksheet f, Identification id, int ligneTitres, int fin)
    {
        f.Column(1).Width = 5;
        f.Column(2).Width = 34;
        for (var c = 3; c <= DerniereColonneMontant; c++) f.Column(c).Width = 15;
        f.Column(12).Width = 12;
        f.Column(13).Width = 40;
        f.Column(14).Width = 40;
        f.Columns(13, 14).Style.Alignment.WrapText = true;
        f.SheetView.FreezeRows(ligneTitres);
        var p = f.PageSetup;
        p.PageOrientation = XLPageOrientation.Landscape;
        p.PaperSize = XLPaperSize.A4Paper;
        p.FitToPages(1, 0);
        p.SetRowsToRepeatAtTop(ligneTitres, ligneTitres);
        p.PrintAreas.Add(1, 1, fin, DerniereColonne);
        p.Margins.Left = p.Margins.Right = 0.4;
        p.Footer.Left.AddText(id.Texte);
        p.Footer.Right.AddText("Page ");
        p.Footer.Right.AddText(XLHFPredefinedText.PageNumber);
        p.Footer.Right.AddText(" / ");
        p.Footer.Right.AddText(XLHFPredefinedText.NumberOfPages);
    }

    private static void EcrireAnomalies(XLWorkbook wb, DonneesRecap d, Identification id)
    {
        var a = wb.AddWorksheet("Anomalies");
        a.Cell(1, 1).Value = $"Anomalies et alertes des fiches EPN · projet de budget {d.ExerciceN1}";
        a.Cell(1, 1).Style.Font.SetBold().Font.SetFontSize(11);
        string[] titres = ["EPN", "Contrôle", "Niveau", "Message", "Justification"];
        for (var c = 0; c < titres.Length; c++) a.Cell(3, c + 1).Value = titres[c];
        StyleEntete(a.Range(3, 1, 3, 5));
        var ligne = 4;
        foreach (var x in d.Anomalies)
        {
            a.Cell(ligne, 1).Value = x.CodeEpn;
            a.Cell(ligne, 2).Value = x.Anomalie.Code;
            a.Cell(ligne, 3).Value = x.Anomalie.Niveau == NiveauControle.Bloquant ? "Bloquant" : "Alerte";
            a.Cell(ligne, 4).Value = x.Anomalie.Message;
            a.Cell(ligne, 5).Value = x.Justification ?? "";
            if (x.Anomalie.Niveau == NiveauControle.Bloquant) a.Cell(ligne, 3).Style.Font.FontColor = XLColor.Red;
            ligne++;
        }
        if (d.Anomalies.Count == 0) a.Cell(ligne++, 1).Value = "Aucune anomalie.";
        a.Cell(ligne + 1, 1).Value = id.Texte;
        a.Cell(ligne + 1, 1).Style.Font.Italic = true;
        a.Column(1).Width = 12;
        a.Column(2).Width = 10;
        a.Column(3).Width = 10;
        a.Column(4).Width = 70;
        a.Column(5).Width = 50;
        a.Range(3, 4, ligne, 5).Style.Alignment.WrapText = true;
        a.PageSetup.PageOrientation = XLPageOrientation.Landscape;
        a.PageSetup.PaperSize = XLPaperSize.A4Paper;
        a.PageSetup.FitToPages(1, 0);
    }
}
