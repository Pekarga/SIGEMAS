using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Securite;
using Sigemas.Donnees.Services;
using Sigemas.Noyau;

namespace Sigemas.Donnees.Tests;

public class ValidationFicheTests : BaseDeTest
{
    private const string Verrou = "La fiche de cet EPN est validée : demandez sa réouverture avant de la modifier.";

    /// <summary>Exercice 2027, INPHB avec un budget actuel de 100 millions par compte, glissement saisi et validé par aya.</summary>
    private (int ExerciceId, int EpnId, int AgentId) Preparer()
    {
        int c, e, a;
        using (var db = NouveauContexte())
        {
            c = new ServiceExercice(db).Ouvrir(2027).Id;
            e = AjouterEpn(db, c).Epn.Id;
            foreach (var compte in db.Comptes.AsNoTracking().ToList())
                db.LignesBudget.Add(new LigneBudgetSaisie { ExerciceId = c, EpnId = e, Code = compte.Code, Population = compte.Population, Actuel = 100_000_000m });
            db.SaveChanges();
            a = AgentDe(e);
        }
        Saisir("aya", c, e, a, MouvementsTests.Glissement);
        return (c, e, a);
    }

    private static int Saisir(SigemasContext db, int c, int e, int a, Mouvement m, bool valider = true)
    {
        var s = new ServiceMouvements(db);
        var id = s.Ajouter(c, e, a, m).Id;
        if (!valider) return id;
        s.JoindrePiece(id, "arrete.pdf", [1]);
        s.Valider(id);
        return id;
    }

    private int Saisir(string qui, int c, int e, int a, Mouvement m, bool valider = true)
    {
        using var db = NouveauContexte(qui);
        return Saisir(db, c, e, a, m, valider);
    }

    private VersionFiche Valider(int c, int e, string qui = "chef")
    {
        using var db = NouveauContexte(qui);
        return new ServiceValidation(db).Valider(c, e);
    }

    [Fact]
    public void Valider_FicheSaine_Version1()
    {
        var (c, e, _) = Preparer();
        var v = Valider(c, e);
        Assert.Equal((1, StatutFiche.Validee), (v.Numero, v.Statut));
        Assert.Contains("233.456", v.ParametresJson);
        Assert.Contains("661100", v.FicheJson);
        using var db = NouveauContexte();
        Assert.Equal(db.Utilisateurs.Single(u => u.Identifiant == "chef").Id, v.ValideePar);
        Assert.Single(db.Journal, j => j.Action == ActionJournal.Validation && j.CodeEpn == "INPHB");
    }

    [Fact]
    public void Valider_ParLeSaisisseur_Refuse()
    {
        var (c, e, a) = Preparer();
        Saisir("chef", c, e, a, MouvementsTests.Glissement with { DateEffet = new(2026, 9, 1) });
        Assert.Equal("Vous avez saisi des mouvements de cet EPN : la validation revient à une autre personne.",
            Assert.Throws<ErreurMetier>(() => Valider(c, e)).Message);
    }

    [Fact]
    public void Valider_SaisieAnnuleeDuValideur_Autorise()
    {
        var (c, e, a) = Preparer();
        using (var db = NouveauContexte("chef"))
            new ServiceMouvements(db).Annuler(Saisir(db, c, e, a, MouvementsTests.Glissement with { DateEffet = new(2026, 9, 1) }), "erreur");
        Assert.Equal(1, Valider(c, e).Numero);
    }

    [Fact]
    public void Valider_AvecBrouillon_Refuse()
    {
        var (c, e, a) = Preparer();
        Saisir("aya", c, e, a, MouvementsTests.Glissement with { DateEffet = new(2026, 9, 1) }, valider: false);
        Assert.Contains("sans pièce justificative", Assert.Throws<ErreurMetier>(() => Valider(c, e)).Message);
    }

    [Fact]
    public void Valider_AlerteSansCommentaire_Refuse_PuisOkApresCommentaire()
    {
        var (c, e, a) = Preparer();
        // CI-04 : entrée après la retraite de l'agent.
        Saisir("aya", c, e, a, new SituationAgent(TypeMouvement.Retraite, Sens.Sortie, new(2026, 3, 1), Categorie.A, new Bulletin(300_000m, 30_000m, 400_000m), []));
        int id;
        using (var db = NouveauContexte()) id = db.Mouvements.Single(m => m.Type == TypeMouvement.GlissementCategoriel).Id; // glissement du 01/07/2026
        var ex = Assert.Throws<ErreurMetier>(() => Valider(c, e));
        Assert.Contains("CI-04", ex.Message);
        using (var db = NouveauContexte("aya"))
        {
            Assert.Throws<ErreurMetier>(() => new ServiceValidation(db).Commenter(c, e, "CI-04", $"M:{id}", " "));
            new ServiceValidation(db).Commenter(c, e, "CI-04", $"M:{id}", "Rappel dû avant le départ : arrêté vérifié.");
        }
        Assert.Equal(StatutFiche.Validee, Valider(c, e).Statut);
    }

    [Fact]
    public void Valider_ChargeEtude_Refuse()
    {
        var (c, e, _) = Preparer();
        Assert.Throws<AccesRefuse>(() => Valider(c, e, "aya"));
    }

    [Fact]
    public void Valider_DejaValidee_Refuse()
    {
        var (c, e, _) = Preparer();
        Valider(c, e);
        Assert.Equal("La fiche de cet EPN est déjà validée.", Assert.Throws<ErreurMetier>(() => Valider(c, e)).Message);
    }

    [Fact]
    public void FicheValidee_AjoutMouvement_Refuse()
    {
        var (c, e, a) = Preparer();
        Valider(c, e);
        Assert.Equal(Verrou, Assert.Throws<ErreurMetier>(() => Saisir("aya", c, e, a, MouvementsTests.Glissement with { DateEffet = new(2026, 9, 1) }, valider: false)).Message);
    }

    [Fact]
    public void FicheValidee_ModificationBudget_Refuse()
    {
        var (c, e, _) = Preparer();
        Valider(c, e);
        using var db = NouveauContexte("aya");
        db.LignesBudget.First(l => l.EpnId == e).Ajustement = 10m;
        Assert.Equal(Verrou, Assert.Throws<ErreurMetier>(() => db.SaveChanges()).Message);
    }

    [Fact]
    public void FicheValidee_RemplacementPiece_Refuse()
    {
        var (c, e, _) = Preparer();
        Valider(c, e);
        using var db = NouveauContexte("aya");
        var id = db.Mouvements.Single().Id;
        Assert.Equal(Verrou, Assert.Throws<ErreurMetier>(() => new ServiceMouvements(db).JoindrePiece(id, "autre.pdf", [2])).Message);
    }

    [Fact]
    public void Rouvrir_SansMotif_Refuse()
    {
        var (c, e, _) = Preparer();
        Valider(c, e);
        using var db = NouveauContexte("chef");
        Assert.Equal("Le motif de réouverture est obligatoire.", Assert.Throws<ErreurMetier>(() => new ServiceValidation(db).Rouvrir(c, e, "")).Message);
    }

    [Fact]
    public void Rouvrir_ChargeEtude_Refuse()
    {
        var (c, e, _) = Preparer();
        Valider(c, e);
        using var db = NouveauContexte("aya");
        Assert.Throws<AccesRefuse>(() => new ServiceValidation(db).Rouvrir(c, e, "correction"));
    }

    [Fact]
    public void Rouvrir_PuisRevalider_Version2()
    {
        var (c, e, a) = Preparer();
        Valider(c, e);
        using (var db = NouveauContexte("chef")) new ServiceValidation(db).Rouvrir(c, e, "Arrêté complémentaire reçu");
        Saisir("aya", c, e, a, MouvementsTests.Glissement with { DateEffet = new(2026, 9, 1) });
        var v2 = Valider(c, e);
        Assert.Equal((2, StatutFiche.Validee), (v2.Numero, v2.Statut));
        using var db2 = NouveauContexte();
        var v1 = db2.Set<VersionFiche>().Single(v => v.Numero == 1);
        Assert.Equal((StatutFiche.Rouverte, "Arrêté complémentaire reçu"), (v1.Statut, v1.MotifReouverture));
        Assert.Single(db2.Journal, j => j.Action == ActionJournal.Reouverture);
        Assert.Equal(2, new ServiceValidation(db2).DerniereVersion(c, e)!.Numero);
    }

    [Fact]
    public void ModificationParametres_FichesValideesARevoir()
    {
        var (c, e, _) = Preparer();
        Valider(c, e);
        using var db = NouveauContexte();
        var service = new ServiceExercice(db);
        var nouveaux = db.Exercices.AsNoTracking().Single(x => x.Id == c).Parametres with { PointIndice = 240m };
        Assert.Equal(["INPHB"], service.ModifierParametres(c, nouveaux));
        using var db2 = NouveauContexte();
        var v1 = new ServiceValidation(db2).DerniereVersion(c, e)!;
        Assert.Equal(StatutFiche.ARevoir, v1.Statut);
        Assert.Contains("233.456", v1.ParametresJson);
        Assert.Equal(240m, db2.Exercices.Single(x => x.Id == c).Parametres.PointIndice);
    }

    [Fact]
    public void ModificationParametres_ChargeEtudeSurSonPoste_Autorise()
    {
        var (c, _, _) = Preparer();
        using var db = NouveauContexte("aya");
        new ServiceExercice(db).ModifierParametres(c, ParametresExercice.Initiaux(2027) with { MoisReference = 5 });
        Assert.Equal(5, db.Exercices.Single(x => x.Id == c).Parametres.MoisReference);
    }
}
