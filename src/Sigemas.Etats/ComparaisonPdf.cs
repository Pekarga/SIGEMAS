using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using Sigemas.Donnees.Services;
using Sigemas.Noyau.Fiches;

namespace Sigemas.Etats;

/// <summary>Comparaison de deux exercices en PDF A4 paysage.</summary>
public static class ComparaisonPdf
{
    private static readonly Color Gris = new(0xD9, 0xD9, 0xD9);
    private static readonly Color Orange = new(0xFC, 0xE4, 0xD6);

    public static void Ecrire(ResultatComparaison r, Identification id, Stream sortie)
    {
        ResolveurPolices.Installer();
        var doc = new Document();
        doc.Info.Title = TextesComparaison.Titre(r);
        doc.Info.Author = id.Utilisateur;
        var normal = doc.Styles[StyleNames.Normal]!;
        normal.Font.Name = ResolveurPolices.Famille;
        normal.Font.Size = 7;
        var s = doc.AddSection();
        var page = s.PageSetup;
        page.PageFormat = PageFormat.A4;
        page.Orientation = Orientation.Landscape;
        page.LeftMargin = page.RightMargin = page.TopMargin = Unit.FromCentimeter(1);
        page.BottomMargin = Unit.FromCentimeter(1.4);
        var pied = s.Footers.Primary.AddParagraph();
        pied.Format.Font.Size = 6.5;
        pied.Format.Font.Italic = true;
        pied.AddText(id.Texte + " · Page ");
        pied.AddPageField();
        pied.AddText(" / ");
        pied.AddNumPagesField();

        foreach (var t in new[] { "RÉPUBLIQUE DE CÔTE D'IVOIRE", "Ministère de l'Économie, des Finances et du Budget", "Direction du Contrôle Budgétaire" })
            s.AddParagraph(t).Format.Font.Bold = true;
        var titre = s.AddParagraph(TextesComparaison.Titre(r));
        titre.Format.Font.Size = 11;
        titre.Format.Font.Bold = true;
        titre.Format.SpaceBefore = Unit.FromPoint(4);
        s.AddParagraph(TextesComparaison.Perimetre(r)).Format.SpaceAfter = Unit.FromPoint(4);

        var tableau = s.AddTable();
        tableau.Borders.Width = 0.4;
        tableau.Borders.Color = Colors.Gray;
        foreach (var l in new[] { 2.6, 5.7, 2.4, 2.4, 2.3, 1.6, 2.2, 2.2, 2.2, 2.2, 1.5 }) tableau.AddColumn(Unit.FromCentimeter(l));
        var en = tableau.AddRow();
        en.HeadingFormat = true;
        en.Shading.Color = Gris;
        en.Format.Font.Bold = true;
        en.Format.Alignment = ParagraphAlignment.Center;
        var colonnes = TextesComparaison.Colonnes(r);
        for (var c = 0; c < colonnes.Length; c++) en.Cells[c].AddParagraph(colonnes[c]);
        foreach (var l in r.Lignes) Ligne(tableau, l, false);
        Ligne(tableau, r.Total, true);
        s.AddParagraph("Écart = Δ budget actuel − Δ sorties + Δ entrées + Δ ajustements (équation RG-01).").Format.SpaceBefore = Unit.FromPoint(4);

        var rendu = new PdfDocumentRenderer { Document = doc };
        rendu.RenderDocument();
        rendu.PdfDocument.Save(sortie, false);
    }

    private static void Ligne(Table t, LigneComparaison l, bool total)
    {
        var row = t.AddRow();
        if (total) { row.Format.Font.Bold = true; row.Shading.Color = Gris; }
        else if (l.Depasse) row.Shading.Color = Orange;
        row.Cells[0].AddParagraph(total ? "Total" : l.Cle);
        row.Cells[1].AddParagraph(total ? "" : l.Libelle);
        var pont = l.Pont;
        string[] valeurs = [FichePdf.Montant(l.A.Projet), FichePdf.Montant(l.B.Projet), FichePdf.Montant(l.Ecart), TextesComparaison.Pourcentage(l.Pourcentage),
            FichePdf.Montant(pont.BudgetActuel), FichePdf.Montant(pont.Sorties), FichePdf.Montant(pont.Entrees), FichePdf.Montant(pont.Ajustements)];
        for (var i = 0; i < valeurs.Length; i++) row.Cells[2 + i].AddParagraph(valeurs[i]).Format.Alignment = ParagraphAlignment.Right;
        row.Cells[10].AddParagraph(l.Depasse ? "Oui" : "");
    }
}
