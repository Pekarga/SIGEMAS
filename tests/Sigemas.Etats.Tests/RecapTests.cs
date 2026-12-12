using ClosedXML.Excel;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Services;
using Sigemas.Noyau.Controles;
using Sigemas.Noyau.Fiches;
using UglyToad.PdfPig;

namespace Sigemas.Etats.Tests;

public class RecapTests
{
    private static readonly Identification Id = new(new DateTime(2026, 12, 11, 15, 30, 0), "admin", "provisoire", null, true, "Récapitulatif");

    public static DonneesRecap Exemple(bool avecCadrage = true)
    {
        static LigneRecap L(string sigle, decimal actuel, decimal projet, decimal rp) =>
            new(0, sigle, sigle, "Non validée", new TotauxEpn(actuel, actuel, actuel / 2, projet + 10, projet, rp), "Commentaire " + sigle, null, null);
        var recap = ConstructeurRecap.Construire([
            ("103", "Présidence de la République", L("CEPICI", 1_000_000m, 1_100_000m, 0m)),
            ("103", "Présidence de la République", L("ARCOP", 2_000_000m, 2_100_000m, 100_000m)),
            ("333", "Enseignement supérieur", L("INPHB", 5_000_000m, 6_000_000m, 500_000m)),
        ]);
        return new DonneesRecap(2027, true, null, recap,
            [new AnomalieRecap("INPHB", new Anomalie("CI-11", NiveauControle.Alerte, "Projet total de l'EPN : +20,0 %", "EPN"), "Recrutements autorisés")],
            avecCadrage ? new Cadrage { CadrageTransmis = 9_000_000m, MesuresNouvelles = 300_000m, TransfertsSolde = 0m, MesuresAdditionnelles = 0m, SortiesCarriere = -100_000m } : null);
    }

    private static XLWorkbook Classeur(DonneesRecap d)
    {
        var flux = new MemoryStream();
        RecapExcel.Ecrire(d, Id, flux);
        flux.Position = 0;
        return new XLWorkbook(flux);
    }

    private static IXLRow LigneDe(IXLWorksheet f, string texte) => f.RowsUsed().First(r => r.Cell(2).GetString() == texte);

    [Fact]
    public void Excel_LignesEpnEtFormules()
    {
        using var wb = Classeur(Exemple());
        var f = wb.Worksheet(1);
        var arcop = LigneDe(f, "ARCOP");
        var n = arcop.RowNumber();
        Assert.Equal(1, arcop.Cell(1).GetValue<int>());
        Assert.Equal(2_000_000m, arcop.Cell(4).GetValue<decimal>());
        Assert.Equal($"E{n}*12/6", arcop.Cell(6).FormulaA1);
        Assert.Equal($"H{n}-I{n}", arcop.Cell(10).FormulaA1);
        Assert.Equal($"H{n}-D{n}", arcop.Cell(11).FormulaA1);
        Assert.Equal("Commentaire ARCOP", arcop.Cell(13).GetString());

        var st = LigneDe(f, "Sous-total Section 103");
        Assert.Equal($"SUM(H{n}:H{n + 1})", st.Cell(8).FormulaA1);
        var total = LigneDe(f, "Total général");
        Assert.Contains($"H{st.RowNumber()}", total.Cell(8).FormulaA1);
        Assert.Equal(9_200_000m, total.Cell(8).GetValue<decimal>()); // ClosedXML recalcule
        Assert.Contains("RÉCAPITULATIF", f.Cell(4, 1).GetString());
        Assert.Contains("NATIONAL", f.Cell(4, 1).GetString());
    }

    [Fact]
    public void Excel_MoisDeReference5_EstimationSur5MoisEtLibelles()
    {
        using var wb = Classeur(Exemple() with { MoisReference = 5 });
        var f = wb.Worksheet(1);
        var arcop = LigneDe(f, "ARCOP");
        Assert.Equal($"E{arcop.RowNumber()}*12/5", arcop.Cell(6).FormulaA1);
        Assert.Contains("Exécution au 31/05/2026", TextesRecap.Colonnes(2027, 5));
        Assert.Contains("Exécution au 30/06/2026", TextesRecap.Colonnes(2027, 6));
    }

    [Fact]
    public void Excel_BlocCadrage()
    {
        using var wb = Classeur(Exemple());
        var f = wb.Worksheet(1);
        var nouveau = f.RowsUsed().First(r => r.Cell(2).GetString() == "Nouveau cadrage");
        Assert.StartsWith("SUM(", nouveau.Cell(8).FormulaA1);
        Assert.Equal(9_200_000m, nouveau.Cell(8).GetValue<decimal>());
        var ecart = f.RowsUsed().First(r => r.Cell(2).GetString().StartsWith("Écart"));
        Assert.Equal(0m, ecart.Cell(8).GetValue<decimal>());
    }

    [Fact]
    public void Excel_SansCadrage_PasDeBloc()
    {
        using var wb = Classeur(Exemple(avecCadrage: false));
        Assert.DoesNotContain(wb.Worksheet(1).RowsUsed(), r => r.Cell(2).GetString() == "Nouveau cadrage");
    }

    [Fact]
    public void Excel_OngletAnomalies()
    {
        using var wb = Classeur(Exemple());
        var a = wb.Worksheet("Anomalies");
        var l = a.RowsUsed().First(r => r.Cell(1).GetString() == "INPHB");
        Assert.Equal(("CI-11", "Alerte", "Recrutements autorisés"), (l.Cell(2).GetString(), l.Cell(3).GetString(), l.Cell(5).GetString()));
    }

    [Fact]
    public void Excel_SynthesePourUneSection_TitreDeSection()
    {
        var d = Exemple() with { National = false, Section = "Section 103 · Présidence de la République" };
        using var wb = Classeur(d);
        var f = wb.Worksheet(1);
        Assert.Contains("SYNTHÈSE", f.Cell(4, 1).GetString());
        Assert.Equal("Section 103 · Présidence de la République", f.Cell(5, 1).GetString());
    }

    [Fact]
    public void Excel_Vide_PasDErreur()
    {
        var d = new DonneesRecap(2027, false, null, ConstructeurRecap.Construire([]), [], null);
        using var wb = Classeur(d);
        Assert.Equal(0m, LigneDe(wb.Worksheet(1), "Total général").Cell(8).GetValue<decimal>());
    }

    [Fact]
    public void Pdf_ContientTitreEtTotal()
    {
        var flux = new MemoryStream();
        RecapPdf.Ecrire(Exemple(), Id, flux);
        using var pdf = PdfDocument.Open(flux.ToArray());
        // À 6,5 points, PdfPig ne sépare pas toujours les mots : on compare sans espaces.
        var texte = string.Concat(pdf.GetPages().Select(p => p.Text)).Replace(" ", "").Replace("\u00a0", "");
        Assert.Contains("RÉCAPITULATIFNATIONAL", texte);
        Assert.Contains("Totalgénéral8000000", texte);
        Assert.Contains("Récapitulatifprovisoire", texte);
        Assert.Contains("CI-11", texte);
        Assert.Contains("Nouveaucadrage9200000", texte);
    }

    [Fact]
    public void NomsFichiers_Recap()
    {
        Assert.Equal("Recapitulatif_2027.xlsx", NomsFichiers.Recap(2027, null, "xlsx"));
        Assert.Equal("Synthese_103_2027.pdf", NomsFichiers.Recap(2027, "103", "pdf"));
    }
}
