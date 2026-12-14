using Sigemas.Donnees.Entites;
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
            Assert.Equal((5, 0, 1), new ServiceImports(db).ImporterListeEpn(c, "recap.xlsx", Recap()));
        using (var db = NouveauContexte())
        {
            Assert.Equal(["ARCOP", "CEPICI", "CHU-BOUAKE", "CICG", "INPHB", "SNRC"], db.Epns.Where(e => e.ExerciceId == c).Select(e => e.Code).OrderBy(x => x).ToList());
            Assert.Equal((0, 0, 6), new ServiceImports(db).ImporterListeEpn(c, "recap.xlsx", Recap()));
            Assert.Equal("PRIMATURE ET SERVICES RATTACHES", db.Sections.Single(s => s.Code == "108").Libelle);
        }
    }

    /// <summary>Référentiel tiré de l'état SIGOBE « Situation d'exécution par ligne » : une ligne d'en-tête, code SIGOBE de l'EPN.</summary>
    internal static byte[] Referentiel()
    {
        using var wb = new XLWorkbook();
        var f = wb.AddWorksheet("Référentiel EPN");
        f.Cell("A1").Value = "Référentiel des EPN";
        string?[][] lignes =
        [
            ["Code section", "Libellé section", "Code SIGOBE", "Sigle", "Nom", "Origine / écart"],
            ["103", "PRESIDENCE DE LA REPUBLIQUE", "26096", "CEPICI", "Centre de Promotion des Investissements en Côte d'Ivoire", "SIGOBE et récapitulatif"],
            ["333", "MINISTERE DE L'ENSEIGNEMENT SUPERIEUR", "26064", "INPHB", "Institut National Polytechnique Félix Houphouet Boigny", "SIGOBE et récapitulatif"],
            ["335", "MINISTERE DE LA SANTE", "", "EPHR KATIOLA", "EPHR KATIOLA", "Récapitulatif seulement"],
            ["335", "MINISTERE DE LA SANTE", "26041", "CHU Yopougon", "Centre Hospitalier Universitaire de Yopougon", "SIGOBE seulement"],
            [null, null, null, null, null, null],
        ];
        for (var i = 0; i < lignes.Length; i++)
            for (var j = 0; j < lignes[i].Length; j++)
                if (lignes[i][j] is { } v) f.Cell(3 + i, 1 + j).Value = v;
        using var flux = new MemoryStream();
        wb.SaveAs(flux);
        return flux.ToArray();
    }

    [Fact]
    public void Lire_Referentiel_CodeDuSigleEtCodeSigobeAPart()
    {
        var l = LecteurListeEpn.Lire(Referentiel());
        Assert.Equal(4, l.Count);
        // ABDEL (12/12) : le code de l'EPN reste le sien (tiré du sigle) ; le code SIGOBE est gardé à part pour les imports.
        Assert.Equal(("103", "PRESIDENCE DE LA REPUBLIQUE", "CEPICI", "CEPICI", "Centre de Promotion des Investissements en Côte d'Ivoire", "26096", true),
            (l[0].CodeSection, l[0].LibelleSection, l[0].Code, l[0].Sigle, l[0].Nom, l[0].CodeSigobe, l[0].Referentiel));
        Assert.Equal(("EPHR-KATIOLA", "EPHR KATIOLA", null), (l[2].Code, l[2].Sigle, l[2].CodeSigobe));
        Assert.Equal(("CHU-YOPOUGON", "26041"), (l[3].Code, l[3].CodeSigobe));
        Assert.False(LecteurListeEpn.Lire(Recap())[0].Referentiel);
    }

    [Fact]
    public void Importer_Referentiel_CompleteNomSectionEtCodeSigobe_SansChangerLeCode()
    {
        int c;
        using (var db = NouveauContexte())
        {
            c = new ServiceExercice(db).Ouvrir(2027).Id;
            Assert.Equal((6, 0, 0), new ServiceImports(db).ImporterListeEpn(c, "recap.xlsx", Recap()));
        }
        using (var db = NouveauContexte())
            Assert.Equal((2, 2, 0), new ServiceImports(db).ImporterListeEpn(c, "referentiel.xlsx", Referentiel()));
        using (var db = NouveauContexte())
        {
            var cepici = db.Epns.Single(e => e.ExerciceId == c && e.Code == "CEPICI");
            Assert.Equal(("26096", "Centre de Promotion des Investissements en Côte d'Ivoire"), (cepici.CodeSigobe, cepici.Nom));
            Assert.Equal("26064", db.Epns.Single(e => e.ExerciceId == c && e.Code == "INPHB").CodeSigobe);
            Assert.Equal(["ARCOP", "CEPICI", "CHU-BOUAKE", "CHU-YOPOUGON", "CICG", "EPHR-KATIOLA", "INPHB", "SNRC"],
                db.Epns.Where(e => e.ExerciceId == c).Select(e => e.Code).OrderBy(x => x).ToList());
            Assert.Equal((0, 0, 4), new ServiceImports(db).ImporterListeEpn(c, "referentiel.xlsx", Referentiel()));
        }
    }

    [Fact]
    public void AjouterEpn_GardeLeCodeSigobe()
    {
        int c, e;
        using (var db = NouveauContexte())
        {
            c = new ServiceExercice(db).Ouvrir(2027).Id;
            e = new ServiceReferentiels(db).AjouterEpn(c, "335", "Santé", "CHU-YOP", "CHU Yopougon", "CHU de Yopougon", TypeEpn.EPA, codeSigobe: "32060001").Id;
        }
        using var db2 = NouveauContexte();
        Assert.Equal("32060001", db2.Epns.Single(x => x.Id == e).CodeSigobe);
    }

    [Fact]
    public void Importer_ParUnChargeEtude_AjouteSansAffecter_EtNeCorrigeQueSesEpn()
    {
        int c;
        using (var db = NouveauContexte())
        {
            c = new ServiceExercice(db).Ouvrir(2027).Id;
            AjouterEpn(db, c); // INPHB, pris en charge par aya
            AjouterEpn(db, c, "CEPICI"); // pas à aya
        }
        using (var aya = NouveauContexte("aya"))
        {
            Assert.Equal((2, 1, 1), new ServiceImports(aya).ImporterListeEpn(c, "referentiel.xlsx", Referentiel()));
            Assert.Equal(["INPHB"], new ServiceReferentiels(aya).EpnAccessibles(c).Select(e => e.Code));
        }
        using var db2 = NouveauContexte();
        Assert.Equal("Institut CEPICI", db2.Epns.Single(e => e.Code == "CEPICI").Nom);
        Assert.Equal("26064", db2.Epns.Single(e => e.Code == "INPHB").CodeSigobe);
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
