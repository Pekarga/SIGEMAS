using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees.Echanges;
using Sigemas.Donnees.Entites;
using Sigemas.Presentation.ViewModels;

namespace Sigemas.Presentation.Tests;

public class MessagerieTests : BaseEcran
{
    private FicheViewModel Fiche(string qui = "aya") => new(Fabrique(qui), Dialogues, ExerciceId, Inphb);

    private string Brouillon() => File.ReadAllText(Assert.Single(Dialogues.Ouverts));

    [Fact]
    public void EnvoyerAuChef_DemandeLAdresseUneFois_PuisOuvreLeBrouillon()
    {
        var vm = Fiche();
        Dialogues.Textes.Enqueue("awa.traore@dcb.ci");
        vm.EnvoyerAuChefCommand.Execute(null);
        Assert.Null(vm.Erreur);
        Assert.Equal("Adresse de messagerie de votre chef d'équipe :", Assert.Single(Dialogues.Questions));
        var eml = Brouillon();
        Assert.EndsWith(".eml", Dialogues.Ouverts[0]);
        Assert.Contains("To: awa.traore@dcb.ci", eml);
        Assert.Contains("filename=\"Paquet_INPHB_2027_", eml);
        Assert.Equal("Message préparé pour awa.traore@dcb.ci : vérifiez-le dans votre messagerie puis cliquez sur Envoyer.", vm.Information);

        Dialogues.Ouverts.Clear();
        vm.EnvoyerAuChefCommand.Execute(null);
        Assert.Single(Dialogues.Questions); // adresse gardée
        Assert.Single(Dialogues.Ouverts);
    }

    [Fact]
    public void EnvoyerAuChef_AdresseAnnulee_RienNestOuvert()
    {
        var vm = Fiche();
        vm.EnvoyerAuChefCommand.Execute(null);
        Assert.Empty(Dialogues.Ouverts);
        Assert.Null(vm.Information);
    }

    private AccueilViewModel Accueil(string qui)
    {
        var vm = new AccueilViewModel(Fabrique(qui), Dialogues);
        vm.EpnChoisi = vm.Epns.Single(e => e.Code == "INPHB");
        return vm;
    }

    private void Reouvrir(string motif)
    {
        using var db = Fabrique("chef").Ouvrir();
        db.VersionsFiche.Add(new VersionFiche { ExerciceId = ExerciceId, EpnId = Inphb, Numero = 1, Statut = StatutFiche.Rouverte,
            ValideePar = db.Utilisateurs.Single(u => u.Identifiant == "chef").Id, ValideeLe = new(2026, 12, 14), ParametresJson = "{}", FicheJson = "[]", MotifReouverture = motif });
        db.SaveChanges();
    }

    [Fact]
    public void Chef_EnvoyerRetour_BrouillonPourLeCharge()
    {
        Reouvrir("Arrêté manquant");
        var vm = Accueil("chef");
        Dialogues.Textes.Enqueue("aya.kouassi@dcb.ci");
        vm.EnvoyerRetourCommand.Execute(null);
        Assert.Null(vm.Erreur);
        Assert.Equal("Adresse de messagerie de aya :", Assert.Single(Dialogues.Questions));
        var eml = Brouillon();
        Assert.Contains("To: aya.kouassi@dcb.ci", eml);
        Assert.Contains("filename=\"Retour_aya_2027_", eml);
        using var db = Fabrique("chef").Ouvrir();
        Assert.Equal("aya.kouassi@dcb.ci", db.Utilisateurs.AsNoTracking().Single(u => u.Identifiant == "aya").Courriel);
    }

    [Fact]
    public void Charge_FichierRecu_RetourIntegre_DecisionSurLaFiche()
    {
        Reouvrir("Arrêté manquant");
        byte[] retour;
        using (var db = Fabrique("chef").Ouvrir()) retour = new ServiceRetours(db).Exporter(ExerciceId, "INPHB").Contenu;
        var chemin = Path.Combine(Path.GetTempPath(), $"Retour_{Guid.NewGuid():N}.sgr");
        File.WriteAllBytes(chemin, retour);

        var vm = new AccueilViewModel(Fabrique("aya"), Dialogues);
        vm.OuvrirFichierRecu(chemin);
        Assert.Null(vm.Erreur);
        Assert.Equal("Retour du chef d'équipe chef intégré : 1 décision(s), 1 EPN.", vm.Information);
        Assert.Equal("Décision du chef d'équipe : fiche à revoir (version 1 du 14/12/2026, chef). Motif : Arrêté manquant", Fiche().DecisionChef);
    }

    [Fact]
    public void FichierRecu_ExtensionInconnue_Erreur()
    {
        var vm = new AccueilViewModel(Fabrique("aya"), Dialogues);
        vm.OuvrirFichierRecu("C:/x/note.txt");
        Assert.Equal("SIGEMAS n'ouvre que les paquets (.sgp) et les retours du chef d'équipe (.sgr).", vm.Erreur);
    }

    [Fact]
    public void Principal_FichierRecu_IntegreApresLaConnexion()
    {
        Reouvrir("Arrêté manquant");
        byte[] retour;
        using (var db = Fabrique("chef").Ouvrir()) retour = new ServiceRetours(db).Exporter(ExerciceId, "INPHB").Contenu;
        var chemin = Path.Combine(Path.GetTempPath(), $"Retour_{Guid.NewGuid():N}.sgr");
        File.WriteAllBytes(chemin, retour);

        var p = new PrincipalViewModel(Fabrique(), Dialogues, chemin);
        var connexion = Assert.IsType<ConnexionViewModel>(p.Courant);
        (connexion.Identifiant, connexion.MotDePasse) = ("aya", Mdp);
        connexion.ConnecterCommand.Execute(null);
        var accueil = Assert.IsType<AccueilViewModel>(p.Courant);
        Assert.StartsWith("Retour du chef d'équipe chef intégré", accueil.Information);
    }
}
