using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Securite;
using Sigemas.Donnees.Services;
using Sigemas.Donnees.Tests;
using Sigemas.Noyau;
using static Sigemas.Imports.Tests.Fichiers;

namespace Sigemas.Imports.Tests;

public class ServiceImportsTests : BaseDeTest
{
    private static readonly IReadOnlyDictionary<Donnee, int> Fiche = Correspondances.ParDefaut(TypeImport.Budget, estPdf: false);
    private static readonly IReadOnlyDictionary<Donnee, int> Solde = Correspondances.ParDefaut(TypeImport.Solde, estPdf: false);

    private (int C, int E) Preparer()
    {
        using var db = NouveauContexte();
        var c = new ServiceExercice(db).Ouvrir(2027).Id;
        return (c, AjouterEpn(db, c).Epn.Id);
    }

    /// <summary>Classeur « Données de la Solde » : C transfert, D avancement, E prime exceptionnelle, F spécialité, G autre.</summary>
    private static byte[] ClasseurSolde(decimal transfert = 5_000_000m) => ClasseurFiche(f =>
    {
        f.Clear();
        f.Cell("C4").Value = "Transfert solde 2027";
        f.Cell("D4").Value = "Avancement indiciaire 2027";
        Ligne(f, 7, "661100", "Fonctionnaires de catégorie A", transfert, 1_000_000m);
        Ligne(f, 8, "663300-1", "Indemnités de résidence", 750_000m);
    }, "DONNEES DE LA SOLDE");

    private AnalyseImport Analyser(string qui, int c, int e, TypeImport type, byte[] fichier, string nom = "budget.xlsx")
    {
        using var db = NouveauContexte(qui);
        return new ServiceImports(db).Analyser(c, e, type, nom, fichier, null, type == TypeImport.Budget ? Fiche : Solde);
    }

    private void Integrer(string qui, int c, int e, TypeImport type, byte[] fichier, string nom = "budget.xlsx")
    {
        using var db = NouveauContexte(qui);
        var s = new ServiceImports(db);
        var colonnes = type == TypeImport.Budget ? Fiche : Solde;
        s.Integrer(c, e, s.Analyser(c, e, type, nom, fichier, null, colonnes), fichier, null, colonnes);
    }

    [Fact]
    public void Analyser_Budget_TotauxEtRejets()
    {
        var (c, e) = Preparer();
        var a = Analyser("aya", c, e, TypeImport.Budget, ClasseurFiche(f => Ligne(f, 19, "999999", "Compte inventé", 1, 2, 3)));
        Assert.Equal(6, a.LignesLues);
        Assert.Equal("Compte inconnu de la nomenclature", a.Lignes.Single(l => l.Code == "999999").Rejet);
        Assert.Equal(5, a.Lignes.Count(l => l.Rejet is null));
        Assert.Equal(1_448m, a.TotauxRetenus[Donnee.Actuel]);
        Assert.Equal(1_450m, a.TotauxFichier[Donnee.Actuel]);
        Assert.Null(a.DejaImporte);
    }

    [Fact]
    public void Analyser_CompteEnDouble_CumuleEtSignale()
    {
        var (c, e) = Preparer();
        var a = Analyser("aya", c, e, TypeImport.Budget, ClasseurFiche(f => Ligne(f, 19, "662110", "Salaires sous contrat (suite)", 1, 2, 3)));
        Assert.Contains("Le compte 662110 (Contractuel) figure 2 fois : montants cumulés.", a.Remarques);
        Assert.Equal(302m, a.Lignes.Single(l => l.Code == "662110").Montants[Donnee.Actuel]);
    }

    [Fact]
    public void Integrer_Budget_MetAJourSansToucherAjustement()
    {
        var (c, e) = Preparer();
        using (var db = NouveauContexte())
            new ServiceBudget(db).EnregistrerLigne(c, e, CleCompte.Permanent("661100"), 0, 1, 0, 777, -50, "garder");
        Integrer("aya", c, e, TypeImport.Budget, ClasseurFiche());
        using var db2 = NouveauContexte();
        var l = db2.LignesBudget.AsNoTracking().Single(x => x.Code == "661100" && x.Population == Population.Permanent);
        Assert.Equal((900m, 1000m, 400m, 777m, -50m, "garder"), (l.Vote, l.Actuel, l.Execution, l.Demande, l.Ajustement, l.Observation));
        Assert.Equal(8m, db2.LignesBudget.AsNoTracking().Single(x => x.Code == "663300" && x.Population == Population.Contractuel).Actuel);
    }

    [Fact]
    public void Integrer_Budget_ColonneNonChoisie_NonModifiee()
    {
        var (c, e) = Preparer();
        using (var db = NouveauContexte())
            new ServiceBudget(db).EnregistrerLigne(c, e, CleCompte.Permanent("661100"), 123, 456, 0, 0, 0, null);
        var execSeule = new Dictionary<Donnee, int> { [Donnee.Execution] = 5 };
        using (var db = NouveauContexte("aya"))
        {
            var s = new ServiceImports(db);
            var octets = ClasseurFiche();
            s.Integrer(c, e, s.Analyser(c, e, TypeImport.Budget, "sigobe.xlsx", octets, null, execSeule), octets, null, execSeule);
        }
        using var db2 = NouveauContexte();
        var l = db2.LignesBudget.AsNoTracking().Single(x => x.Code == "661100" && x.Population == Population.Permanent);
        Assert.Equal((123m, 456m, 400m), (l.Vote, l.Actuel, l.Execution));
    }

    [Fact]
    public void Integrer_Solde_MouvementsValidesAvecPiece()
    {
        var (c, e) = Preparer();
        Integrer("aya", c, e, TypeImport.Solde, ClasseurSolde(), "solde.xlsx");
        using var db = NouveauContexte();
        var fiche = new ServiceFiche(db).Calculer(c, e).Fiche;
        Assert.Equal(6_000_000m, fiche.Lignes.Single(l => l.Compte.Cle == CleCompte.Permanent("661100")).Entrees);
        Assert.Equal(750_000m, fiche.Lignes.Single(l => l.Compte.Cle == CleCompte.Permanent("663300")).Entrees);
        var mouvements = db.Mouvements.AsNoTracking().ToList();
        Assert.Equal(3, mouvements.Count);
        Assert.All(mouvements, m => Assert.Equal(StatutMouvement.Valide, m.Statut));
        Assert.Contains(mouvements, m => m.Type == TypeMouvement.TransfertSolde);
        Assert.Contains(mouvements, m => m.Type == TypeMouvement.Avancement);
        Assert.Equal(3, db.Pieces.AsNoTracking().Count());
    }

    [Fact]
    public void Integrer_Solde_DeuxiemeImport_RemplaceLePremier()
    {
        var (c, e) = Preparer();
        Integrer("aya", c, e, TypeImport.Solde, ClasseurSolde(), "solde.xlsx");
        Integrer("aya", c, e, TypeImport.Solde, ClasseurSolde(2_000_000m), "solde-v2.xlsx");
        using var db = NouveauContexte();
        var fiche = new ServiceFiche(db).Calculer(c, e).Fiche;
        Assert.Equal(3_000_000m, fiche.Lignes.Single(l => l.Compte.Cle == CleCompte.Permanent("661100")).Entrees);
        Assert.Equal(3, db.Mouvements.AsNoTracking().Count(m => m.Statut == StatutMouvement.Annule));
    }

    [Fact]
    public void Analyser_MemeFichier_DejaImporte()
    {
        var (c, e) = Preparer();
        var octets = ClasseurFiche();
        Integrer("aya", c, e, TypeImport.Budget, octets);
        var a = Analyser("aya", c, e, TypeImport.Budget, octets);
        Assert.StartsWith("Ce fichier a déjà été importé le ", a.DejaImporte);
        Assert.EndsWith(" par aya.", a.DejaImporte);
    }

    [Fact]
    public void Integrer_ContenuDifferent_Refuse()
    {
        var (c, e) = Preparer();
        using var db = NouveauContexte("aya");
        var s = new ServiceImports(db);
        var vue = s.Analyser(c, e, TypeImport.Budget, "budget.xlsx", ClasseurFiche(), null, Fiche);
        var autre = ClasseurFiche(f => f.Cell(13, 4).Value = 5_000);
        Assert.Equal("Le fichier a changé depuis la vérification : relancez l'analyse.",
            Assert.Throws<ErreurMetier>(() => s.Integrer(c, e, vue, autre, null, Fiche)).Message);
    }

    [Fact]
    public void Integrer_Journalise()
    {
        var (c, e) = Preparer();
        Integrer("aya", c, e, TypeImport.Budget, ClasseurFiche());
        using var db = NouveauContexte();
        var j = db.Journal.AsNoTracking().Where(x => x.Action == ActionJournal.Import).ToList().Single();
        Assert.Equal("INPHB", j.CodeEpn);
        Assert.Contains("budget.xlsx", j.NouvelleValeur);
        Assert.Contains("5 lignes", j.NouvelleValeur);
    }

    [Fact]
    public void Analyser_EpnNonAffecte_Refuse()
    {
        int c, autre;
        using (var db = NouveauContexte())
        {
            c = new ServiceExercice(db).Ouvrir(2027).Id;
            autre = AjouterEpn(db, c, "ENSEA").Epn.Id;
        }
        Assert.Throws<AccesRefuse>(() => Analyser("aya", c, autre, TypeImport.Budget, ClasseurFiche()));
    }

    [Fact]
    public void Analyser_FichierTropGros_Refuse()
    {
        var (c, e) = Preparer();
        Assert.Equal("Le fichier dépasse 20 Mo.",
            Assert.Throws<ErreurMetier>(() => Analyser("aya", c, e, TypeImport.Budget, new byte[20 * 1024 * 1024 + 1])).Message);
    }

    [Fact]
    public void Integrer_FicheValidee_Refuse()
    {
        var (c, e) = Preparer();
        using (var db = NouveauContexte("chef")) new ServiceValidation(db).Valider(c, e);
        Assert.Equal(GardeFicheValidee.Refus, Assert.Throws<ErreurMetier>(() => Integrer("aya", c, e, TypeImport.Budget, ClasseurFiche())).Message);
    }

    [Fact]
    public void Solde_MontantNegatif_DevientUneSortie()
    {
        var (c, e) = Preparer();
        Integrer("aya", c, e, TypeImport.Solde, ClasseurSolde(-500_000m), "solde.xlsx");
        using var db = NouveauContexte();
        var l = new ServiceFiche(db).Calculer(c, e).Fiche.Lignes.Single(x => x.Compte.Cle == CleCompte.Permanent("661100"));
        Assert.Equal((500_000m, 1_000_000m), (l.Sorties, l.Entrees));
    }

    [Fact]
    public void Analyser_MontantIllisible_LigneRejetee()
    {
        var (c, e) = Preparer();
        var a = Analyser("aya", c, e, TypeImport.Budget, ClasseurFiche(f => Ligne(f, 13, 661100, "Catégorie A", "1,250,000", 5, 6)));
        Assert.Equal("Montant illisible « 1,250,000 »", a.Lignes.Single(l => l.Code == "661100").Rejet);
    }

    [Fact]
    public void Analyser_PlusieursOngletsAvecComptes_Remarque()
    {
        var (c, e) = Preparer();
        var a = Analyser("aya", c, e, TypeImport.Budget, ClasseurFiche(avant: "Sorties  2027 "));
        Assert.Contains("Le classeur a 2 onglets avec des comptes : vérifiez l'onglet choisi (« OIPR_BP_2027 »).", a.Remarques);
    }
}
