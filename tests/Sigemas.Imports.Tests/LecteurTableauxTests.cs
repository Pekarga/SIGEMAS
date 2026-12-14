using Sigemas.Noyau;
using static Sigemas.Imports.Tests.Fichiers;

namespace Sigemas.Imports.Tests;

public class LecteurTableauxTests
{
    [Fact]
    public void Excel_ModeleFiche_LitCodesEtColonnes()
    {
        var t = LecteurTableaux.Lire("fiche.xlsx", ClasseurFiche());
        Assert.Equal(["OIPR_BP_2027", "Autre"], t.Onglets);
        Assert.Equal("OIPR_BP_2027", t.Onglet);
        var cat = t.Lignes.Single(l => l.Code == "661100");
        Assert.Equal((Population.Permanent, "Fonctionnaires de catégorie A"), (cat.Population, cat.Libelle));
        Assert.Equal(new Dictionary<int, decimal> { [3] = 900, [4] = 1000, [5] = 400 }, cat.Montants);
        Assert.Equal(5, t.Lignes.Count);
        Assert.Contains("Budget actuel 2026", t.Colonnes[4]);
    }

    [Fact]
    public void Excel_SuffixeMoinsUn_PermanentEtBlocSousContrat_Contractuel()
    {
        var t = LecteurTableaux.Lire("fiche.xlsx", ClasseurFiche());
        Assert.Equal(
            [("629131", Population.Permanent), ("661100", Population.Permanent), ("663300", Population.Permanent),
             ("662110", Population.Contractuel), ("663300", Population.Contractuel)],
            t.Lignes.Select(l => (l.Code, l.Population)));
    }

    [Fact]
    public void Excel_FormulesTexteEtNombresEnTexte_SansErreur()
    {
        var t = LecteurTableaux.Lire("fiche.xlsx", ClasseurFiche(f =>
        {
            Ligne(f, 20, "664300", "Cotisations CNPS", "-", "1 250 000", "");
            f.Cell(21, 1).Value = "665600";
            f.Cell(21, 3).FormulaA1 = "C13*2";
            f.Cell(21, 4).FormulaA1 = "1/0";
        }));
        Assert.Equal(new Dictionary<int, decimal> { [4] = 1_250_000m }, t.Lignes.Single(l => l.Code == "664300").Montants);
        Assert.Equal(1_800m, t.Lignes.Single(l => l.Code == "665600").Montants[3]);
    }

    [Fact]
    public void Excel_OngletChoisi()
    {
        var octets = ClasseurFiche();
        Assert.Equal("Aucun code de compte trouvé dans l'onglet « Autre ».",
            Assert.Throws<ErreurMetier>(() => LecteurTableaux.Lire("fiche.xlsx", octets, "Autre")).Message);
    }

    [Fact]
    public void Pdf_MontantsFrancaisMultiMots_UnSeulNombreParColonne()
    {
        var pdf = Pdf(
            [G(40, "Compte"), G(100, "Libellé"), D(400, "Voté"), D(500, "Actuel"), D(600, "Exécution")],
            [G(40, "661100"), G(100, "Fonctionnaires de catégorie A"), D(400, "1 250 000"), D(500, "1 300 000"), D(600, "650 000")],
            [G(40, "663300-1"), G(100, "Indemnités de résidence"), D(400, "-50 000"), D(500, "12"), D(600, "1 000 000 000")]);
        var t = LecteurTableaux.Lire("sigobe.pdf", pdf);
        Assert.Equal(new Dictionary<int, decimal> { [1] = 1_250_000m, [2] = 1_300_000m, [3] = 650_000m }, t.Lignes[0].Montants);
        Assert.Equal(new Dictionary<int, decimal> { [1] = -50_000m, [2] = 12m, [3] = 1_000_000_000m }, t.Lignes[1].Montants);
        Assert.Equal("Fonctionnaires de catégorie A", t.Lignes[0].Libelle);
    }

    [Fact]
    public void Pdf_ColonneVide_MontantsRestentDansLeurColonne()
    {
        var pdf = Pdf(
            [G(40, "661100"), G(100, "Catégorie A"), D(400, "100"), D(500, "200"), D(600, "300")],
            [G(40, "661200"), G(100, "Catégorie B"), D(500, "250")]);
        var t = LecteurTableaux.Lire("sigobe.pdf", pdf);
        Assert.Equal(new Dictionary<int, decimal> { [2] = 250m }, t.Lignes[1].Montants);
    }

    [Fact]
    public void Fichier_FormatInconnu_Refuse()
        => Assert.Equal("Format de fichier non pris en charge : utilisez un classeur Excel (.xlsx), un PDF ou un document Word (.docx).",
            Assert.Throws<ErreurMetier>(() => LecteurTableaux.Lire("note.odt", [1, 2, 3])).Message);

    [Fact]
    public void Word_Illisible_MessageClair()
        => Assert.StartsWith("Le fichier « note.docx » est illisible",
            Assert.Throws<ErreurMetier>(() => LecteurTableaux.Lire("note.docx", [1, 2, 3])).Message);

    [Fact]
    public void Fichier_Corrompu_MessageClair()
        => Assert.Equal("Le fichier « faux.xlsx » est illisible ou endommagé.",
            Assert.Throws<ErreurMetier>(() => LecteurTableaux.Lire("faux.xlsx", [1, 2, 3])).Message);

    [Fact]
    public void Pdf_SansTexte_Refuse()
        => Assert.Equal("Aucun texte lisible dans ce PDF (document scanné ?).",
            Assert.Throws<ErreurMetier>(() => LecteurTableaux.Lire("scan.pdf", Pdf())).Message);
}

public class LecteurTableauxRevueTests
{
    [Fact]
    public void Pdf_AnneeDansLeLibelle_NeDecalePasLesColonnes()
    {
        var pdf = Pdf(
            [G(40, "661100"), G(100, "Catégorie A"), D(400, "100"), D(500, "200")],
            [G(40, "663920"), G(100, "Prime exceptionnelle 2026"), D(400, "1 000"), D(500, "2 000")]);
        var t = LecteurTableaux.Lire("sigobe.pdf", pdf);
        Assert.Equal(new Dictionary<int, decimal> { [1] = 1_000m, [2] = 2_000m }, t.Lignes[1].Montants);
        Assert.Equal("Prime exceptionnelle 2026", t.Lignes[1].Libelle);
        Assert.Equal(2, t.Colonnes.Count);
    }

    [Theory]
    [InlineData("250,000")]
    [InlineData("1,250,000")]
    [InlineData("1.234.567")]
    public void Excel_MontantAmbigu_SignaleEtNonLu(string texte)
    {
        var t = LecteurTableaux.Lire("f.xlsx", ClasseurFiche(f => Ligne(f, 20, "664300", "Cotisations CNPS", texte)));
        var l = t.Lignes.Single(x => x.Code == "664300");
        Assert.Empty(l.Montants);
        Assert.Equal([texte], l.Illisibles);
    }

    [Fact]
    public void Excel_OngletPrefere_SelonLeType()
    {
        var octets = ClasseurFiche(onglet: "OIPR_BP_2027", avant: "Sorties  2027 ");
        Assert.Equal("OIPR_BP_2027", LecteurTableaux.Lire("f.xlsx", octets, null, ["BP", "FICHE"]).Onglet);
        Assert.Equal("Sorties  2027 ", LecteurTableaux.Lire("f.xlsx", octets).Onglet);
        Assert.Equal(2, LecteurTableaux.Lire("f.xlsx", octets).OngletsAvecComptes);
    }
}
