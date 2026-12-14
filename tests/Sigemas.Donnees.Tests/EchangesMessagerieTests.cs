using System.IO.Compression;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees.Echanges;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Services;
using Sigemas.Noyau;

namespace Sigemas.Donnees.Tests;

public class CourrielsTests : BaseDeTest
{
    private int Id(string identifiant)
    {
        using var db = ContexteSansSession();
        return db.Utilisateurs.Single(u => u.Identifiant == identifiant).Id;
    }

    [Fact]
    public void ChargeEtude_SesAdresses()
    {
        using (var db = NouveauContexte("aya"))
        {
            new ServiceComptes(db).DefinirCourriel(Id("aya"), " aya.kouassi@dcb.ci ");
            new ServiceComptes(db).DefinirCourrielChef("awa.traore@dcb.ci");
        }
        using var lecture = ContexteSansSession();
        var u = lecture.Utilisateurs.Single(x => x.Identifiant == "aya");
        Assert.Equal(("aya.kouassi@dcb.ci", "awa.traore@dcb.ci"), (u.Courriel, u.CourrielChef));
    }

    [Fact]
    public void ChefEquipe_AdresseDUnCompte_ChargeEtude_PasCelleDesAutres()
    {
        using (var db = NouveauContexte("chef")) new ServiceComptes(db).DefinirCourriel(Id("aya"), "aya@dcb.ci");
        using var aya = NouveauContexte("aya");
        Assert.Throws<Sigemas.Donnees.Securite.AccesRefuse>(() => new ServiceComptes(aya).DefinirCourriel(Id("chef"), "x@dcb.ci"));
    }

    [Fact]
    public void AdresseInvalide_Refusee()
    {
        using var db = NouveauContexte("aya");
        Assert.Equal("Adresse de messagerie invalide : « aya ».",
            Assert.Throws<ErreurMetier>(() => new ServiceComptes(db).DefinirCourrielChef("aya")).Message);
    }
}

public class BrouillonMailTests
{
    [Fact]
    public void Creer_BrouillonAvecPieceJointe()
    {
        byte[] piece = [1, 2, 3, 250];
        var eml = Encoding.UTF8.GetString(BrouillonMail.Creer("chef@dcb.ci", "SIGEMAS · paquet INPHB 2027", "Bonjour,\nCi-joint le paquet.", "Paquet_INPHB_2027.sgp", piece));
        Assert.Contains("X-Unsent: 1\r\n", eml);
        Assert.Contains("To: chef@dcb.ci\r\n", eml);
        Assert.Contains("Subject: =?utf-8?B?" + Convert.ToBase64String(Encoding.UTF8.GetBytes("SIGEMAS · paquet INPHB 2027")) + "?=\r\n", eml);
        Assert.Contains("filename=\"Paquet_INPHB_2027.sgp\"", eml);
        Assert.Contains("\r\n" + Convert.ToBase64String(piece) + "\r\n", eml);
        Assert.Contains(Convert.ToBase64String(Encoding.UTF8.GetBytes("Bonjour,\r\nCi-joint le paquet.")), eml.Replace("\r\n", "", StringComparison.Ordinal));
    }

    [Fact]
    public void Creer_SansDestinataire_PasDeLigneTo()
        => Assert.DoesNotContain("To:", Encoding.UTF8.GetString(BrouillonMail.Creer(null, "Objet", "Corps", "a.sgr", [1])));
}

public class ServiceRetoursTests : BaseDeTest
{
    /// <summary>Poste du chef : INPHB (à revoir) et ENSEA (validée) affectés à aya, membre de son équipe ; cadrage saisi.</summary>
    private int PreparerPosteChef()
    {
        using var db = NouveauContexte("chef");
        var c = new ServiceExercice(db).Ouvrir(2027).Id;
        var inphb = AjouterEpn(db, c).Epn.Id;
        var ensea = AjouterEpn(db, c, "ENSEA").Epn.Id;
        db.Affectations.Add(new Affectation { UtilisateurId = db.Utilisateurs.Single(u => u.Identifiant == "aya").Id, CodeEpn = "ENSEA" });
        var chef = db.Utilisateurs.Single(u => u.Identifiant == "chef").Id;
        db.VersionsFiche.Add(new VersionFiche { ExerciceId = c, EpnId = inphb, Numero = 1, Statut = StatutFiche.Rouverte, ValideePar = chef, ValideeLe = new(2026, 12, 14),
            ParametresJson = "{}", FicheJson = "[]", MotifReouverture = "Arrêté de recrutement manquant" });
        db.VersionsFiche.Add(new VersionFiche { ExerciceId = c, EpnId = ensea, Numero = 2, Statut = StatutFiche.Validee, ValideePar = chef, ValideeLe = new(2026, 12, 14),
            ParametresJson = "{}", FicheJson = "[]" });
        db.SaveChanges();
        new ServiceSyntheses(db).EnregistrerCadrage(c, 1_000m, 100m, 10m, 1m, -5m);
        return c;
    }

    private byte[] Exporter(int c, string codeEpn = "INPHB", string qui = "chef")
    {
        using var db = NouveauContexte(qui);
        return new ServiceRetours(db).Exporter(c, codeEpn).Contenu;
    }

    [Fact]
    public void AllerRetour_DecisionsCadrageEtEpnAffectesSurLePosteDuCharge()
    {
        var c = PreparerPosteChef();
        ResumeRetour export;
        byte[] retour;
        using (var db = NouveauContexte("chef")) (retour, export) = new ServiceRetours(db).Exporter(c, "INPHB");
        Assert.Equal(("aya", 2, 2, 64), (export.Destinataire, export.Decisions, export.Epn, export.Empreinte.Length));

        using var poste = new AutrePoste();
        var c2 = poste.OuvrirExercice(2027);
        using (var db = poste.Contexte("aya"))
        {
            AjouterEpn(db, c2); // INPHB existe déjà chez aya ; ENSEA lui est inconnue
            var r = new ServiceRetours(db).Importer(retour);
            Assert.Equal(("chef", 2), (r.Emetteur, r.Decisions));
        }
        using var lecture = poste.Contexte("aya");
        var ensea = lecture.Epns.Single(e => e.ExerciceId == c2 && e.Code == "ENSEA");
        Assert.Equal("Institut ENSEA", ensea.Nom);
        var aya = lecture.Utilisateurs.Single(u => u.Identifiant == "aya").Id;
        Assert.True(lecture.Affectations.Any(a => a.UtilisateurId == aya && a.CodeEpn == "ENSEA"));
        var decisions = lecture.DecisionsChef.AsNoTracking().OrderBy(d => d.CodeEpn).ToList();
        Assert.Equal([("ENSEA", StatutFiche.Validee, 2, (string?)null), ("INPHB", StatutFiche.Rouverte, 1, "Arrêté de recrutement manquant")],
            decisions.Select(d => (d.CodeEpn, d.Statut, d.NumeroVersion, d.Motif)));
        Assert.Equal("chef", decisions[0].Par);
        Assert.Equal(1_106m, lecture.Cadrages.Single(k => k.ExerciceId == c2).NouveauCadrage);
        Assert.Contains(lecture.Journal.AsNoTracking().ToList(), j => j.Action == ActionJournal.Import && j.TypeObjet == "Retour");

        // Un second retour remplace la décision au lieu de l'ajouter.
        using (var db = poste.Contexte("aya")) new ServiceRetours(db).Importer(retour);
        using var relecture = poste.Contexte("aya");
        Assert.Equal(2, relecture.DecisionsChef.Count());
    }

    [Fact]
    public void Exporter_ChargeEtude_Refuse()
    {
        var c = PreparerPosteChef();
        Assert.Throws<Sigemas.Donnees.Securite.AccesRefuse>(() => Exporter(c, qui: "aya"));
    }

    [Fact]
    public void Exporter_EpnSansChargeDeLEquipe_Erreur()
    {
        var c = PreparerPosteChef();
        using (var db = NouveauContexte("chef")) AjouterEpn(db, c, "ENS");
        Assert.Equal("Aucun chargé d'étude de votre équipe n'a l'EPN ENS : affectez-le dans « Comptes et affectations ».",
            Assert.Throws<ErreurMetier>(() => Exporter(c, "ENS")).Message);
    }

    [Fact]
    public void Importer_AutreDestinataire_Refuse()
    {
        var c = PreparerPosteChef();
        var retour = Exporter(c);
        using var poste = new AutrePoste();
        poste.OuvrirExercice(2027);
        using var db = poste.Contexte("chef");
        Assert.Equal("Ce retour est destiné à aya : connectez-vous avec ce compte pour l'intégrer.",
            Assert.Throws<ErreurMetier>(() => new ServiceRetours(db).Importer(retour)).Message);
    }

    [Fact]
    public void Importer_ExerciceAbsent_Erreur()
    {
        var c = PreparerPosteChef();
        var retour = Exporter(c);
        using var poste = new AutrePoste();
        using var db = poste.Contexte("aya");
        Assert.Equal("L'exercice 2027 n'existe pas sur ce poste : ouvrez-le avant d'intégrer ce retour.",
            Assert.Throws<ErreurMetier>(() => new ServiceRetours(db).Importer(retour)).Message);
    }

    [Fact]
    public void Importer_FichierAltere_Refuse()
    {
        var c = PreparerPosteChef();
        var retour = Exporter(c);
        var flux = new MemoryStream();
        flux.Write(retour);
        using (var zip = new ZipArchive(flux, ZipArchiveMode.Update, true))
        {
            var entree = zip.GetEntry("retour.json")!;
            string json;
            using (var lu = new StreamReader(entree.Open())) json = lu.ReadToEnd();
            entree.Delete();
            using var w = new StreamWriter(zip.CreateEntry("retour.json").Open());
            w.Write(json.Replace("manquant", "fourni", StringComparison.Ordinal));
        }
        using var poste = new AutrePoste();
        poste.OuvrirExercice(2027);
        using var db = poste.Contexte("aya");
        Assert.StartsWith("Retour altéré ou incomplet",
            Assert.Throws<ErreurMetier>(() => new ServiceRetours(db).Importer(flux.ToArray())).Message);
    }
}
