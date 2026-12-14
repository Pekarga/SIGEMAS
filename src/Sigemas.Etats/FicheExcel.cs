using ClosedXML.Excel;

namespace Sigemas.Etats;

/// <summary>
/// Écrit la fiche budgétaire de l'EPN au format du modèle « OIPR_BP » : montants saisis et calculés par SIGEMAS,
/// colonnes (f), (h), sous-totaux et totaux en formules Excel pour que le classeur reste vérifiable.
/// </summary>
public static class FicheExcel
{
    public const string FormatMontant = "#,##0;-#,##0;\"-\"";
    private const string Police = "Arial";
    private static readonly XLColor Gris = XLColor.FromHtml("#D9D9D9");
    private static readonly XLColor GrisClair = XLColor.FromHtml("#F2F2F2");

    // Colonnes : A code, B libellé, C (a) voté, D (b) actuel, E (c) exécution, F (d) sorties, G (e) entrées,
    // H (f) projection, I (g) ajustements, J (h) projet, K (i) demande, L (j) observations.
    private const int PremiereColonneMontant = 3, DerniereColonneMontant = 12, ColonneObservations = 13;

    public static void Ecrire(EtatFiche etat, Stream sortie)
    {
        using var wb = new XLWorkbook();
        wb.Style.Font.FontName = Police;
        wb.Style.Font.FontSize = 9;
        var f = wb.AddWorksheet(NomsFichiers.Onglet($"Fiche {etat.EnTete.CodeEpn} {etat.EnTete.ExerciceN1}"));
        var ligne = EcrireEnTete(f, etat);
        var debutTableau = ligne;
        ligne = EcrireTableau(f, etat, ligne, out var lignesComptes);
        ligne = EcrireBlocs(f, etat, ligne + 2, lignesComptes);
        f.Cell(ligne + 1, 1).Value = etat.Identification.Texte;
        f.Cell(ligne + 1, 1).Style.Font.Italic = true;

        MettreEnPage(f, etat, debutTableau, ligne + 1);
        EcrireAnomalies(wb, etat);
        wb.SaveAs(sortie);
    }

    private static int EcrireEnTete(IXLWorksheet f, EtatFiche etat)
    {
        var e = etat.EnTete;
        string[] lignes =
        [
            "RÉPUBLIQUE DE CÔTE D'IVOIRE",
            "Ministère de l'Économie, des Finances et du Budget",
            "Direction du Contrôle Budgétaire",
            etat.Titre,
            e.Section,
            $"EPN : {e.CodeEpn} · {e.SigleEpn} · {e.NomEpn}",
            $"Programme : {e.Programme ?? "non renseigné"} · Type d'EPN : {e.TypeEpn}",
        ];
        for (var i = 0; i < lignes.Length; i++) f.Cell(i + 1, 1).Value = lignes[i];
        f.Range("A1:A3").Style.Font.Bold = true;
        f.Cell(4, 1).Style.Font.SetBold().Font.SetFontSize(12);
        if (etat.Identification.Provisoire) f.Cell(4, 1).Style.Font.FontColor = XLColor.Red;
        return lignes.Length + 2;
    }

    private static int EcrireTableau(IXLWorksheet f, EtatFiche etat, int ligne, out Dictionary<string, List<int>> lignesComptes)
    {
        var (n, n1) = (etat.EnTete.ExerciceN, etat.EnTete.ExerciceN1);
        f.Cell(ligne, 3).Value = "EXERCICE EN COURS";
        f.Range(ligne, 3, ligne, 5).Merge();
        f.Cell(ligne, 6).Value = $"PROJECTION PROJET DE BUDGET {n1}";
        f.Range(ligne, 6, ligne, 13).Merge();
        StyleEntete(f.Range(ligne, 3, ligne, 13));
        ligne++;
        string[] titres = ["Compte", "Libellé", $"Budget voté {n}", $"Budget actuel {n}", etat.EnTete.LibelleExecution, "Sorties", "Entrées",
            "Résultat projection", "Ajustements", $"Projet de budget {n1}", $"Demande {n1} de l'EPN", "Écart projet − demande", "Observations"];
        string[] lettres = ["", "", "( a )", "( b )", "( c )", "( d )", "( e )", "( f ) = b - d + e", "( g )", "( h ) = f + g", "( i )", "( j ) = h - i", "( k )"];
        for (var c = 0; c < titres.Length; c++)
        {
            f.Cell(ligne, c + 1).Value = titres[c];
            f.Cell(ligne + 1, c + 1).Value = lettres[c];
        }
        StyleEntete(f.Range(ligne, 1, ligne + 1, 13));
        f.Row(ligne).Style.Alignment.WrapText = true;
        ligne += 2;

        lignesComptes = [];
        var comptes = new List<int>();
        var sousTotaux = new List<int>();
        var groupes = new List<int>();
        int? groupeCourant = null;

        void FermerGroupe()
        {
            if (groupeCourant is int g) Formules(f, g, sousTotaux.Select(r => r).ToList(), plage: false);
            sousTotaux.Clear();
        }

        foreach (var l in etat.Lignes)
        {
            switch (l.Genre)
            {
                case GenreLigne.Groupe:
                    FermerGroupe();
                    groupeCourant = ligne;
                    groupes.Add(ligne);
                    f.Cell(ligne, 1).Value = l.Libelle;
                    Style(f.Range(ligne, 1, ligne, 13), Gris, gras: true);
                    break;
                case GenreLigne.Compte:
                    f.Cell(ligne, 1).Value = l.Code;
                    f.Cell(ligne, 2).Value = l.Libelle;
                    decimal[] saisis = [l.Vote, l.Actuel, l.Execution, l.Sorties, l.Entrees];
                    for (var i = 0; i < saisis.Length; i++) f.Cell(ligne, 3 + i).Value = saisis[i];
                    f.Cell(ligne, 8).FormulaA1 = $"D{ligne}-F{ligne}+G{ligne}";
                    f.Cell(ligne, 9).Value = l.Ajustement;
                    f.Cell(ligne, 10).FormulaA1 = $"H{ligne}+I{ligne}";
                    f.Cell(ligne, 11).Value = l.Demande;
                    f.Cell(ligne, 12).FormulaA1 = $"J{ligne}-K{ligne}";
                    if (l.Observation is not null) f.Cell(ligne, ColonneObservations).Value = l.Observation;
                    comptes.Add(ligne);
                    lignesComptes.TryAdd(l.Code, []);
                    lignesComptes[l.Code].Add(ligne);
                    break;
                case GenreLigne.SousTotal:
                    f.Cell(ligne, 1).Value = l.Libelle;
                    Formules(f, ligne, comptes, plage: true);
                    Style(f.Range(ligne, 1, ligne, 13), GrisClair, gras: true);
                    sousTotaux.Add(ligne);
                    comptes.Clear();
                    break;
                case GenreLigne.TotalGeneral:
                    FermerGroupe();
                    groupeCourant = null;
                    f.Cell(ligne, 1).Value = l.Libelle;
                    Formules(f, ligne, groupes, plage: false);
                    Style(f.Range(ligne, 1, ligne, 13), Gris, gras: true);
                    break;
            }
            if (l.Genre != GenreLigne.Compte) f.Range(ligne, 1, ligne, 2).Merge();
            f.Range(ligne, PremiereColonneMontant, ligne, DerniereColonneMontant).Style.NumberFormat.Format = FormatMontant;
            ligne++;
        }
        var tableau = f.Range(ligne - etat.Lignes.Count - 2, 1, ligne - 1, 13);
        tableau.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
        tableau.Style.Border.OutsideBorder = XLBorderStyleValues.Medium;
        return ligne;
    }

    /// <summary>Formules de somme des colonnes (a) à (i) : plage continue de comptes, ou liste de lignes de totaux.</summary>
    private static void Formules(IXLWorksheet f, int ligne, IReadOnlyList<int> sources, bool plage)
    {
        for (var c = PremiereColonneMontant; c <= DerniereColonneMontant; c++)
        {
            var col = XLHelper.GetColumnLetterFromNumber(c);
            f.Cell(ligne, c).FormulaA1 = sources.Count == 0 ? "0"
                : plage ? $"SUM({col}{sources[0]}:{col}{sources[^1]})"
                : string.Join("+", sources.Select(s => $"{col}{s}"));
        }
    }

    private static int EcrireBlocs(IXLWorksheet f, EtatFiche etat, int ligne, Dictionary<string, List<int>> lignesComptes)
    {
        ligne = Bloc(f, ligne, "Synthèse des entrées", "Total des entrées",
            [("Encours", etat.EntreesEncours), ("Rappels", etat.EntreesRappels)]);
        ligne = Bloc(f, ligne + 1, "Synthèse des sorties", "Total des sorties",
            [($"Mesures ponctuelles {etat.EnTete.ExerciceN}", etat.SortiesPonctuelles), ($"Sorties {etat.EnTete.ExerciceN1}", etat.SortiesExercice)]);

        Titre(f, ++ligne, "Synthèse des ajustements");
        var debut = ++ligne;
        f.Cell(ligne, 2).Value = "Ajustements en hausse";
        f.Cell(ligne++, 3).Value = etat.AjustementsEnHausse;
        f.Cell(ligne, 2).Value = "Ajustements en baisse";
        f.Cell(ligne++, 3).Value = etat.AjustementsEnBaisse;
        Total(f, ligne++, "Total des ajustements", debut);

        Titre(f, ++ligne, "Financement sur ressources propres");
        debut = ++ligne;
        foreach (var (code, libelle) in ConstructeurEtatFiche.ComptesRessourcesPropres)
        {
            f.Cell(ligne, 2).Value = $"{libelle} ({code})";
            var sources = lignesComptes.GetValueOrDefault(code) ?? [];
            if (sources.Count > 0) f.Cell(ligne, 3).FormulaA1 = string.Join("+", sources.Select(r => $"J{r}"));
            else f.Cell(ligne, 3).Value = 0;
            f.Cell(ligne++, 3).Style.NumberFormat.Format = FormatMontant;
        }
        Total(f, ligne++, "Total financé sur ressources propres", debut);

        Titre(f, ++ligne, "Historique des situations d'exécution");
        ligne++;
        string[] entetes = ["Année", "", "Budget final", "Exécution", "Disponible"];
        for (var c = 0; c < entetes.Length; c++) f.Cell(ligne, c + 1).Value = entetes[c];
        StyleEntete(f.Range(ligne, 1, ligne, 5));
        debut = ++ligne;
        foreach (var h in etat.Historique)
        {
            f.Cell(ligne, 1).Value = h.Annee.ToString();
            f.Cell(ligne, 3).Value = h.BudgetFinal;
            f.Cell(ligne, 4).Value = h.Execution;
            f.Cell(ligne, 5).FormulaA1 = $"C{ligne}-D{ligne}";
            f.Range(ligne, 3, ligne, 5).Style.NumberFormat.Format = FormatMontant;
            ligne++;
        }
        f.Cell(ligne, 1).Value = "TOTAL";
        foreach (var col in "CDE")
            f.Cell(ligne, col - 'A' + 1).FormulaA1 = ligne > debut ? $"SUM({col}{debut}:{col}{ligne - 1})" : "0";
        Style(f.Range(ligne, 1, ligne, 5), GrisClair, gras: true);
        f.Range(ligne, 3, ligne, 5).Style.NumberFormat.Format = FormatMontant;

        ligne = Texte(f, ligne + 2, "Historique des évènements majeurs", etat.Evenements);
        return Texte(f, ligne + 1, "Commentaire général", etat.Commentaire);
    }

    private static int Bloc(IXLWorksheet f, int ligne, string titre, string libelleTotal, IReadOnlyList<(string Partie, IReadOnlyList<PosteSynthese> Postes)> parties)
    {
        Titre(f, ligne++, titre);
        var debut = ligne;
        foreach (var (partie, postes) in parties)
        {
            f.Cell(ligne, 2).Value = partie;
            f.Cell(ligne, 2).Style.Font.Bold = true;
            ligne++;
            foreach (var p in postes)
            {
                f.Cell(ligne, 2).Value = "- " + p.Libelle;
                f.Cell(ligne, 3).Value = p.Montant;
                f.Cell(ligne++, 3).Style.NumberFormat.Format = FormatMontant;
            }
        }
        Total(f, ligne, libelleTotal, debut);
        return ligne + 1;
    }

    private static void Total(IXLWorksheet f, int ligne, string libelle, int debut)
    {
        f.Cell(ligne, 2).Value = libelle;
        f.Cell(ligne, 3).FormulaA1 = ligne > debut ? $"SUM(C{debut}:C{ligne - 1})" : "0";
        f.Cell(ligne, 3).Style.NumberFormat.Format = FormatMontant;
        Style(f.Range(ligne, 2, ligne, 3), GrisClair, gras: true);
    }

    private static void Titre(IXLWorksheet f, int ligne, string texte)
    {
        f.Cell(ligne, 1).Value = texte;
        f.Cell(ligne, 1).Style.Font.SetBold().Font.SetUnderline();
    }

    private static int Texte(IXLWorksheet f, int ligne, string titre, string? texte)
    {
        Titre(f, ligne, titre);
        f.Cell(ligne + 1, 1).Value = texte ?? "";
        var zone = f.Range(ligne + 1, 1, ligne + 1, 13).Merge();
        zone.Style.Alignment.WrapText = true;
        zone.Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;
        zone.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        f.Row(ligne + 1).Height = Math.Min(409, 15 * Math.Max(2, (texte ?? "").Split('\n').Length + (texte ?? "").Length / 180)); // 409 : maximum d'Excel
        return ligne + 2;
    }

    private static void StyleEntete(IXLRange r)
    {
        r.Style.Font.Bold = true;
        r.Style.Fill.BackgroundColor = Gris;
        r.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        r.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        r.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        r.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
    }

    private static void Style(IXLRange r, XLColor fond, bool gras)
    {
        r.Style.Fill.BackgroundColor = fond;
        r.Style.Font.Bold = gras;
    }

    private static void MettreEnPage(IXLWorksheet f, EtatFiche etat, int debutTableau, int fin)
    {
        f.Column(1).Width = 11;
        f.Column(2).Width = 46;
        for (var c = PremiereColonneMontant; c <= DerniereColonneMontant; c++) f.Column(c).Width = 15;
        f.Column(ColonneObservations).Width = 30;
        f.Column(ColonneObservations).Style.Alignment.WrapText = true;
        f.SheetView.FreezeRows(debutTableau + 2);
        var p = f.PageSetup;
        p.PageOrientation = XLPageOrientation.Landscape;
        p.PaperSize = XLPaperSize.A4Paper;
        p.FitToPages(1, 0);
        p.SetRowsToRepeatAtTop(debutTableau, debutTableau + 2);
        p.PrintAreas.Add(1, 1, fin, 13);
        p.Margins.Left = p.Margins.Right = 0.4;
        p.Footer.Left.AddText(etat.Identification.Texte);
        p.Footer.Right.AddText("Page ");
        p.Footer.Right.AddText(XLHFPredefinedText.PageNumber);
        p.Footer.Right.AddText(" / ");
        p.Footer.Right.AddText(XLHFPredefinedText.NumberOfPages);
    }

    private static void EcrireAnomalies(XLWorkbook wb, EtatFiche etat)
    {
        var a = wb.AddWorksheet("Anomalies");
        a.Cell(1, 1).Value = $"Anomalies et alertes · {etat.EnTete.CodeEpn} · projet de budget {etat.EnTete.ExerciceN1}";
        a.Cell(1, 1).Style.Font.SetBold().Font.SetFontSize(11);
        string[] titres = ["Contrôle", "Niveau", "Message", "Justification"];
        for (var c = 0; c < titres.Length; c++) a.Cell(3, c + 1).Value = titres[c];
        StyleEntete(a.Range(3, 1, 3, 4));
        var ligne = 4;
        foreach (var x in etat.Anomalies)
        {
            a.Cell(ligne, 1).Value = x.Code;
            a.Cell(ligne, 2).Value = x.Niveau;
            a.Cell(ligne, 3).Value = x.Message;
            a.Cell(ligne, 4).Value = x.Justification ?? "";
            if (x.Niveau == "Bloquant") a.Cell(ligne, 2).Style.Font.FontColor = XLColor.Red;
            ligne++;
        }
        if (etat.Anomalies.Count == 0) a.Cell(ligne++, 1).Value = "Aucune anomalie.";
        a.Cell(ligne + 1, 1).Value = etat.Identification.Texte;
        a.Cell(ligne + 1, 1).Style.Font.Italic = true;
        a.Column(1).Width = 10;
        a.Column(2).Width = 10;
        a.Column(3).Width = 70;
        a.Column(4).Width = 50;
        a.Range(3, 3, ligne, 4).Style.Alignment.WrapText = true;
        a.PageSetup.PageOrientation = XLPageOrientation.Landscape;
        a.PageSetup.PaperSize = XLPaperSize.A4Paper;
        a.PageSetup.FitToPages(1, 0);
    }
}
