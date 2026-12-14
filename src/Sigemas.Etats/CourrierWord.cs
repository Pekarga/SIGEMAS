using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

namespace Sigemas.Etats;

/// <summary>Écrit le courrier de mesures nouvelles en Word (.docx, A4 portrait), au format du courrier de la DCB, pour signature.</summary>
public static class CourrierWord
{
    private const string Police = "Arial";
    private const int LargeurUtile = 10206; // A4 (11906) moins deux marges de 850, en vingtièmes de point
    private static readonly int[] Colonnes = [450, 1900, 1150, 1350, 1050, 1050, 1100, 1050, 1106];
    private static readonly NumberFormatInfo Nombres = new() { NumberGroupSeparator = " ", NumberGroupSizes = [3], NegativeSign = "-" };

    /// <summary>Retire les caractères interdits en XML (caractères de contrôle collés depuis un autre logiciel).</summary>
    private static string Propre(string texte) => new([.. texte.Where(c => c is '\t' or '\n' or '\r' || (c >= ' ' && c != '\uFFFE' && c != '\uFFFF'))]);

    public static string Montant(decimal m) => Math.Round(m, 0, MidpointRounding.AwayFromZero).ToString("#,##0", Nombres);

    public static void Ecrire(EtatCourrier c, Stream sortie)
    {
        using (var doc = WordprocessingDocument.Create(sortie, WordprocessingDocumentType.Document, true))
        {
            var main = doc.AddMainDocumentPart();
            main.Document = new Document(new Body());
            var body = main.Document.Body!;
            Styles(main);
            var e = c.EnTete;

            body.Append(EnTeteAdministratif());
            body.Append(Para(""));
            body.Append(Cartouche(
                $"DESTINATAIRE : Monsieur le Directeur Général de l'{e.NomEpn} ({e.SigleEpn})",
                $"OBJET : Mesures nouvelles de la masse salariale {e.ExerciceN1} de l'{e.SigleEpn}",
                "OBSERVATIONS : Pour prise en compte"));
            if (c.Identification.Provisoire)
                body.Append(Para("Document provisoire : la fiche de l'EPN n'est pas validée.", gras: true, couleur: "C00000", avant: 120));
            body.Append(Para($"MASSE SALARIALE {e.ExerciceN1} ({e.SigleEpn}) : MESURES NOUVELLES", gras: true, taille: 24, centre: true, avant: 240, apres: 120));

            if (c.Mesures.Count == 0)
                body.Append(Para("Aucune mesure nouvelle n'est retenue pour cet EPN."));
            foreach (var m in c.Mesures)
            {
                body.Append(Para(m.Titre.ToUpper(CultureInfo.GetCultureInfo("fr-FR")), gras: true, souligne: true, avant: 200, apres: 80, suivant: true));
                body.Append(TableauMesure(m));
            }
            if (c.Mesures.Count > 0)
                body.Append(Para($"TOTAL DES MESURES NOUVELLES : {Montant(c.Total)} FCFA", gras: true, avant: 200));

            body.Append(Para("OBSERVATIONS", gras: true, souligne: true, avant: 240, apres: 80, suivant: true));
            body.Append(Para(string.IsNullOrWhiteSpace(c.Commentaire) ? "(néant)" : c.Commentaire!));
            if (!string.IsNullOrWhiteSpace(c.PriseEnCompte))
            {
                body.Append(Para("Prise en compte des observations de la DCB", gras: true, avant: 120, suivant: true));
                body.Append(Para(c.PriseEnCompte!));
            }
            body.Append(Para("Le Directeur du Contrôle Budgétaire", gras: true, droite: true, avant: 480));
            body.Append(Para(c.Identification.Texte, italique: true, taille: 14, avant: 600));

            body.Append(new SectionProperties(
                new PageSize { Width = 11906U, Height = 16838U },
                new PageMargin { Top = 850, Bottom = 850, Left = 850U, Right = 850U, Header = 425U, Footer = 425U, Gutter = 0U }));
            main.Document.Save();
        }
    }

    private static void Styles(MainDocumentPart main)
    {
        var styles = main.AddNewPart<StyleDefinitionsPart>();
        styles.Styles = new Styles(new DocDefaults(
            new RunPropertiesDefault(new RunPropertiesBaseStyle(
                new RunFonts { Ascii = Police, HighAnsi = Police, ComplexScript = Police, EastAsia = Police },
                new FontSize { Val = "20" }, new Languages { Val = "fr-FR" })),
            new ParagraphPropertiesDefault(new ParagraphPropertiesBaseStyle(new SpacingBetweenLines { After = "0", Line = "240", LineRule = LineSpacingRuleValues.Auto }))));
        styles.Styles.Save();
    }

    private static Paragraph Para(string texte, bool gras = false, bool italique = false, bool souligne = false, int taille = 0,
        bool centre = false, bool droite = false, int avant = 0, int apres = 0, string? couleur = null, bool suivant = false)
    {
        var pp = new ParagraphProperties();
        if (suivant) pp.Append(new KeepNext());
        pp.Append(new SpacingBetweenLines { Before = avant.ToString(CultureInfo.InvariantCulture), After = apres.ToString(CultureInfo.InvariantCulture) });
        if (centre || droite) pp.Append(new Justification { Val = centre ? JustificationValues.Center : JustificationValues.Right });
        var p = new Paragraph(pp);
        var lignes = texte.Replace("\r\n", "\n").Split('\n');
        for (var i = 0; i < lignes.Length; i++)
        {
            var rp = new RunProperties();
            if (gras) rp.Append(new Bold());
            if (italique) rp.Append(new Italic());
            if (couleur is not null) rp.Append(new Color { Val = couleur });
            if (taille > 0) rp.Append(new FontSize { Val = taille.ToString(CultureInfo.InvariantCulture) });
            if (souligne) rp.Append(new Underline { Val = UnderlineValues.Single });
            var run = new Run(rp);
            if (i > 0) run.Append(new Break());
            run.Append(new Text(Propre(lignes[i])) { Space = SpaceProcessingModeValues.Preserve });
            p.Append(run);
        }
        return p;
    }

    private static Table EnTeteAdministratif()
    {
        var t = new Table(new TableProperties(new TableWidth { Width = LargeurUtile.ToString(CultureInfo.InvariantCulture), Type = TableWidthUnitValues.Dxa },
            new TableLayout { Type = TableLayoutValues.Fixed }), new TableGrid(new GridColumn { Width = "5103" }, new GridColumn { Width = "5103" }));
        var gauche = new TableCell(Largeur(5103),
            Para("MINISTÈRE DE L'ÉCONOMIE,\nDES FINANCES ET DU BUDGET", gras: true, centre: true),
            Para("Direction Générale du Budget et des Finances", centre: true, avant: 120),
            Para("__________", centre: true),
            Para("DIRECTION DU CONTRÔLE BUDGÉTAIRE", gras: true, centre: true, avant: 120),
            Para("N° _____________ /MEFB/DGBF/DCB", centre: true, avant: 240));
        var droiteCellule = new TableCell(Largeur(5103),
            Para("RÉPUBLIQUE DE CÔTE D'IVOIRE", gras: true, centre: true),
            Para("Union – Discipline – Travail", italique: true, centre: true),
            Para("Abidjan, le", droite: true, avant: 720));
        t.Append(new TableRow(gauche, droiteCellule));
        return t;
    }

    private static Table Cartouche(params string[] lignes)
    {
        var t = new Table(new TableProperties(new TableWidth { Width = LargeurUtile.ToString(CultureInfo.InvariantCulture), Type = TableWidthUnitValues.Dxa },
            Bordures(), new TableLayout { Type = TableLayoutValues.Fixed }), new TableGrid(new GridColumn { Width = LargeurUtile.ToString(CultureInfo.InvariantCulture) }));
        foreach (var l in lignes)
        {
            var i = l.IndexOf(':');
            var p = new Paragraph(new ParagraphProperties(new SpacingBetweenLines { Before = "60", After = "60" }),
                new Run(new RunProperties(new Bold()), new Text(Propre(l[..(i + 1)])) { Space = SpaceProcessingModeValues.Preserve }),
                new Run(new Text(Propre(l[(i + 1)..])) { Space = SpaceProcessingModeValues.Preserve }));
            t.Append(new TableRow(new TableCell(Largeur(LargeurUtile), p)));
        }
        return t;
    }

    private static Table TableauMesure(MesureCourrier m)
    {
        var grille = new TableGrid(Colonnes.Select(w => new GridColumn { Width = w.ToString(CultureInfo.InvariantCulture) }));
        var t = new Table(new TableProperties(new TableWidth { Width = LargeurUtile.ToString(CultureInfo.InvariantCulture), Type = TableWidthUnitValues.Dxa },
            Bordures(), new TableLayout { Type = TableLayoutValues.Fixed }), grille);
        string[] titres = ["N°", "NOMS ET PRÉNOMS", "MATRICULE", "SOLDE ET INDEMNITÉS", "RETRAITE part patronale",
            "RETRAITE part salariale", "IMPÔT part patronale (y compris taxes)", "IMPÔT part salariale", "TOTAL"];
        var entete = new TableRow(new TableRowProperties(new TableHeader()));
        for (var i = 0; i < titres.Length; i++) entete.Append(Cellule(titres[i], Colonnes[i], gras: true, centre: true, fond: "D9D9D9", taille: 14));
        t.Append(entete);

        var n = 0;
        foreach (var l in m.Lignes)
        {
            decimal[] montants = [l.Remuneration, l.RetraitePatronale, l.RetraiteSalariale, l.ImpotPatronal, l.ImpotSalarial, l.Total];
            var r = new TableRow(new TableRowProperties(new CantSplit()),
                Cellule((++n).ToString(CultureInfo.InvariantCulture), Colonnes[0], centre: true), Cellule(l.Nom, Colonnes[1]), Cellule(l.Matricule, Colonnes[2]));
            for (var i = 0; i < montants.Length; i++) r.Append(Cellule(Montant(montants[i]), Colonnes[3 + i], droite: true));
            t.Append(r);
        }

        var total = new TableRow(new TableRowProperties(new CantSplit()));
        total.Append(Cellule("TOTAL " + m.Titre.ToUpper(CultureInfo.GetCultureInfo("fr-FR")), Colonnes[0] + Colonnes[1] + Colonnes[2], gras: true, fond: "F2F2F2", fusion: 3));
        decimal[] sommes = [m.Lignes.Sum(l => l.Remuneration), m.Lignes.Sum(l => l.RetraitePatronale), m.Lignes.Sum(l => l.RetraiteSalariale),
            m.Lignes.Sum(l => l.ImpotPatronal), m.Lignes.Sum(l => l.ImpotSalarial), m.Total];
        for (var i = 0; i < sommes.Length; i++) total.Append(Cellule(Montant(sommes[i]), Colonnes[3 + i], gras: true, droite: true, fond: "F2F2F2"));
        t.Append(total);
        return t;
    }

    private static TableCell Cellule(string texte, int largeur, bool gras = false, bool centre = false, bool droite = false, string? fond = null, int taille = 16,
        int fusion = 1)
    {
        var props = new TableCellProperties(new TableCellWidth { Width = largeur.ToString(CultureInfo.InvariantCulture), Type = TableWidthUnitValues.Dxa });
        if (fusion > 1) props.Append(new GridSpan { Val = fusion });
        if (fond is not null) props.Append(new Shading { Val = ShadingPatternValues.Clear, Color = "auto", Fill = fond });
        props.Append(new TableCellVerticalAlignment { Val = TableVerticalAlignmentValues.Center });
        var pp = new ParagraphProperties(new SpacingBetweenLines { Before = "20", After = "20" });
        if (centre || droite) pp.Append(new Justification { Val = centre ? JustificationValues.Center : JustificationValues.Right });
        var rp = new RunProperties();
        if (gras) rp.Append(new Bold());
        rp.Append(new FontSize { Val = taille.ToString(CultureInfo.InvariantCulture) });
        return new TableCell(props, new Paragraph(pp, new Run(rp, new Text(Propre(texte)) { Space = SpaceProcessingModeValues.Preserve })));
    }

    private static TableCellProperties Largeur(int largeur) =>
        new(new TableCellWidth { Width = largeur.ToString(CultureInfo.InvariantCulture), Type = TableWidthUnitValues.Dxa });

    private static TableBorders Bordures()
    {
        static T B<T>() where T : BorderType, new() => new() { Val = BorderValues.Single, Size = 4, Color = "808080" };
        return new TableBorders(B<TopBorder>(), B<LeftBorder>(), B<BottomBorder>(), B<RightBorder>(), B<InsideHorizontalBorder>(), B<InsideVerticalBorder>());
    }
}
