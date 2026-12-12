using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Services;
using Sigemas.Noyau;

namespace Sigemas.Donnees.Tests;

public class ComptesTests : BaseDeTest
{
    [Fact]
    public void Creer_IdentifiantEnDouble_Refuse()
    {
        using var db = NouveauContexte();
        var s = new ServiceComptes(db);
        s.Creer("KONAN", "Konan Yao", Profil.ChargeEtude, "Budget2027!");
        var e = Assert.Throws<ErreurMetier>(() => s.Creer("konan", "Autre", Profil.ChargeEtude, "Budget2027!"));
        Assert.Equal("L'identifiant konan existe déjà.", e.Message);
    }

    [Fact]
    public void Connecter_BonMotDePasse_SessionAvecEpnAffectes()
    {
        using var db = NouveauContexte();
        var s = new ServiceComptes(db);
        var u = s.Creer("konan", "Konan Yao", Profil.ChargeEtude, "Budget2027!");
        s.Affecter(u.Id, "INPHB");
        s.Affecter(u.Id, "ENSEA");
        var session = s.Connecter("KONAN", "Budget2027!", "POSTE-DCB-07");
        Assert.Equal((u.Id, "konan", Profil.ChargeEtude, "POSTE-DCB-07"), (session.UtilisateurId, session.Identifiant, session.Profil, session.Poste));
        Assert.Equal(["ENSEA", "INPHB"], session.Epn.Order());
    }

    [Fact]
    public void Connecter_MauvaisMotDePasse_Refuse()
    {
        using var db = NouveauContexte();
        var s = new ServiceComptes(db);
        s.Creer("konan", "Konan Yao", Profil.ChargeEtude, "Budget2027!");
        var e = Assert.Throws<ErreurMetier>(() => s.Connecter("konan", "mauvais!!", "P"));
        Assert.Equal("Identifiant ou mot de passe incorrect.", e.Message);
        Assert.Equal("Identifiant ou mot de passe incorrect.", Assert.Throws<ErreurMetier>(() => s.Connecter("inconnu", "Budget2027!", "P")).Message);
    }

    [Fact]
    public void Connecter_CompteDesactive_Refuse()
    {
        using var db = NouveauContexte();
        var s = new ServiceComptes(db);
        var u = s.Creer("konan", "Konan Yao", Profil.ChargeEtude, "Budget2027!");
        s.Desactiver(u.Id);
        Assert.Equal("Identifiant ou mot de passe incorrect.", Assert.Throws<ErreurMetier>(() => s.Connecter("konan", "Budget2027!", "P")).Message);
    }

    [Fact]
    public void Desactiver_GardeLeCompte()
    {
        int id;
        using (var db = NouveauContexte())
        {
            var s = new ServiceComptes(db);
            id = s.Creer("konan", "Konan Yao", Profil.ChargeEtude, "Budget2027!").Id;
            s.Desactiver(id);
        }
        using var db2 = NouveauContexte();
        Assert.False(db2.Utilisateurs.Single(u => u.Id == id).Actif);
    }

    [Fact]
    public void ChangerMotDePasse_AncienNeMarchePlus()
    {
        using var db = NouveauContexte();
        var s = new ServiceComptes(db);
        var u = s.Creer("konan", "Konan Yao", Profil.ChargeEtude, "Budget2027!");
        s.ChangerMotDePasse(u.Id, "Nouveau2028!");
        Assert.Throws<ErreurMetier>(() => s.Connecter("konan", "Budget2027!", "P"));
        Assert.Equal(u.Id, s.Connecter("konan", "Nouveau2028!", "P").UtilisateurId);
    }

    [Fact]
    public void RevueDesAcces_ListeProfilsEtEpn()
    {
        using var db = NouveauContexte();
        var s = new ServiceComptes(db);
        var chef = s.Creer("traore", "Traoré Awa", Profil.ChefEquipe, "Budget2027!");
        var u = s.Creer("konan", "Konan Yao", Profil.ChargeEtude, "Budget2027!", chef.Id);
        s.Affecter(u.Id, "INPHB");
        s.Desactiver(u.Id);
        var ligne = s.RevueDesAcces().Single(l => l.Identifiant == "konan");
        Assert.Equal(("Konan Yao", Profil.ChargeEtude, false, "traore"), (ligne.NomComplet, ligne.Profil, ligne.Actif, ligne.ChefEquipe));
        Assert.Equal(["INPHB"], ligne.Epn);
    }

    [Fact]
    public void RattacherAChef_EtReactiver()
    {
        using var db = NouveauContexte();
        var s = new ServiceComptes(db);
        var chef = s.Creer("traore", "Traoré Awa", Profil.ChefEquipe, "Budget2027!");
        var u = s.Creer("konan", "Konan Yao", Profil.ChargeEtude, "Budget2027!");
        s.RattacherAChef(u.Id, chef.Id);
        s.Desactiver(u.Id);
        s.Reactiver(u.Id);
        var ligne = s.RevueDesAcces().Single(l => l.Identifiant == "konan");
        Assert.Equal(("traore", true, u.Id), (ligne.ChefEquipe, ligne.Actif, ligne.Id));
        s.RattacherAChef(u.Id, null);
        Assert.Null(s.RevueDesAcces().Single(l => l.Identifiant == "konan").ChefEquipe);
    }

    [Fact]
    public void RattacherAChef_QuiNEstPasChefDEquipe_Refuse()
    {
        using var db = NouveauContexte();
        var s = new ServiceComptes(db);
        var a = s.Creer("konan", "Konan Yao", Profil.ChargeEtude, "Budget2027!");
        var b = s.Creer("yao", "Yao Ama", Profil.ChargeEtude, "Budget2027!");
        Assert.Equal("Yao Ama n'est pas chef d'équipe.", Assert.Throws<ErreurMetier>(() => s.RattacherAChef(a.Id, b.Id)).Message);
    }
}
