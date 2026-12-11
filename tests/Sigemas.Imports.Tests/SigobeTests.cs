using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Services;
using Sigemas.Donnees.Tests;
using Sigemas.Noyau;
using static Sigemas.Imports.Tests.Fichiers;

namespace Sigemas.Imports.Tests;

/// <summary>Exports SIGOBE réels (situation d'exécution annexe et recettes), reproduits à l'identique de leur mise en page.</summary>
public class SigobeTests : BaseDeTest
{
    private static TableauLu Annexe(string date = "30/06/2026") => LecteurTableaux.Lire("annexe.pdf", AnnexeSigobe(date));

    [Fact]
    public void Annexe_TauxAPointDecimalLus_LigneNonRejetee()
    {
        var l = Annexe().Lignes.Single(x => x.Code == "629131");
        Assert.Empty(l.Illisibles);
        Assert.Equal((19_544_144m, 14_544_144m, 98.5m, 13_125_711m), (l.Montants[1], l.Montants[2], l.Montants[5], l.Montants[9]));
    }

    [Fact]
    public void Annexe_LibelleReplie_MontantsDeLaLigneSuivante()
    {
        var l = Annexe().Lignes.Single(x => x.Code == "648110");
        Assert.StartsWith("Pensions de retraite des fonctionnaires CGRAE", l.Libelle);
        Assert.Equal((85_105_688m, 89_105_688m, 512_113m), (l.Montants[1], l.Montants[2], l.Montants[11]));
    }

    [Fact]
    public void Annexe_MontantNegatifAvecEspace()
        => Assert.Equal(-1_500m, Annexe().Lignes.Single(x => x.Code == "661200").Montants[11]);

    [Fact]
    public void Annexe_BlocBiensEtServicesIgnore()
    {
        var t = Annexe();
        Assert.DoesNotContain(t.Lignes, l => l.Code == "601200");
        Assert.Equal(89_069_928m, Assert.Single(t.Lignes, l => l.Code == "669900").Montants[1]);
    }

    [Fact]
    public void Annexe_ModeleReconnu_ColonnesNommeesEtEnTete()
    {
        var t = Annexe();
        Assert.Equal(ModeleFichier.SigobeAnnexe, t.Modele);
        Assert.Equal(["Voté", "Actuel (A)", "Dépenses engagées saisies (B)", "Engagements visés CF", "Taux d'engagement (%)", "Liquidations visées CF",
            "OP émis", "OP visés CF", "OP pris en charge", "Taux de prise en charge (%)", "Disponible (A-B)"], t.Colonnes.OrderBy(c => c.Key).Select(c => c.Value));
        Assert.Equal(new EnTeteFichier(2026, "32060001", "Centre Hospitalier Universitaire de Yopougon", new DateOnly(2026, 6, 30)), t.EnTete);
    }

    [Fact]
    public void Recettes_ModeleReconnu()
    {
        var t = LecteurTableaux.Lire("recettes.pdf", RecettesSigobe());
        Assert.Equal(ModeleFichier.SigobeRecettes, t.Modele);
        Assert.Equal(-5_808_422m, t.Lignes.Single().Montants[7]);
        Assert.Equal("32060001", t.EnTete?.CodeEpn);
    }

    [Fact]
    public void ParDefaut_Annexe_ExecutionSurLesLiquidationsVisees()
    {
        var d = Correspondances.ParDefaut(TypeImport.Budget, Annexe());
        Assert.Equal((1, 2, 6), (d[Donnee.Vote], d[Donnee.Actuel], d[Donnee.Execution]));
    }

    private AnalyseImport Analyser(string codeEpn, byte[] pdf, string nom = "annexe.pdf")
    {
        int c, e;
        using (var db = NouveauContexte())
        {
            c = new ServiceExercice(db).Ouvrir(2027).Id;
            e = AjouterEpn(db, c, codeEpn).Epn.Id;
        }
        using var s = NouveauContexte();
        return new ServiceImports(s).Analyser(c, e, TypeImport.Budget, nom, pdf, null, Correspondances.ParDefaut(TypeImport.Budget, LecteurTableaux.Lire(nom, pdf)));
    }

    [Fact]
    public void Analyser_Annexe_ComptesDuPersonnelRetenus_SansRemarque()
    {
        var a = Analyser("32060001", AnnexeSigobe());
        Assert.Equal(["629131", "648110", "661200", "669900"], a.Lignes.Where(l => l.Rejet is null).Select(l => l.Code));
        Assert.Equal(0, a.LignesRejetees);
        Assert.Equal(19_544_144m + 85_105_688m + 305_075_751m + 89_069_928m, a.TotauxRetenus[Donnee.Vote]);
        Assert.Equal(13_125_711m + 81_418_825m + 238_963_201m + 108_588_173m, a.TotauxRetenus[Donnee.Execution]);
        Assert.Empty(a.Remarques);
    }

    [Fact]
    public void Analyser_AutreEpnAutreExerciceAutreDate_Signales()
    {
        var a = Analyser("INPHB", AnnexeSigobe("11/12/2025", "2025"));
        Assert.Contains("Le fichier porte sur l'EPN 32060001 (Centre Hospitalier Universitaire de Yopougon) et non sur INPHB : vérifiez l'EPN choisi.", a.Remarques);
        Assert.Contains("Le fichier porte sur l'exercice 2025 ; l'exercice 2027 attend l'exécution 2026.", a.Remarques);
        Assert.Contains("Exécution à la date comptable du 11/12/2025 : la fiche la présente comme l'exécution au 30/06 et l'estimation au 31/12 la double.", a.Remarques);
    }

    [Fact]
    public void Analyser_Recettes_Signale()
    {
        var a = Analyser("32060001", RecettesSigobe(), "recettes.pdf");
        Assert.Contains("Ce fichier est la situation d'exécution des recettes : la fiche n'en reprend rien. Importez la situation d'exécution annexe (dépenses).", a.Remarques);
    }
}
