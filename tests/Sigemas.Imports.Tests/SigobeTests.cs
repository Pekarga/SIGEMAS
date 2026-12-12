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
    public void ParDefaut_Annexe_ExecutionSurLesEngagementsVises()
    {
        var d = Correspondances.ParDefaut(TypeImport.Budget, Annexe());
        Assert.Equal((1, 2, 4), (d[Donnee.Vote], d[Donnee.Actuel], d[Donnee.Execution]));
    }

    private AnalyseImport Analyser(string codeEpn, byte[] pdf, string nom = "annexe.pdf", int moisReference = 6, string? codeSigobe = null)
    {
        int c, e;
        using (var db = NouveauContexte())
        {
            var ex = new ServiceExercice(db).Ouvrir(2027);
            c = ex.Id;
            if (moisReference != 6) new ServiceExercice(db).ModifierParametres(c, ex.Parametres with { MoisReference = moisReference });
            var epn = AjouterEpn(db, c, codeEpn).Epn;
            e = epn.Id;
            if (codeSigobe is not null) { epn.CodeSigobe = codeSigobe; db.SaveChanges(); }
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
    public void Analyser_CodeSigobeDeLEpn_ReconnuSansRemarque()
        => Assert.DoesNotContain(Analyser("CHU-YOP", AnnexeSigobe(), codeSigobe: "32060001").Remarques, r => r.Contains("porte sur l'EPN"));

    [Fact]
    public void Analyser_AutreEpnAutreExerciceAutreDate_Signales()
    {
        var a = Analyser("INPHB", AnnexeSigobe("11/12/2025", "2025"));
        Assert.Contains("Le fichier porte sur l'EPN 32060001 (Centre Hospitalier Universitaire de Yopougon) et non sur INPHB : vérifiez l'EPN choisi.", a.Remarques);
        Assert.Contains("Le fichier porte sur l'exercice 2025 ; l'exercice 2027 attend l'exécution 2026.", a.Remarques);
        Assert.Contains("Exécution à la date comptable du 11/12/2025 : la fiche la présente comme l'exécution au 30/06/2026 (mois de référence 6) et l'estimation au 31/12 la porte sur 12 mois.", a.Remarques);
    }

    [Fact]
    public void Analyser_MoisDeReference5_DateComptable3105SansRemarque()
        => Assert.Empty(Analyser("32060001", AnnexeSigobe("31/05/2026"), moisReference: 5).Remarques);

    [Fact]
    public void Analyser_MoisDeReference5_DateComptable3006Signalee()
    {
        Assert.Contains("Exécution à la date comptable du 30/06/2026 : la fiche la présente comme l'exécution au 31/05/2026 (mois de référence 5) et l'estimation au 31/12 la porte sur 12 mois.",
            Analyser("32060001", AnnexeSigobe("30/06/2026"), moisReference: 5).Remarques);
    }

    [Fact]
    public void Analyser_Recettes_Signale()
    {
        var a = Analyser("32060001", RecettesSigobe(), "recettes.pdf");
        Assert.Contains("Ce fichier est la situation d'exécution des recettes : la fiche n'en reprend rien. Importez la situation d'exécution annexe (dépenses).", a.Remarques);
    }
}

/// <summary>Recettes recouvrées N-1 et N : base de la prime d'intéressement (15 %, consigne d'ABDEL).</summary>
public class RecettesTests : BaseDeTest
{
    private static readonly IReadOnlyDictionary<Donnee, int> Recouvre = new Dictionary<Donnee, int> { [Donnee.Recouvre] = 6 };

    [Fact]
    public void Lecture_BlocDeChaqueLigne()
    {
        var t = LecteurTableaux.Lire("recettes.pdf", RecettesCompletes("2026", "11/12/2026"));
        Assert.Equal("02 Ressources propres", t.Lignes.Single(l => l.Code == "701210").Bloc);
        Assert.Equal("01 Ressources du budget général", t.Lignes.Single(l => l.Code == "731100").Bloc);
    }

    [Fact]
    public void ParDefaut_RecettesSurLaColonneRecettePec()
        => Assert.Equal(6, Correspondances.ParDefaut(TypeImport.Recettes, LecteurTableaux.Lire("r.pdf", RecettesCompletes("2026", "11/12/2026")))[Donnee.Recouvre]);

    private (int C, int E) Preparer()
    {
        using var db = NouveauContexte();
        var c = new ServiceExercice(db).Ouvrir(2027).Id;
        return (c, AjouterEpn(db, c, "32060001").Epn.Id);
    }

    [Fact]
    public void Analyser_SeulesLesRessourcesPropres()
    {
        var (c, e) = Preparer();
        using var db = NouveauContexte();
        var a = new ServiceImports(db).Analyser(c, e, TypeImport.Recettes, "r.pdf", RecettesCompletes("2026", "11/12/2026"), null, Recouvre);
        Assert.Equal(["701110", "701210"], a.Lignes.Where(l => l.Rejet is null).Select(l => l.Code));
        Assert.Equal("Hors ressources propres", a.Lignes.Single(l => l.Code == "731100").Rejet);
        Assert.Equal(25_116_109m + 518_198_031m, a.TotauxRetenus[Donnee.Recouvre]);
        Assert.Empty(a.Remarques);
    }

    [Fact]
    public void Integrer_EnregistreLesRecettesDeLAnnee_RemplaceLaPrecedente()
    {
        var (c, e) = Preparer();
        foreach (var fichier in new[] { RecettesCompletes("2026", "30/06/2026", 1m), RecettesCompletes("2026", "11/12/2026"), RecettesCompletes("2025", "31/12/2025") })
        {
            using var db = NouveauContexte();
            var s = new ServiceImports(db);
            s.Integrer(c, e, s.Analyser(c, e, TypeImport.Recettes, "r.pdf", fichier, null, Recouvre), fichier, null, Recouvre);
        }
        using var v = NouveauContexte();
        var est = new ServiceInteressement(v).Estimer(c, e);
        Assert.Equal(new RecettesAnnee(2025, new DateOnly(2025, 12, 31), 543_314_140m), est.NMoins1);
        Assert.Equal(new RecettesAnnee(2026, new DateOnly(2026, 12, 11), 543_314_140m), est.N);
    }

    [Fact]
    public void Integrer_AutreAnnee_Refuse()
    {
        var (c, e) = Preparer();
        var fichier = RecettesCompletes("2023", "31/12/2023");
        using var db = NouveauContexte();
        var s = new ServiceImports(db);
        var a = s.Analyser(c, e, TypeImport.Recettes, "r.pdf", fichier, null, Recouvre);
        Assert.Contains("Les recettes doivent porter sur 2026 (estimation de fin d'exercice) ou 2025 ; ce fichier porte sur 2023.", a.Remarques);
        Assert.Equal("Les recettes doivent porter sur 2026 (estimation de fin d'exercice) ou 2025 ; ce fichier porte sur 2023.",
            Assert.Throws<ErreurMetier>(() => s.Integrer(c, e, a, fichier, null, Recouvre)).Message);
    }

    [Fact]
    public void Interessement_EstimationEtReportDansLaFiche()
    {
        var (c, e) = Preparer();
        using (var db = NouveauContexte())
        {
            new ServiceBudget(db).EnregistrerLigne(c, e, CleCompte.Permanent("665950"), 0m, 30_698_850m, 0m, 0m, 0m, null);
            new ServiceInteressement(db).DefinirTaux(c, e, 0.15m);
            foreach (var fichier in new[] { RecettesCompletes("2026", "11/12/2026"), RecettesCompletes("2025", "31/12/2025", 0.9m) })
            {
                var s = new ServiceImports(db);
                s.Integrer(c, e, s.Analyser(c, e, TypeImport.Recettes, "r.pdf", fichier, null, Recouvre), fichier, null, Recouvre);
            }
        }
        using (var db = NouveauContexte())
        {
            var est = new ServiceInteressement(db).Estimer(c, e);
            Assert.Equal(0.15m, est.Taux);
            Assert.Equal((2025, 488_982_726m), (est.NMoins1!.Annee, est.NMoins1.Recouvre));
            Assert.Equal(574_810_612m, est.EstimationFinN);   // 543 314 140 × 365 / 345
            Assert.Equal(86_221_592m, est.Prime);
            Assert.Equal(30_698_850m, est.ProjetActuel);
            new ServiceInteressement(db).Reporter(c, e);
        }
        using (var db = NouveauContexte())
        {
            var fiche = new ServiceFiche(db).Calculer(c, e).Fiche;
            Assert.Equal(86_221_592m, fiche.Lignes.Where(l => l.Compte.Cle.Code == "665950").Sum(l => l.Projet));
            // Reporter deux fois ne cumule pas.
            new ServiceInteressement(db).Reporter(c, e);
        }
        using (var db = NouveauContexte())
            Assert.Equal(86_221_592m, new ServiceFiche(db).Calculer(c, e).Fiche.Lignes.Where(l => l.Compte.Cle.Code == "665950").Sum(l => l.Projet));
    }

    [Fact]
    public void Interessement_SansRecettesN_Refuse()
    {
        var (c, e) = Preparer();
        using var db = NouveauContexte();
        Assert.Null(new ServiceInteressement(db).Estimer(c, e).Prime);
        Assert.Equal("Importez d'abord la situation des recettes 2026 pour estimer la prime d'intéressement.",
            Assert.Throws<ErreurMetier>(() => new ServiceInteressement(db).Reporter(c, e)).Message);
    }

    [Fact]
    public void Interessement_SansTauxDeLEpn_PasDePrimeEtReportRefuse()
    {
        var (c, e) = Preparer();
        using (var db = NouveauContexte())
        {
            var fichier = RecettesCompletes("2026", "11/12/2026");
            var s = new ServiceImports(db);
            s.Integrer(c, e, s.Analyser(c, e, TypeImport.Recettes, "r.pdf", fichier, null, Recouvre), fichier, null, Recouvre);
        }
        using var v = NouveauContexte();
        var est = new ServiceInteressement(v).Estimer(c, e);
        Assert.Null(est.Taux);
        Assert.Null(est.Prime);
        Assert.Equal(574_810_612m, est.EstimationFinN);
        Assert.Equal("L'EPN n'a pas de taux de prime d'intéressement : le chargé d'étude l'indique si l'EPN y a droit.",
            Assert.Throws<ErreurMetier>(() => new ServiceInteressement(v).Reporter(c, e)).Message);
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(1.01)]
    public void DefinirTaux_HorsBornes_Refuse(decimal taux)
    {
        var (c, e) = Preparer();
        using var db = NouveauContexte();
        Assert.Equal("Le taux d'intéressement doit être compris entre 0 et 100 %.",
            Assert.Throws<ErreurMetier>(() => new ServiceInteressement(db).DefinirTaux(c, e, taux)).Message);
    }

    [Fact]
    public void DefinirTaux_ReprisALOuvertureDeLExerciceSuivant()
    {
        var (c, e) = Preparer();
        using (var db = NouveauContexte()) new ServiceInteressement(db).DefinirTaux(c, e, 0.12m);
        using var v = NouveauContexte();
        var suivant = new ServiceExercice(v).Ouvrir(2028).Id;
        Assert.Equal(0.12m, v.Epns.Single(x => x.ExerciceId == suivant).TauxInteressement);
        new ServiceInteressement(v).DefinirTaux(c, e, null);
        Assert.Null(v.Epns.Single(x => x.Id == e).TauxInteressement);
    }
}
