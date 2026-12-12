using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using Sigemas.Donnees.Services;
using Sigemas.Noyau.Controles;
using Sigemas.Noyau.Fiches;

namespace Sigemas.Etats;

/// <summary>Écrit le récapitulatif (ou la synthèse d'une section) en PDF A4 paysage, avec le cadrage et l'état « Anomalies ».</summary>
public static class RecapPdf
{
    private static readonly Color Gris = new(0xD9, 0xD9, 0xD9);
    private static readonly Color GrisClair = new(0xF2, 0xF2, 0xF2);

    public static void Ecrire(DonneesRecap d, Identification id, Stream sortie)
    {
        ResolveurPolices.Installer();
        var doc = new Document();
        doc.Info.Title = TextesRecap.Titre(d, id);
        doc.Info.Author = id.Utilisateur;
        var normal = doc.Styles[StyleNames.Normal]!;
        normal.Font.Name = ResolveurPolices.Famille;
        normal.Font.Size = 6.5;

        var s = doc.AddSection();
        var page = s.PageSetup;
        page.PageFormat = PageFormat.A4;
        page.Orientation = Orientation.Landscape;
        page.LeftMargin = page.RightMargin = Unit.FromCentimeter(1);
        page.TopMargin = Unit.FromCentimeter(1);
        page.BottomMargin = Unit.FromCentimeter(1.4);
        page.FooterDistance = Unit.FromCentimeter(0.6);
        var pied = s.Footers.Primary.AddParagraph();
        pied.Format.Font.Size = 6.5;
        pied.Format.Font.Italic = true;
        pied.AddText(id.Texte + " · Page ");
        pied.AddPageField();
        pied.AddText(" / ");
        pied.AddNumPagesField();

        foreach (var t in new[] { "RÉPUBLIQUE DE CÔTE D'IVOIRE", "Ministère de l'Économie, des Finances et du Budget", "Direction du Contrôle Budgétaire" })
            s.AddParagraph(t).Format.Font.Bold = true;
        var titre = s.AddParagraph(TextesRecap.Titre(d, id));
        titre.Format.Font.Size = 11;
        titre.Format.Font.Bold = true;
        titre.Format.SpaceBefore = Unit.FromPoint(4);
        if (id.Provisoire) titre.Format.Font.Color = Colors.Red;
        s.AddParagraph(TextesRecap.Perimetre(d)).Format.SpaceAfter = Unit.FromPoint(4);

        Tableau(s, d);
        Cadrage(s, d);
        Anomalies(s, d);

        var rendu = new PdfDocumentRenderer { Document = doc };
        rendu.RenderDocument();
        rendu.PdfDocument.Save(sortie, false);
    }

    private static void Tableau(Section s, DonneesRecap d)
    {
        var t = s.AddTable();
        t.Borders.Width = 0.4;
        t.Borders.Color = Colors.Gray;
        double[] largeurs = [0.6, 2.6, 1.9, 1.9, 1.9, 1.9, 1.9, 1.9, 1.8, 1.9, 1.8, 1.7, 2.75, 2.75];
        foreach (var l in largeurs) t.AddColumn(Unit.FromCentimeter(l));
        var r = t.AddRow();
        r.HeadingFormat = true;
        r.Shading.Color = Gris;
        r.Format.Font.Bold = true;
        r.Format.Alignment = ParagraphAlignment.Center;
        r.VerticalAlignment = VerticalAlignment.Center;
        var colonnes = TextesRecap.Colonnes(d.ExerciceN1, d.MoisReference);
        for (var c = 0; c < colonnes.Length; c++) r.Cells[c].AddParagraph(colonnes[c]);

        foreach (var sec in d.Recap.Sections)
        {
            r = t.AddRow();
            r.Cells[0].MergeRight = largeurs.Length - 1;
            r.Cells[0].AddParagraph($"{sec.Code} {sec.Libelle}").Format.Font.Bold = true;
            foreach (var l in sec.Lignes)
            {
                r = t.AddRow();
                r.Cells[0].AddParagraph(l.Numero.ToString(System.Globalization.CultureInfo.InvariantCulture));
                r.Cells[1].AddParagraph(l.Sigle);
                Montants(r, l.Totaux, d.MoisReference);
                r.Cells[11].AddParagraph(l.Statut);
                r.Cells[12].AddParagraph(l.Commentaire ?? "");
                r.Cells[13].AddParagraph(l.PriseEnCompte ?? "");
            }
            Total(t, $"Sous-total Section {sec.Code}", sec.SousTotal, GrisClair, d.MoisReference);
        }
        Total(t, "Total général", d.Recap.Total, Gris, d.MoisReference);
    }

    private static void Total(Table t, string libelle, TotauxEpn totaux, Color fond, int mois)
    {
        var r = t.AddRow();
        r.Format.Font.Bold = true;
        r.Shading.Color = fond;
        r.Cells[0].MergeRight = 1;
        r.Cells[0].AddParagraph(libelle);
        Montants(r, totaux, mois);
    }

    private static void Montants(Row r, TotauxEpn t, int mois)
    {
        decimal[] m = [t.Vote, t.Actuel, t.Execution, t.Estimer(mois), t.Demande, t.Projet, t.RessourcesPropres, t.Subvention, t.Variation];
        for (var i = 0; i < m.Length; i++) r.Cells[2 + i].AddParagraph(FichePdf.Montant(m[i])).Format.Alignment = ParagraphAlignment.Right;
    }

    private static void Cadrage(Section s, DonneesRecap d)
    {
        if (d.Cadrage is not { } k) return;
        var p = s.AddParagraph("Détermination du cadrage");
        p.Format.Font.Bold = true;
        p.Format.Font.Underline = Underline.Single;
        p.Format.SpaceBefore = Unit.FromPoint(8);
        p.Format.SpaceAfter = Unit.FromPoint(2);
        p.Format.KeepWithNext = true;
        var t = s.AddTable();
        t.Borders.Width = 0.4;
        t.Borders.Color = Colors.Gray;
        t.AddColumn(Unit.FromCentimeter(6));
        t.AddColumn(Unit.FromCentimeter(3));
        void Ligne(string libelle, decimal montant, bool gras)
        {
            var r = t.AddRow();
            r.KeepWith = 0;
            r.Format.Font.Bold = gras;
            if (gras) r.Shading.Color = GrisClair;
            r.Cells[0].AddParagraph(libelle);
            r.Cells[1].AddParagraph(FichePdf.Montant(montant)).Format.Alignment = ParagraphAlignment.Right;
        }
        foreach (var (libelle, montant) in TextesRecap.LignesCadrage(k)) Ligne(libelle, montant, false);
        Ligne("Nouveau cadrage", k.NouveauCadrage, true);
        Ligne($"Projet de budget {d.ExerciceN1}", d.Recap.Total.Projet, true);
        Ligne("Écart (projet − nouveau cadrage)", d.Recap.Total.Projet - k.NouveauCadrage, true);
    }

    private static void Anomalies(Section s, DonneesRecap d)
    {
        s.AddPageBreak();
        var titre = s.AddParagraph($"Anomalies et alertes des fiches EPN · projet de budget {d.ExerciceN1}");
        titre.Format.Font.Size = 10;
        titre.Format.Font.Bold = true;
        titre.Format.SpaceAfter = Unit.FromPoint(6);
        if (d.Anomalies.Count == 0)
        {
            s.AddParagraph("Aucune anomalie.");
            return;
        }
        var t = s.AddTable();
        t.Borders.Width = 0.4;
        t.Borders.Color = Colors.Gray;
        foreach (var l in new[] { 2.0, 1.4, 1.5, 12.5, 10.3 }) t.AddColumn(Unit.FromCentimeter(l));
        var r = t.AddRow();
        r.HeadingFormat = true;
        r.Shading.Color = Gris;
        r.Format.Font.Bold = true;
        string[] titres = ["EPN", "Contrôle", "Niveau", "Message", "Justification"];
        for (var i = 0; i < titres.Length; i++) r.Cells[i].AddParagraph(titres[i]);
        foreach (var a in d.Anomalies)
        {
            r = t.AddRow();
            r.Cells[0].AddParagraph(a.CodeEpn);
            r.Cells[1].AddParagraph(a.Anomalie.Code);
            var niveau = r.Cells[2].AddParagraph(a.Anomalie.Niveau == NiveauControle.Bloquant ? "Bloquant" : "Alerte");
            if (a.Anomalie.Niveau == NiveauControle.Bloquant) niveau.Format.Font.Color = Colors.Red;
            r.Cells[3].AddParagraph(a.Anomalie.Message);
            r.Cells[4].AddParagraph(a.Justification ?? "");
        }
    }
}
