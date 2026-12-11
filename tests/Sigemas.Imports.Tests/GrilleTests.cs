using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Securite;
using Sigemas.Donnees.Services;
using Sigemas.Donnees.Tests;
using Sigemas.Noyau;

namespace Sigemas.Imports.Tests;

public class GrilleTests : BaseDeTest
{
    /// <summary>Onglet « Grille (statut général) » : grades en ligne 4 (A7, A6, « A5 » avec espace…), indices en dessous.</summary>
    internal static byte[] ClasseurGrille(int indiceA7 = 1960)
    {
        using var wb = new XLWorkbook();
        wb.AddWorksheet("PLAN").Cell("B2").Value = "Grille (statut général) ";
        var f = wb.AddWorksheet("Grille (statut général) ");
        f.Cell("A2").Value = " BAREME 2018 (Statut général)";
        f.Cell("A3").Value = "Classe";
        f.Cell("C3").Value = "CATEGORIE A";
        string[] grades = ["A7", "A6", " A5", "B3", "C3", "D1"];
        for (var i = 0; i < grades.Length; i++) f.Cell(4, 3 + i).Value = grades[i];
        int[][] indices = [[indiceA7, 1315, 965, 680, 520, 400], [2015, 1360, 1005, 730, 545, 415]];
        for (var r = 0; r < indices.Length; r++)
        {
            f.Cell(5 + r, 2).Value = r + 1;
            for (var c = 0; c < indices[r].Length; c++) f.Cell(5 + r, 3 + c).Value = indices[r][c];
        }
        f.Cell(8, 3).Value = "Source : décret 2018";
        f.Cell(10, 3).Value = "Montant par code poste";
        f.Cell(11, 3).Value = 124;
        using var flux = new MemoryStream();
        wb.SaveAs(flux);
        return flux.ToArray();
    }

    [Fact]
    public void Lire_GrilleStatutGeneral_GradesEtIndices()
    {
        var g = ImportGrille.Lire(ClasseurGrille(), null);
        Assert.Equal(12, g.Count);
        Assert.Contains(("A7", 1960), g);
        Assert.Contains(("A5", 1005), g);
        Assert.Contains(("D1", 415), g);
        Assert.DoesNotContain(g, x => x.Grade == "B" || x.Indice < 100);
    }

    [Fact]
    public void Lire_SansLigneDeGrades_Refuse()
    {
        using var wb = new XLWorkbook();
        wb.AddWorksheet("Feuil1").Cell("A1").Value = "rien";
        using var flux = new MemoryStream();
        wb.SaveAs(flux);
        Assert.Equal("Aucune ligne de grades (A7, B3, C1…) trouvée dans l'onglet « Feuil1 ».",
            Assert.Throws<ErreurMetier>(() => ImportGrille.Lire(flux.ToArray(), null)).Message);
    }

    [Fact]
    public void ImporterGrille_ChargeEtude_Refuse()
    {
        using var db = NouveauContexte("aya");
        Assert.Throws<AccesRefuse>(() => new ServiceImports(db).ImporterGrille("Statut général", "grilles.xlsx", ClasseurGrille(), null));
    }

    [Fact]
    public void ImporterGrille_DeuxFois_RemplaceEtJournalise()
    {
        using (var db = NouveauContexte())
        {
            var s = new ServiceImports(db);
            s.ImporterGrille("Statut général", "grilles.xlsx", ClasseurGrille(), null);
            Assert.Equal(12, s.ImporterGrille("Statut général", "grilles.xlsx", ClasseurGrille(1970), null));
        }
        using var db2 = NouveauContexte();
        Assert.Equal(12, db2.IndicesGrille.AsNoTracking().Count());
        Assert.Contains(db2.IndicesGrille.AsNoTracking().ToList(), x => x.Grade == "A7" && x.Indice == 1970);
        Assert.Equal(2, db2.Journal.AsNoTracking().Count(j => j.Action == ActionJournal.Import && j.TypeObjet == "Grille"));
    }

    private (int C, int E, int A) Preparer(bool grille)
    {
        using var db = NouveauContexte();
        var c = new ServiceExercice(db).Ouvrir(2027).Id;
        var e = AjouterEpn(db, c).Epn.Id;
        if (grille) new ServiceImports(db).ImporterGrille("Statut général", "grilles.xlsx", ClasseurGrille(), null);
        return (c, e, AgentDe(e));
    }

    private IReadOnlyList<Noyau.Controles.Anomalie> Glissement(int c, int e, int a, int nouvelIndice)
    {
        using var db = NouveauContexte("aya");
        new ServiceMouvements(db).Ajouter(c, e, a, new ChangementIndice(TypeMouvement.GlissementCategoriel, Sens.Entree, new(2026, 7, 1),
            Categorie.A, 1315, nouvelIndice, new Bulletin(300_000m, 30_000m, 400_000m)));
        return new ServiceControles(db).ControlerMouvements(c, e);
    }

    [Fact]
    public void Ci02_IndiceHorsGrille_Alerte()
    {
        var (c, e, a) = Preparer(grille: true);
        var x = Assert.Single(Glissement(c, e, a, 1999), x => x.Code == "CI-02");
        Assert.Equal("Indice 1999 absent de la grille de la catégorie A.", x.Message);
    }

    [Fact]
    public void Ci02_IndiceDansLaGrille_RienASignaler()
    {
        var (c, e, a) = Preparer(grille: true);
        Assert.DoesNotContain(Glissement(c, e, a, 1960), x => x.Code == "CI-02");
    }

    [Fact]
    public void Ci02_SansGrille_RienASignaler()
    {
        var (c, e, a) = Preparer(grille: false);
        Assert.DoesNotContain(Glissement(c, e, a, 1999), x => x.Code == "CI-02");
    }
}
