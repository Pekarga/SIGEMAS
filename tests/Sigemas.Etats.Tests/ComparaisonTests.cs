using ClosedXML.Excel;
using Sigemas.Donnees.Services;
using Sigemas.Noyau.Fiches;
using UglyToad.PdfPig;

namespace Sigemas.Etats.Tests;

public class ComparaisonEtatsTests
{
    private static readonly Identification Id = new(new DateTime(2026, 12, 11, 16, 0, 0), "admin", "", null, false, "Comparaison");

    public static ResultatComparaison Exemple()
    {
        var lignes = ConstructeurComparaison.Comparer(
            [("INPHB", "INPHB", new MontantsCompares(1_000_000m, 100_000m, 100_000m, 0m)), ("ENSEA", "ENSEA", new MontantsCompares(400_000m, 0m, 0m, 0m))],
            [("INPHB", "INPHB", new MontantsCompares(1_200_000m, 50_000m, 300_000m, -50_000m))], 0.10m);
        return new ResultatComparaison(2027, 2028, AxeComparaison.Epn, null, 0.10m, lignes, ConstructeurComparaison.Total(lignes, 0.10m));
    }

    [Fact]
    public void Excel_FormulesEcartPourcentageEtPont()
    {
        var flux = new MemoryStream();
        ComparaisonExcel.Ecrire(Exemple(), Id, flux);
        flux.Position = 0;
        using var wb = new XLWorkbook(flux);
        var f = wb.Worksheet(1);
        Assert.Contains("2027", f.Cell(4, 1).GetString());
        Assert.Contains("2028", f.Cell(4, 1).GetString());
        var inphb = f.RowsUsed().First(r => r.Cell(1).GetString() == "INPHB");
        var n = inphb.RowNumber();
        Assert.Equal(1_000_000m, inphb.Cell(3).GetValue<decimal>());
        Assert.Equal(1_400_000m, inphb.Cell(4).GetValue<decimal>());
        Assert.Equal($"D{n}-C{n}", inphb.Cell(5).FormulaA1);
        Assert.Equal($"IF(C{n}=0,\"\",E{n}/C{n})", inphb.Cell(6).FormulaA1);
        Assert.Equal(0.4m, inphb.Cell(6).GetValue<decimal>());
        Assert.Equal((200_000m, -50_000m, 200_000m, -50_000m), (inphb.Cell(7).GetValue<decimal>(), inphb.Cell(8).GetValue<decimal>(),
            inphb.Cell(9).GetValue<decimal>(), inphb.Cell(10).GetValue<decimal>()));
        Assert.Equal("Oui", inphb.Cell(11).GetString());
        var total = f.RowsUsed().First(r => r.Cell(1).GetString() == "Total");
        Assert.StartsWith("SUM(", total.Cell(3).FormulaA1);
        Assert.Equal(1_400_000m, total.Cell(3).GetValue<decimal>());
    }

    [Fact]
    public void Pdf_TitreEtLignes()
    {
        var flux = new MemoryStream();
        ComparaisonPdf.Ecrire(Exemple(), Id, flux);
        using var pdf = PdfDocument.Open(flux.ToArray());
        var texte = string.Concat(pdf.GetPages().Select(p => p.Text)).Replace(" ", "").Replace(" ", "");
        Assert.Contains("COMPARAISONDESEXERCICES2027ET2028", texte);
        Assert.Contains("INPHB", texte);
        Assert.Contains("+40,0%", texte);
    }

    [Fact]
    public void NomFichier() => Assert.Equal("Comparaison_2027_2028_EPN.xlsx", NomsFichiers.Comparaison(2027, 2028, AxeComparaison.Epn, "xlsx"));
}
