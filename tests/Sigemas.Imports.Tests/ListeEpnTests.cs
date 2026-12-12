using ClosedXML.Excel;
using Sigemas.Donnees.Securite;
using Sigemas.Donnees.Services;
using Sigemas.Donnees.Tests;
using Sigemas.Noyau;

namespace Sigemas.Imports.Tests;

/// <summary>Reprise de la liste des EPN (et autres organismes) du tableau récapitulatif, par section (ABDEL, 12/12).</summary>
public class ListeEpnTests : BaseDeTest
{
    /// <summary>À l'image de « Récap_Comtaire_2027 » : en-tête de section en B, EPN numérotés en A, sous-totaux, bloc « AUTRES ORGANISMES ».</summary>
    internal static byte[] Recap()
    {
        using var wb = new XLWorkbook();
        var f = wb.AddWorksheet("Récap_Comtaire_2027");
        f.Cell("A1").Value = "TABLEAU RECAPITULATIF DE LA MASSE SALARIALE 2027 DES EPN ET AUTRES ORGANISMES  PAR SECTION";
        f.Cell("A4").Value = "N°"; f.Cell("B4").Value = "SIGLE"; f.Cell("C4").Value = "Budget voté 2026";
        var lignes = new (object? A, string B)[]
        {
            (null, "103 PRESIDENCE DE LA REPUBLIQUE"), (1, "CEPICI"), (2, "ARCOP"), (null, "Sous Total Section 103"),
            (null, "333 MINISTERE DE L'ENSEIGNEMENT SUPERIEUR"), (3, "INPHB"), (null, "Sous Total Section 333"),
            (null, "Total EPN & CEI"), (null, ""), ("AUTRES ORGANISMES", ""),
            (null, "108 PRIMATURE ET SERVICES RATTACHES"), (1, "Centre d'Information & Communication Gouvernementale (CICG)"),
            (2, "Secrétariat National au Renforcement des Capacités"), (3, "CHU Bouaké"), (null, "Sous Total Section 108"),
            (null, "Total autres Organismes"), (null, "Total Général"),
        };
        var r = 7;
        foreach (var (a, b) in lignes)
        {
            if (a is int n) f.Cell(r, 1).Value = n; else if (a is string s) f.Cell(r, 1).Value = s;
            f.Cell(r, 2).Value = b;
            if (a is int) f.Cell(r, 3).Value = 1_000_000;
            r++;
        }
        using var flux = new MemoryStream();
        wb.SaveAs(flux);
        return flux.ToArray();
    }

    [Fact]
    public void Lire_SectionsSiglesEtAutresOrganismes()
    {
        var l = LecteurListeEpn.Lire(Recap());
        Assert.Equal(6, l.Count);
        Assert.Equal(("103", "PRESIDENCE DE LA REPUBLIQUE", "CEPICI", "CEPICI", "CEPICI"), (l[0].CodeSection, l[0].LibelleSection, l[0].Code, l[0].Sigle, l[0].Nom));
        Assert.Equal(("333", "INPHB"), (l[2].CodeSection, l[2].Code));
        Assert.Equal(("108", "CICG", "CICG", "Centre d'Information & Communication Gouvernementale"), (l[3].CodeSection, l[3].Code, l[3].Sigle, l[3].Nom));
        Assert.Equal(("SNRC", "Secrétariat National au Renforcement des Capacités"), (l[4].Code, l[4].Nom));
        Assert.Equal(("CHU-BOUAKE", "CHU Bouaké", "CHU Bouaké"), (l[5].Code, l[5].Sigle, l[5].Nom));
    }

    [Fact]
    public void Importer_AjouteLesAbsentsEtGardeLesExistants()
    {
        int c;
        using (var db = NouveauContexte())
        {
            c = new ServiceExercice(db).Ouvrir(2027).Id;
            AjouterEpn(db, c); // INPHB déjà saisi
        }
        using (var db = NouveauContexte())
            Assert.Equal((5, 1), new ServiceImports(db).ImporterListeEpn(c, "recap.xlsx", Recap()));
        using (var db = NouveauContexte())
        {
            Assert.Equal(["ARCOP", "CEPICI", "CHU-BOUAKE", "CICG", "INPHB", "SNRC"], db.Epns.Where(e => e.ExerciceId == c).Select(e => e.Code).OrderBy(x => x).ToList());
            Assert.Equal((0, 6), new ServiceImports(db).ImporterListeEpn(c, "recap.xlsx", Recap()));
            Assert.Equal("PRIMATURE ET SERVICES RATTACHES", db.Sections.Single(s => s.Code == "108").Libelle);
        }
    }

    [Fact]
    public void Importer_ParUnChargeEtude_Refuse()
    {
        int c;
        using (var db = NouveauContexte()) c = new ServiceExercice(db).Ouvrir(2027).Id;
        using var aya = NouveauContexte("aya");
        Assert.Throws<AccesRefuse>(() => new ServiceImports(aya).ImporterListeEpn(c, "recap.xlsx", Recap()));
    }

    [Fact]
    public void Lire_ClasseurSansListe_Refuse()
    {
        using var wb = new XLWorkbook();
        wb.AddWorksheet("Feuil1").Cell("A1").Value = "rien";
        using var flux = new MemoryStream();
        wb.SaveAs(flux);
        Assert.Equal("Aucun EPN trouvé : le classeur doit suivre le tableau récapitulatif (section en colonne B, EPN numérotés en colonne A).",
            Assert.Throws<ErreurMetier>(() => LecteurListeEpn.Lire(flux.ToArray())).Message);
    }
}
