using System.Globalization;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;

namespace Sigemas.Etats;

/// <summary>Écrit la fiche budgétaire de l'EPN en PDF (A4 paysage), au format du modèle « OIPR_BP », suivie de l'état « Anomalies ».</summary>
public static class FichePdf
{
    private static readonly Color Gris = new(0xD9, 0xD9, 0xD9);
    private static readonly Color GrisClair = new(0xF2, 0xF2, 0xF2);
    private static readonly NumberFormatInfo Nombres = new() { NumberGroupSeparator = "\u00a0", NumberGroupSizes = [3], NegativeSign = "-" };

    /// <summary>Montant arrondi au franc, milliers séparés par une espace insécable (pas de coupure dans une cellule) ; zéro affiché « - » comme dans le modèle.</summary>
    public static string Montant(decimal m) => Math.Round(m, 0, MidpointRounding.AwayFromZero) is var r && r == 0m ? "-" : r.ToString("#,##0", Nombres);

    public static void Ecrire(EtatFiche etat, Stream sortie)
    {
        ResolveurPolices.Installer();
        var doc = new Document();
        doc.Info.Title = etat.Titre;
        doc.Info.Author = etat.Identification.Utilisateur;
        var normal = doc.Styles[StyleNames.Normal]!;
        normal.Font.Name = ResolveurPolices.Famille;
        normal.Font.Size = 7;

        var section = doc.AddSection();
        var page = section.PageSetup;
        page.PageFormat = PageFormat.A4;
        page.Orientation = Orientation.Landscape;
        page.LeftMargin = page.RightMargin = Unit.FromCentimeter(1);
        page.TopMargin = Unit.FromCentimeter(1);
        page.BottomMargin = Unit.FromCentimeter(1.4);
        page.FooterDistance = Unit.FromCentimeter(0.6);

        var pied = section.Footers.Primary.AddParagraph();
        pied.Format.Font.Size = 6.5;
        pied.Format.Font.Italic = true;
        pied.AddText(etat.Identification.Texte + " · Page ");
        pied.AddPageField();
        pied.AddText(" / ");
        pied.AddNumPagesField();

        EnTete(section, etat);
        Tableau(section, etat);
        Blocs(section, etat);
        Anomalies(section, etat);

        var rendu = new PdfDocumentRenderer { Document = doc };
        rendu.RenderDocument();
        rendu.PdfDocument.Save(sortie, false);
    }

    private static void EnTete(Section s, EtatFiche etat)
    {
        foreach (var t in new[] { "RÉPUBLIQUE DE CÔTE D'IVOIRE", "Ministère de l'Économie, des Finances et du Budget", "Direction du Contrôle Budgétaire" })
            s.AddParagraph(t).Format.Font.Bold = true;
        var titre = s.AddParagraph(etat.Titre);
        titre.Format.Font.Size = 11;
        titre.Format.Font.Bold = true;
        titre.Format.SpaceBefore = Unit.FromPoint(4);
        if (etat.Identification.Provisoire) titre.Format.Font.Color = Colors.Red;
        var e = etat.EnTete;
        s.AddParagraph(e.Section);
        s.AddParagraph($"EPN : {e.CodeEpn} · {e.SigleEpn} · {e.NomEpn}").Format.Font.Bold = true;
        s.AddParagraph($"Programme : {e.Programme ?? "non renseigné"} · Type d'EPN : {e.TypeEpn}").Format.SpaceAfter = Unit.FromPoint(4);
    }

    private static void Tableau(Section s, EtatFiche etat)
    {
        var (n, n1) = (etat.EnTete.ExerciceN, etat.EnTete.ExerciceN1);
        var t = s.AddTable();
        t.Borders.Width = 0.4;
        t.Borders.Color = Colors.Gray;
        double[] largeurs = [1.3, 4.4, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2];
        foreach (var l in largeurs) t.AddColumn(Unit.FromCentimeter(l));

        string[] titres = ["Compte", "Libellé", $"Budget voté {n}", $"Budget actuel {n}", etat.EnTete.LibelleExecution, "Sorties", "Entrées",
            "Résultat projection", "Ajustements", $"Projet de budget {n1}", $"Demande {n1} de l'EPN", "Écart projet − demande", "Observations"];
        string[] lettres = ["", "", "( a )", "( b )", "( c )", "( d )", "( e )", "( f ) = b - d + e", "( g )", "( h ) = f + g", "( i )", "( j ) = h - i", "( k )"];
        foreach (var textes in new[] { titres, lettres })
        {
            var r = t.AddRow();
            r.HeadingFormat = true;
            r.Shading.Color = Gris;
            r.Format.Font.Bold = true;
            r.Format.Alignment = ParagraphAlignment.Center;
            r.VerticalAlignment = VerticalAlignment.Center;
            for (var c = 0; c < textes.Length; c++) r.Cells[c].AddParagraph(textes[c]);
        }

        foreach (var l in etat.Lignes)
        {
            var r = t.AddRow();
            r.KeepWith = 0;
            if (l.Genre == GenreLigne.Compte)
            {
                r.Cells[0].AddParagraph(l.Code);
                r.Cells[1].AddParagraph(l.Libelle);
            }
            else
            {
                r.Cells[0].MergeRight = 1;
                r.Cells[0].AddParagraph(l.Libelle);
                r.Format.Font.Bold = true;
                r.Shading.Color = l.Genre == GenreLigne.SousTotal ? GrisClair : Gris;
            }
            decimal[] montants = [l.Vote, l.Actuel, l.Execution, l.Sorties, l.Entrees, l.Projection, l.Ajustement, l.Projet, l.Demande, l.Projet - l.Demande];
            for (var i = 0; i < montants.Length; i++)
            {
                var p = r.Cells[2 + i].AddParagraph(Montant(montants[i]));
                p.Format.Alignment = ParagraphAlignment.Right;
            }
            if (l.Observation is not null) r.Cells[12].AddParagraph(l.Observation);
        }
    }

    private static void Blocs(Section s, EtatFiche etat)
    {
        var t = s.AddTable();
        t.Borders.Width = 0;
        t.AddColumn(Unit.FromCentimeter(9));
        t.AddColumn(Unit.FromCentimeter(0.8));
        t.AddColumn(Unit.FromCentimeter(9));
        t.AddColumn(Unit.FromCentimeter(0.8));
        t.AddColumn(Unit.FromCentimeter(8));
        t.TopPadding = Unit.FromPoint(8);
        var r = t.AddRow();

        var gauche = r.Cells[0];
        Synthese(gauche, "Synthèse des entrées", "Total des entrées", [("Encours", etat.EntreesEncours), ("Rappels", etat.EntreesRappels)]);
        Synthese(gauche, "Synthèse des sorties", "Total des sorties",
            [($"Mesures ponctuelles {etat.EnTete.ExerciceN}", etat.SortiesPonctuelles), ($"Sorties {etat.EnTete.ExerciceN1}", etat.SortiesExercice)]);

        var milieu = r.Cells[2];
        Synthese(milieu, "Synthèse des ajustements", "Total des ajustements",
            [("", [new PosteSynthese("Ajustements en hausse", etat.AjustementsEnHausse), new PosteSynthese("Ajustements en baisse", etat.AjustementsEnBaisse)])]);
        Synthese(milieu, "Financement sur ressources propres", "Total financé sur ressources propres", [("", etat.RessourcesPropres)]);

        var droite = r.Cells[4];
        Titre(droite, "Historique des situations d'exécution");
        var h = droite.Elements.AddTable();
        h.Borders.Width = 0.4;
        h.Borders.Color = Colors.Gray;
        foreach (var l in new[] { 1.2, 2.3, 2.3, 2.2 }) h.AddColumn(Unit.FromCentimeter(l));
        Ligne(h, true, "Année", "Budget final", "Exécution", "Disponible");
        foreach (var a in etat.Historique)
            Ligne(h, false, a.Annee.ToString(CultureInfo.InvariantCulture), Montant(a.BudgetFinal), Montant(a.Execution), Montant(a.Disponible));
        Ligne(h, true, "TOTAL", Montant(etat.Historique.Sum(a => a.BudgetFinal)), Montant(etat.Historique.Sum(a => a.Execution)),
            Montant(etat.Historique.Sum(a => a.Disponible)));

        TexteLibre(s, "Historique des évènements majeurs", etat.Evenements);
        TexteLibre(s, "Commentaire général", etat.Commentaire);
    }

    private static void Synthese(Cell cellule, string titre, string libelleTotal, IReadOnlyList<(string Partie, IReadOnlyList<PosteSynthese> Postes)> parties)
    {
        Titre(cellule, titre);
        var t = cellule.Elements.AddTable();
        t.AddColumn(Unit.FromCentimeter(6.4));
        t.AddColumn(Unit.FromCentimeter(2.6));
        foreach (var (partie, postes) in parties)
        {
            if (partie.Length > 0)
            {
                var r = t.AddRow();
                r.Cells[0].AddParagraph(partie).Format.Font.Bold = true;
            }
            foreach (var p in postes)
            {
                var r = t.AddRow();
                r.Cells[0].AddParagraph("- " + p.Libelle);
                r.Cells[1].AddParagraph(Montant(p.Montant)).Format.Alignment = ParagraphAlignment.Right;
            }
        }
        var total = t.AddRow();
        total.Format.Font.Bold = true;
        total.Shading.Color = GrisClair;
        total.Cells[0].AddParagraph(libelleTotal);
        total.Cells[1].AddParagraph(Montant(parties.Sum(x => x.Postes.Sum(p => p.Montant)))).Format.Alignment = ParagraphAlignment.Right;
        cellule.AddParagraph().Format.SpaceAfter = Unit.FromPoint(4);
    }

    private static void Ligne(Table t, bool entete, params string[] valeurs)
    {
        var r = t.AddRow();
        if (entete)
        {
            r.Format.Font.Bold = true;
            r.Shading.Color = GrisClair;
        }
        for (var i = 0; i < valeurs.Length; i++)
            r.Cells[i].AddParagraph(valeurs[i]).Format.Alignment = i == 0 ? ParagraphAlignment.Left : ParagraphAlignment.Right;
    }

    private static void Titre(Cell c, string texte)
    {
        var p = c.AddParagraph(texte);
        p.Format.Font.Bold = true;
        p.Format.Font.Underline = Underline.Single;
        p.Format.SpaceAfter = Unit.FromPoint(2);
    }

    private static void TexteLibre(Section s, string titre, string? texte)
    {
        var p = s.AddParagraph(titre);
        p.Format.Font.Bold = true;
        p.Format.Font.Underline = Underline.Single;
        p.Format.SpaceBefore = Unit.FromPoint(6);
        p.Format.KeepWithNext = true;
        var corps = s.AddParagraph(string.IsNullOrWhiteSpace(texte) ? "(néant)" : texte);
        corps.Format.Borders.Width = 0.4;
        corps.Format.Borders.Color = Colors.Gray;
        corps.Format.Borders.Distance = Unit.FromPoint(3);
    }

    private static void Anomalies(Section s, EtatFiche etat)
    {
        s.AddPageBreak();
        var titre = s.AddParagraph($"Anomalies et alertes · {etat.EnTete.CodeEpn} · projet de budget {etat.EnTete.ExerciceN1}");
        titre.Format.Font.Size = 10;
        titre.Format.Font.Bold = true;
        titre.Format.SpaceAfter = Unit.FromPoint(6);
        if (etat.Anomalies.Count == 0)
        {
            s.AddParagraph("Aucune anomalie.");
            return;
        }
        var t = s.AddTable();
        t.Borders.Width = 0.4;
        t.Borders.Color = Colors.Gray;
        foreach (var l in new[] { 1.6, 1.8, 13.0, 11.3 }) t.AddColumn(Unit.FromCentimeter(l));
        var r = t.AddRow();
        r.HeadingFormat = true;
        r.Shading.Color = Gris;
        r.Format.Font.Bold = true;
        string[] titres = ["Contrôle", "Niveau", "Message", "Justification"];
        for (var i = 0; i < titres.Length; i++) r.Cells[i].AddParagraph(titres[i]);
        foreach (var a in etat.Anomalies)
        {
            r = t.AddRow();
            r.Cells[0].AddParagraph(a.Code);
            var niveau = r.Cells[1].AddParagraph(a.Niveau);
            if (a.Niveau == "Bloquant") niveau.Format.Font.Color = Colors.Red;
            r.Cells[2].AddParagraph(a.Message);
            r.Cells[3].AddParagraph(a.Justification ?? "");
        }
    }
}
