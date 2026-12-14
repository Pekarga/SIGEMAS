using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Services;
using Sigemas.Noyau;
using Sigemas.Presentation.ViewModels;

namespace Sigemas.Presentation.Tests;

public class FicheViewModelTests : BaseEcran
{
    /// <summary>Budget actuel de 100 millions par compte et un glissement validé par aya.</summary>
    private void Saisie(bool avecAlerte = false)
    {
        var admin = Fabrique("admin");
        using (var db = admin.Ouvrir())
        {
            foreach (var c in db.Comptes.AsNoTracking().ToList())
                db.LignesBudget.Add(new LigneBudgetSaisie { ExerciceId = ExerciceId, EpnId = Inphb, Code = c.Code, Population = c.Population, Actuel = 100_000_000m });
            db.SaveChanges();
        }
        using var a = Fabrique("aya").Ouvrir();
        var s = new ServiceMouvements(a);
        var id = s.Ajouter(ExerciceId, Inphb, AgentInphb, new ChangementIndice(TypeMouvement.GlissementCategoriel, Sens.Entree,
            new(2026, 7, 1), Categorie.B, 1050, 1100, new Bulletin(300_000m, 30_000m, 400_000m))).Id;
        s.JoindrePiece(id, "arrete.pdf", [1]);
        s.Valider(id);
        if (!avecAlerte) return;
        // CI-04 : le glissement du 01/07/2026 suit la retraite de l'agent.
        var r = s.Ajouter(ExerciceId, Inphb, AgentInphb, new SituationAgent(TypeMouvement.Retraite, Sens.Sortie, new(2026, 3, 1), Categorie.B,
            new Bulletin(300_000m, 30_000m, 400_000m), [])).Id;
        s.JoindrePiece(r, "certificat.pdf", [1]);
        s.Valider(r);
    }

    private FicheViewModel Vm(string qui = "chef") => new(Fabrique(qui), Dialogues, ExerciceId, Inphb);

    [Fact]
    public void PartirDuProjetEpn_LeProjetRetenuEgaleLaDemande()
    {
        Saisie();
        var vm = Vm("aya");
        vm.LigneChoisie = vm.Lignes.First(l => l.Compte.Cle.Code == "661100");
        vm.BudgetActuel = "100000000";
        vm.BudgetDemande = "130000000";
        vm.EnregistrerBudgetCommand.Execute(null);
        Assert.Null(vm.Erreur);
        var avant = vm.Lignes.First(l => l.Compte.Cle.Code == "661100");
        Assert.Equal(avant.Projet - 130_000_000m, avant.Ecart);
        Assert.NotEqual(0m, avant.Ecart);
        vm.PartirDuProjetEpnCommand.Execute(null);
        Assert.Null(vm.Erreur);
        Assert.Contains("projet de l'EPN", Dialogues.DerniereQuestion);
        var ligne = vm.Lignes.First(l => l.Compte.Cle.Code == "661100");
        Assert.Equal((130_000_000m, 0m), (ligne.Projet, ligne.Ecart));
        Assert.Equal("Projet de l'EPN repris sur 1 compte(s).", vm.Information);
    }

    [Fact]
    public void PartirDuProjetEpn_Annule_RienNeChange()
    {
        Saisie();
        var vm = Vm("aya");
        vm.LigneChoisie = vm.Lignes.First(l => l.Compte.Cle.Code == "661100");
        vm.BudgetActuel = "100000000";
        vm.BudgetDemande = "130000000";
        vm.EnregistrerBudgetCommand.Execute(null);
        var avant = vm.Total!.Projet;
        Dialogues.Reponse = false;
        vm.PartirDuProjetEpnCommand.Execute(null);
        Assert.Equal(avant, vm.Total!.Projet);
        Assert.Null(vm.Information);
    }

    [Fact]
    public void Charger_LignesEtTotal()
    {
        Saisie();
        var vm = Vm();
        Assert.Equal(60, vm.Lignes.Count);
        Assert.Equal(6_000_000_000m + vm.Total!.Entrees, vm.Total.Projet);
        Assert.Equal("Non validée", vm.StatutFiche);
        Assert.Empty(vm.Alertes);
    }

    [Fact]
    public void Commenter_PuisValider_StatutValidee()
    {
        Saisie(avecAlerte: true);
        var vm = Vm();
        var alerte = Assert.Single(vm.Alertes);
        Assert.Equal("CI-04", alerte.Anomalie.Code);
        vm.AlerteChoisie = alerte;
        Dialogues.Textes.Enqueue("Bulletin vérifié.");
        vm.CommenterCommand.Execute(null);
        Assert.Equal("Bulletin vérifié.", vm.Alertes.Single().Commentaire);
        vm.ValiderCommand.Execute(null);
        Assert.Null(vm.Erreur);
        Assert.Equal("Validée (version 1)", vm.StatutFiche);
    }

    [Fact]
    public void Valider_AlerteNonCommentee_ErreurListeLesCauses()
    {
        Saisie(avecAlerte: true);
        var vm = Vm();
        vm.ValiderCommand.Execute(null);
        Assert.StartsWith("Validation impossible :", vm.Erreur);
        Assert.Contains("CI-04", vm.Erreur);
    }

    [Fact]
    public void Rouvrir_ChefEquipe_StatutRouverte()
    {
        Saisie();
        var vm = Vm();
        vm.ValiderCommand.Execute(null);
        Dialogues.Textes.Enqueue("Arrêté complémentaire");
        vm.RouvrirCommand.Execute(null);
        Assert.Equal("Rouverte", vm.StatutFiche);
    }

    [Fact]
    public void PeutValider_ChargeEtude_Faux()
    {
        Saisie();
        Assert.False(Vm("aya").PeutValider);
        Assert.True(Vm().PeutValider);
    }

    [Fact]
    public void Commenter_SansAlerteChoisie_Erreur()
    {
        Saisie();
        var vm = Vm("aya");
        vm.CommenterCommand.Execute(null);
        Assert.Equal("Choisissez d'abord une alerte.", vm.Erreur);
    }
}

public class OngletFicheTests : BaseEcran
{
    [Fact]
    public void OngletFiche_RecalculeApresUneSaisie()
    {
        var accueil = new AccueilViewModel(Fabrique("aya"), Dialogues);
        EspaceEpnViewModel? espace = null;
        accueil.EpnOuvert += (c, e) => espace = new EspaceEpnViewModel(Fabrique("aya"), Dialogues, c, e, () => { });
        accueil.OuvrirEpnCommand.Execute(null);
        Assert.Equal(0m, espace!.Fiche.Total!.Entrees);
        var f = espace.Mouvements.Formulaire;
        (f.Type, f.DateEffet, f.CodeCompte, f.Montant) = (TypeMouvement.Arrieres, new DateTime(2027, 1, 1), "669900", "5000");
        espace.Mouvements.EnregistrerCommand.Execute(null);
        Dialogues.Fichier = Path.GetTempFileName();
        File.WriteAllBytes(Dialogues.Fichier, [1]);
        espace.Mouvements.JoindrePieceCommand.Execute(null);
        espace.Mouvements.ValiderMouvementCommand.Execute(null);
        espace.Onglet = 2;
        Assert.Equal(5000m, espace.Fiche.Total!.Entrees);
    }
}
