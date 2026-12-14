using ClosedXML.Excel;

namespace Sigemas.Etats.Tests;

public class FicheExcelTests
{
    private static XLWorkbook Ecrire(EtatFiche etat)
    {
        var flux = new MemoryStream();
        FicheExcel.Ecrire(etat, flux);
        flux.Position = 0;
        return new XLWorkbook(flux);
    }

    private static IXLRow Ligne(IXLWorksheet f, string texteColonneAouB)
        => f.RowsUsed().First(r => r.Cell(1).GetString() == texteColonneAouB || r.Cell(2).GetString() == texteColonneAouB);

    [Fact]
    public void Ecrire_EnTeteEtColonnesDuModele()
    {
        using var wb = Ecrire(ConstructeurEtatFicheTests.Exemple());
        var f = wb.Worksheet(1);
        Assert.Equal("Fiche INPHB 2027", f.Name);
        Assert.Equal("RÉPUBLIQUE DE CÔTE D'IVOIRE", f.Cell("A1").GetString());
        Assert.Contains("PROVISOIRE", f.Cell("A4").GetString());
        Assert.Contains("INPHB", f.Cell("A6").GetString());
        var entetes = Ligne(f, "Compte");
        Assert.Equal(["Budget voté 2026", "Budget actuel 2026", "Exécution au 30/06/2026", "Sorties", "Entrées", "Résultat projection",
            "Ajustements", "Projet de budget 2027", "Demande 2027 de l'EPN", "Écart projet − demande", "Observations"],
            Enumerable.Range(3, 11).Select(c => entetes.Cell(c).GetString()));
        Assert.Equal("( f ) = b - d + e", f.Cell(entetes.RowNumber() + 1, 8).GetString());
    }

    [Fact]
    public void Ecrire_MoisDeReference5_LibelleExecutionAu3105()
    {
        var etat = ConstructeurEtatFicheTests.Exemple();
        using var wb = Ecrire(etat with { EnTete = etat.EnTete with { MoisReference = 5 } });
        var entetes = Ligne(wb.Worksheet(1), "Compte");
        Assert.Equal("Exécution au 31/05/2026", entetes.Cell(5).GetString());
    }

    [Fact]
    public void Ecrire_LigneDeCompteEtFormules()
    {
        using var wb = Ecrire(ConstructeurEtatFicheTests.Exemple());
        var f = wb.Worksheet(1);
        var cat = Ligne(f, "661100");
        Assert.Equal([10_000, 11_000, 5_000, 700, 1_800, 12_100, -300, 11_800, 12_000],
            Enumerable.Range(3, 9).Select(c => cat.Cell(c).GetDouble()));
        // ABDEL (14/12) : écart entre le projet retenu et le projet de l'EPN, ( j ) = h − i.
        Assert.Equal(-200, cat.Cell(12).GetDouble());
        Assert.True(cat.Cell(12).HasFormula);
        Assert.Equal("Départs non remplacés", cat.Cell(13).GetString());
        Assert.True(cat.Cell(8).HasFormula);
        Assert.True(cat.Cell(10).HasFormula);
        var total = Ligne(f, "Total général charges de personnel");
        Assert.True(total.Cell(4).HasFormula);
        Assert.Equal(17_650, total.Cell(4).GetDouble());
        Assert.Equal(18_500, total.Cell(10).GetDouble());
        Assert.Equal(3_200, Ligne(f, "Charges fiscales et sociales").Cell(4).GetDouble());
    }

    [Fact]
    public void Ecrire_BlocsDuBasDeFiche()
    {
        using var wb = Ecrire(ConstructeurEtatFicheTests.Exemple());
        var f = wb.Worksheet(1);
        Assert.Equal(1_800, Ligne(f, "Total des entrées").Cell(3).GetDouble());
        Assert.Equal(750, Ligne(f, "Total des sorties").Cell(3).GetDouble());
        Assert.Equal(550, Ligne(f, "Total financé sur ressources propres").Cell(3).GetDouble());
        Assert.Equal(-200, Ligne(f, "Total des ajustements").Cell(3).GetDouble());
        Assert.Equal(10_685_455, Ligne(f, "2021").Cell(5).GetDouble());
        Assert.Equal("Transfert de 12 agents", f.Cell(Ligne(f, "Historique des évènements majeurs").RowNumber() + 1, 1).GetString());
        Assert.Contains(f.CellsUsed(), c => c.GetString() == ConstructeurEtatFicheTests.Provisoire.Texte);
    }

    [Fact]
    public void Ecrire_FicheValidee_SansProvisoire()
    {
        var valide = new Identification(DateTime.Now, "chef", "Validée", 1, false);
        using var wb = Ecrire(ConstructeurEtatFicheTests.Exemple(valide));
        Assert.DoesNotContain(wb.Worksheet(1).CellsUsed(), c => c.GetString().Contains("PROVISOIRE"));
    }

    [Fact]
    public void Ecrire_OngletAnomalies()
    {
        using var wb = Ecrire(ConstructeurEtatFicheTests.Exemple());
        var a = wb.Worksheet("Anomalies");
        var ligne = a.RowsUsed().First(r => r.Cell(1).GetString() == "CI-05");
        Assert.Equal(("Alerte", "Recrutements autorisés"), (ligne.Cell(2).GetString(), ligne.Cell(4).GetString()));
    }

    [Fact]
    public void Ecrire_MiseEnPage()
    {
        using var wb = Ecrire(ConstructeurEtatFicheTests.Exemple());
        var f = wb.Worksheet(1);
        Assert.Equal(XLPageOrientation.Landscape, f.PageSetup.PageOrientation);
        Assert.Equal(XLPaperSize.A4Paper, f.PageSetup.PaperSize);
        Assert.Equal("#,##0;-#,##0;\"-\"", Ligne(f, "661100").Cell(4).Style.NumberFormat.Format);
        Assert.Equal("Arial", f.Cell("A1").Style.Font.FontName);
    }
}

public class FicheExcelFichierTests
{
    /// <summary>Écrit un exemple dans le dossier temporaire (relu ici, et vérifiable à la main dans LibreOffice ou Excel).</summary>
    [Fact]
    public void Ecrire_Exemple_FichierRelisible()
    {
        var chemin = Path.Combine(Path.GetTempPath(), "sigemas-exemple-fiche.xlsx");
        using (var flux = File.Create(chemin)) FicheExcel.Ecrire(ConstructeurEtatFicheTests.Exemple(), flux);
        using var wb = new ClosedXML.Excel.XLWorkbook(chemin);
        Assert.Equal(2, wb.Worksheets.Count);
    }
}

public class FicheExcelRevueTests
{
    private static ClosedXML.Excel.XLWorkbook Ecrire(EtatFiche etat)
    {
        var flux = new MemoryStream();
        FicheExcel.Ecrire(etat, flux);
        flux.Position = 0;
        return new ClosedXML.Excel.XLWorkbook(flux);
    }

    [Theory]
    [InlineData("CHU/YOP")]
    [InlineData("UNIVFHB-ABIDJAN-COCODY-2")]
    [InlineData("A:B?C*[D]")]
    public void Ecrire_CodeEpnQuelconque_NomDOngletValide(string code)
    {
        var etat = ConstructeurEtatFicheTests.Exemple();
        using var wb = Ecrire(etat with { EnTete = etat.EnTete with { CodeEpn = code } });
        Assert.True(wb.Worksheet(1).Name.Length <= 31);
    }

    [Fact]
    public void Ecrire_TexteTresLong_HauteurDeLigneAdmise()
    {
        var etat = ConstructeurEtatFicheTests.Exemple() with { Evenements = string.Join("\n", Enumerable.Repeat("ligne", 60)) + new string('x', 6000) };
        using var wb = Ecrire(etat);
        Assert.All(wb.Worksheet(1).RowsUsed(), r => Assert.True(r.Height <= 409));
    }

    [Fact]
    public void Ecrire_TitresImprimes_IncluentLaBandeDesPeriodes()
    {
        using var wb = Ecrire(ConstructeurEtatFicheTests.Exemple());
        var f = wb.Worksheet(1);
        var bande = f.RowsUsed().First(r => r.Cell(3).GetString() == "EXERCICE EN COURS").RowNumber();
        Assert.Equal(bande, f.PageSetup.FirstRowToRepeatAtTop);
    }

    [Theory]
    [InlineData("CHU/YOP", "Fiche_CHU-YOP_2027.xlsx")]
    [InlineData("INPHB", "Fiche_INPHB_2027.xlsx")]
    public void NomDeFichier_SansCaractereInterdit(string code, string attendu)
        => Assert.Equal(attendu, NomsFichiers.Fiche(code, 2027, "xlsx"));
}
