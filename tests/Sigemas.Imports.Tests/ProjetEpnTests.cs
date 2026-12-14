using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Services;
using Sigemas.Donnees.Tests;
using Sigemas.Noyau;
using static Sigemas.Imports.Tests.Fichiers;

namespace Sigemas.Imports.Tests;

/// <summary>ABDEL (14/12) : projet de masse salariale N+1 proposé par l'EPN, importé d'Excel, de PDF ou de Word.</summary>
public class ProjetEpnTests : BaseDeTest
{
    /// <summary>Document Word : titre, tableau « Compte | Libellé | Budget actuel 2026 | Projet 2027 ».</summary>
    internal static byte[] DocumentWord()
    {
        using var flux = new MemoryStream();
        using (var doc = WordprocessingDocument.Create(flux, WordprocessingDocumentType.Document))
        {
            var corps = new Body(new Paragraph(new Run(new Text("Projet de budget 2027 : masse salariale"))));
            var t = new Table();
            void LigneTableau(params string[] cellules) => t.Append(new TableRow(cellules.Select(c => new TableCell(new Paragraph(new Run(new Text(c)))))));
            LigneTableau("Compte", "Libellé", "Budget actuel 2026", "Projet 2027");
            LigneTableau("", "Salaires et accessoires du personnel permanent", "", "");
            LigneTableau("661100", "Fonctionnaires de catégorie A", "1 000 000", "1 250 000");
            LigneTableau("", "Personnel sous contrat", "", "");
            LigneTableau("662110", "Salaires du personnel sous contrat", "300 000", "330 000");
            corps.Append(t);
            doc.AddMainDocumentPart().Document = new Document(corps);
        }
        return flux.ToArray();
    }

    [Fact]
    public void LireWord_LignesDeComptesEtColonnes()
    {
        var t = LecteurTableaux.Lire("projet.docx", DocumentWord());
        Assert.Equal(["661100", "662110"], t.Lignes.Select(l => l.Code));
        Assert.Equal([Population.Permanent, Population.Contractuel], t.Lignes.Select(l => l.Population));
        Assert.Equal(1_250_000m, t.Lignes[0].Montants[4]);
        Assert.Equal(300_000m, t.Lignes[1].Montants[3]);
        Assert.Equal("Projet 2027", t.Colonnes[4]);
        // Colonne proposée : celle dont l'intitulé parle du projet.
        Assert.Equal(new Dictionary<Donnee, int> { [Donnee.Demande] = 4 }, Correspondances.ParDefaut(TypeImport.ProjetEpn, t));
    }

    private (int C, int E) Preparer()
    {
        using var db = NouveauContexte();
        var c = new ServiceExercice(db).Ouvrir(2027).Id;
        return (c, AjouterEpn(db, c).Epn.Id);
    }

    private void Integrer(int c, int e, string nom, byte[] fichier, IReadOnlyDictionary<Donnee, int> colonnes)
    {
        using var db = NouveauContexte("aya");
        var s = new ServiceImports(db);
        s.Integrer(c, e, s.Analyser(c, e, TypeImport.ProjetEpn, nom, fichier, null, colonnes), fichier, null, colonnes);
    }

    [Fact]
    public void ImporterProjetEpn_RemplitLaDemandeSeulement()
    {
        var (c, e) = Preparer();
        var budget = Correspondances.ParDefaut(TypeImport.Budget, estPdf: false);
        using (var db = NouveauContexte("aya"))
        {
            var s = new ServiceImports(db);
            var f = ClasseurFiche();
            s.Integrer(c, e, s.Analyser(c, e, TypeImport.Budget, "budget.xlsx", f, null, budget), f, null, budget);
        }
        // Projet de l'EPN : sa première colonne de montants, C.
        Assert.Equal(new Dictionary<Donnee, int> { [Donnee.Demande] = 3 }, Correspondances.ParDefaut(TypeImport.ProjetEpn, estPdf: false));
        Integrer(c, e, "projet.xlsx", ClasseurFiche(f => f.Cell("C13").Value = 1_100), Correspondances.ParDefaut(TypeImport.ProjetEpn, estPdf: false));

        using var db2 = NouveauContexte();
        var l = db2.LignesBudget.Single(x => x.EpnId == e && x.Code == "661100" && x.Population == Population.Permanent);
        Assert.Equal((900m, 1_000m, 400m, 1_100m), (l.Vote, l.Actuel, l.Execution, l.Demande));
        Assert.Contains(db2.Journal.ToList(), j => j.NouvelleValeur != null && j.NouvelleValeur.StartsWith("Projet de l'EPN : projet.xlsx"));
    }

    [Fact]
    public void ImporterProjetEpn_Word()
    {
        var (c, e) = Preparer();
        var doc = DocumentWord();
        Integrer(c, e, "projet.docx", doc, new Dictionary<Donnee, int> { [Donnee.Demande] = 4 });
        using var db = NouveauContexte();
        Assert.Equal(330_000m, db.LignesBudget.Single(x => x.EpnId == e && x.Code == "662110" && x.Population == Population.Contractuel).Demande);
    }
}
