using System.IO.Compression;
using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees.Echanges;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Securite;
using Sigemas.Donnees.Services;
using Sigemas.Noyau;

namespace Sigemas.Donnees.Tests;

/// <summary>Un second poste, avec sa propre base locale.</summary>
public sealed class AutrePoste : BaseDeTest
{
    public SigemasContext Contexte(string identifiant = "admin") => NouveauContexte(identifiant);

    public int OuvrirExercice(int n1)
    {
        using var db = NouveauContexte();
        return new ServiceExercice(db).Ouvrir(n1).Id;
    }
}

public class ServicePaquetsTests : BaseDeTest
{
    private (int C, int E) Preparer()
    {
        using var db = NouveauContexte();
        var c = new ServiceExercice(db).Ouvrir(2027).Id;
        var e = AjouterEpn(db, c).Epn.Id;
        new ServiceBudget(db).EnregistrerLigne(c, e, CleCompte.Permanent("661100"), 900m, 1_000_000m, 400m, 0m, 0m, null);
        new ServiceBudget(db).EnregistrerHistorique(c, e, [(2025, 10m, 4m)]);
        new ServiceBudget(db).EnregistrerComplement(c, e, "Évènements", "Commentaire", "Repris");
        new ServiceInteressement(db).DefinirTaux(c, e, 0.12m);
        using var aya = NouveauContexte("aya");
        var s = new ServiceMouvements(aya);
        var m = s.Ajouter(c, e, AgentDe(e), MouvementsTests.Glissement);
        s.JoindrePiece(m.Id, "arrete.pdf", [1, 2, 3]);
        s.Valider(m.Id);
        s.Ajouter(c, e, AgentDe(e), MouvementsTests.Glissement with { DateEffet = new(2027, 3, 1) });
        return (c, e);
    }

    private byte[] Exporter(int c, int e)
    {
        using var db = NouveauContexte("aya");
        return new ServicePaquets(db).Exporter(c, e).Contenu;
    }

    [Fact]
    public void AllerRetour_FicheIdentiqueSurLAutrePoste()
    {
        var (c, e) = Preparer();
        decimal projet;
        using (var db = NouveauContexte()) projet = new ServiceFiche(db).Calculer(c, e).Fiche.TotalGeneral.Projet;
        var paquet = Exporter(c, e);

        using var poste = new AutrePoste();
        var c2 = poste.OuvrirExercice(2027);
        using (var db = poste.Contexte())
        {
            db.Utilisateurs.Single(u => u.Identifiant == "aya").Identifiant = "awa"; // aya n'a pas de compte sur ce poste
            db.SaveChanges();
        }
        ResumePaquet resume;
        using (var db = poste.Contexte()) resume = new ServicePaquets(db).Importer(paquet);
        Assert.Equal(("INPHB", 2027, "aya", 1, 2), (resume.CodeEpn, resume.ExerciceN1, resume.Emetteur, resume.Agents, resume.Mouvements));

        using var db2 = poste.Contexte();
        var e2 = db2.Epns.Single(x => x.Code == "INPHB" && x.ExerciceId == c2).Id;
        Assert.Equal(projet, new ServiceFiche(db2).Calculer(c2, e2).Fiche.TotalGeneral.Projet);
        Assert.Equal([1, 2, 3], db2.Pieces.Single().Contenu);
        Assert.Equal("Repris", db2.ComplementsFiche.Single().PriseEnCompte);
        Assert.Equal(0.12m, db2.Epns.Single(x => x.Id == e2).TauxInteressement);
        Assert.Equal(1, db2.ExecutionsAnterieures.Count());
        var auteur = db2.Utilisateurs.Single(u => u.Id == db2.Mouvements.First().CreePar);
        Assert.Equal(("aya", false), (auteur.Identifiant, auteur.Actif)); // compte inconnu du poste : créé désactivé
        var import = db2.Journal.AsNoTracking().Where(j => j.Action == ActionJournal.Import && j.TypeObjet == "Paquet").ToList().Single();
        Assert.Contains(resume.Empreinte, import.NouvelleValeur);
        Assert.Equal(1, db2.FichiersImportes.Count(f => f.Type == TypeImport.Paquet));
    }

    [Fact]
    public void Lire_ResumeSansRienEcrire()
    {
        var (c, e) = Preparer();
        var paquet = Exporter(c, e);
        using var db = NouveauContexte();
        var r = new ServicePaquets(db).Lire(paquet);
        Assert.Equal(("INPHB", "INPHB", 64), (r.CodeEpn, r.Sigle, r.Empreinte.Length));
    }

    [Fact]
    public void Importer_PaquetAltere_Refuse()
    {
        var (c, e) = Preparer();
        var paquet = Exporter(c, e);
        var altere = Modifier(paquet, json => json.Replace("1000000", "9000000"));

        using var poste = new AutrePoste();
        poste.OuvrirExercice(2027);
        using var db = poste.Contexte();
        var ex = Assert.Throws<ErreurMetier>(() => new ServicePaquets(db).Importer(altere));
        Assert.Contains("empreinte", ex.Message);
        Assert.Empty(db.Epns.AsNoTracking());
    }

    [Fact]
    public void Importer_FichierQuiNEstPasUnPaquet_Refuse()
    {
        using var db = NouveauContexte();
        Assert.Throws<ErreurMetier>(() => new ServicePaquets(db).Lire([1, 2, 3, 4]));
    }

    [Fact]
    public void Importer_DeuxFois_PasDeDoublon()
    {
        var (c, e) = Preparer();
        var paquet = Exporter(c, e);
        using var poste = new AutrePoste();
        poste.OuvrirExercice(2027);
        using (var db = poste.Contexte()) new ServicePaquets(db).Importer(paquet);
        using (var db = poste.Contexte()) new ServicePaquets(db).Importer(paquet);

        using var db2 = poste.Contexte();
        Assert.Equal((1, 1, 2, 1, 1), (db2.Epns.Count(), db2.Agents.Count(), db2.Mouvements.Count(), db2.Pieces.Count(), db2.LignesBudget.Count()));
    }

    [Fact]
    public void Importer_SurLeMemePoste_RemplaceLesDonnees()
    {
        var (c, e) = Preparer();
        var paquet = Exporter(c, e);
        using (var db = NouveauContexte()) new ServiceBudget(db).EnregistrerLigne(c, e, CleCompte.Permanent("661200"), 0m, 5m, 0m, 0m, 0m, null);
        using (var db = NouveauContexte()) new ServicePaquets(db).Importer(paquet);
        using var db2 = NouveauContexte();
        Assert.Equal(["661100"], db2.LignesBudget.Select(l => l.Code));
    }

    [Fact]
    public void Importer_FicheValideeSurCePoste_Refuse()
    {
        var (c, e) = Preparer();
        var paquet = Exporter(c, e);
        using (var db = NouveauContexte())
        {
            db.VersionsFiche.Add(new VersionFiche { ExerciceId = c, EpnId = e, Numero = 1, Statut = StatutFiche.Validee, ValideePar = 1, ParametresJson = "{}", FicheJson = "[]" });
            db.SaveChanges();
        }
        using var db2 = NouveauContexte();
        var ex = Assert.Throws<ErreurMetier>(() => new ServicePaquets(db2).Importer(paquet));
        Assert.Contains("validée", ex.Message);
        Assert.Equal(2, db2.Mouvements.AsNoTracking().Count());
    }

    [Fact]
    public void Importer_ExerciceAbsent_Refuse()
    {
        var (c, e) = Preparer();
        var paquet = Exporter(c, e);
        using var poste = new AutrePoste();
        poste.OuvrirExercice(2028);
        using var db = poste.Contexte();
        Assert.Contains("2027", Assert.Throws<ErreurMetier>(() => new ServicePaquets(db).Importer(paquet)).Message);
    }

    [Fact]
    public void Importer_EpnNonAffecte_Refuse()
    {
        var (c, e) = Preparer();
        var paquet = Exporter(c, e);
        using var poste = new AutrePoste();
        poste.OuvrirExercice(2027);
        using (var db = poste.Contexte()) { new ServicePaquets(db).Importer(paquet); }
        using var db2 = poste.Contexte("chef");
        // Le chef d'équipe voit tous les EPN du poste ; un chargé d'étude seulement les siens : on retire l'affectation d'aya.
        db2.Affectations.RemoveRange(db2.Affectations);
        db2.SaveChanges();
        using var db3 = poste.Contexte("aya");
        Assert.Throws<AccesRefuse>(() => new ServicePaquets(db3).Importer(paquet));
    }

    [Fact]
    public void Importer_ChefDEquipe_CreeLEpnDeSonEquipeSurSonPoste()
    {
        var (c, e) = Preparer();
        var paquet = Exporter(c, e);
        using var poste = new AutrePoste();
        var c2 = poste.OuvrirExercice(2027);
        using (var db = poste.Contexte("chef"))
        {
            var r = new ServicePaquets(db).Importer(paquet); // INPHB est affecté à aya, de l'équipe de chef
            Assert.Equal("INPHB", r.CodeEpn);
        }
        using var v = poste.Contexte("chef");
        var epn = v.Epns.Single(x => x.ExerciceId == c2 && x.Code == "INPHB");
        Assert.Equal("Institut INPHB", epn.Nom);
        Assert.Equal(2, v.Mouvements.Count(m => m.EpnId == epn.Id));
    }

    [Fact]
    public void Importer_ChargeEtude_NeCreePasDEpn()
    {
        var (c, e) = Preparer();
        var paquet = Exporter(c, e);
        using var poste = new AutrePoste();
        poste.OuvrirExercice(2027);
        using var db = poste.Contexte("aya");
        Assert.Contains("seul le chef d'équipe", Assert.Throws<ErreurMetier>(() => new ServicePaquets(db).Importer(paquet)).Message);
    }

    [Fact]
    public void Exporter_Journalise()
    {
        var (c, e) = Preparer();
        Exporter(c, e);
        using var db = NouveauContexte();
        Assert.Single(db.Journal.AsNoTracking().Where(j => j.Action == ActionJournal.Export && j.TypeObjet == "Paquet").ToList());
    }

    [Fact]
    public void NomFichier() => Assert.Equal("Paquet_INPHB_2027_20261211-1530.sgp", ServicePaquets.NomFichier("INPHB", 2027, new DateTime(2026, 12, 11, 15, 30, 0)));


    private static byte[] Json(byte[] paquet, Action<System.Text.Json.Nodes.JsonObject> modification) => Resceller(Modifier(paquet, json =>
    {
        var o = System.Text.Json.Nodes.JsonNode.Parse(json)!.AsObject();
        modification(o);
        return o.ToJsonString();
    }));

    /// <summary>Recalcule l'empreinte du manifeste, comme le ferait quelqu'un qui retouche un paquet.</summary>
    private static byte[] Resceller(byte[] paquet)
    {
        var flux = new MemoryStream();
        flux.Write(paquet);
        using (var zip = new ZipArchive(flux, ZipArchiveMode.Update, true))
        {
            byte[] octets;
            using (var r = zip.GetEntry("paquet.json")!.Open()) { var m = new MemoryStream(); r.CopyTo(m); octets = m.ToArray(); }
            var entree = zip.GetEntry("manifeste.json")!;
            System.Text.Json.Nodes.JsonObject manifeste;
            using (var r = entree.Open()) manifeste = System.Text.Json.Nodes.JsonNode.Parse(r)!.AsObject();
            manifeste["Empreinte"] = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(octets));
            entree.Delete();
            using var w = new StreamWriter(zip.CreateEntry("manifeste.json").Open());
            w.Write(manifeste.ToJsonString());
        }
        return flux.ToArray();
    }

    private byte[] AvecVersionValidee(int c, int e) => Json(Exporter(c, e), o => o["Versions"] = System.Text.Json.Nodes.JsonNode.Parse(
        "[{\"Numero\":1,\"Statut\":0,\"ValideePar\":\"chef\",\"ValideeLe\":\"2026-12-11T10:00:00Z\",\"ParametresJson\":\"{}\",\"FicheJson\":\"[]\",\"MotifReouverture\":null}]"));

    [Fact]
    public void Importer_VersionValideeParUnChargeDEtude_ARevoir()
    {
        var (c, e) = Preparer();
        var paquet = AvecVersionValidee(c, e);
        using (var db = NouveauContexte("aya")) new ServicePaquets(db).Importer(paquet);
        using var db2 = NouveauContexte();
        var v = db2.VersionsFiche.AsNoTracking().Single();
        Assert.Equal(StatutFiche.ARevoir, v.Statut);
        Assert.Contains("paquet", v.MotifReouverture);
    }

    [Fact]
    public void Importer_VersionValideeParUnValideur_Gardee()
    {
        var (c, e) = Preparer();
        var paquet = AvecVersionValidee(c, e);
        using (var db = NouveauContexte()) new ServicePaquets(db).Importer(paquet);
        using var db2 = NouveauContexte();
        Assert.Equal(StatutFiche.Validee, db2.VersionsFiche.AsNoTracking().Single().Statut);
    }

    [Fact]
    public void Importer_NonAdministrateur_GardeLeReferentielLocal()
    {
        var (c, e) = Preparer();
        var paquet = Json(Exporter(c, e), o => { o["Epn"]!["CodeSection"] = "999"; o["Epn"]!["Nom"] = "Autre nom"; });
        using (var db = NouveauContexte("aya")) new ServicePaquets(db).Importer(paquet);
        using var db2 = NouveauContexte();
        Assert.Equal("Institut INPHB", db2.Epns.Single().Nom);
        Assert.False(db2.Sections.Any(s => s.Code == "999"));
    }

    [Fact]
    public void Importer_ChargeEtude_EpnAbsent_Refuse()
    {
        var (c, e) = Preparer();
        var paquet = Exporter(c, e);
        using var poste = new AutrePoste();
        poste.OuvrirExercice(2027);
        using var db = poste.Contexte("aya");
        Assert.Contains("chef d'équipe", Assert.Throws<ErreurMetier>(() => new ServicePaquets(db).Importer(paquet)).Message);
    }

    public static TheoryData<string> Incoherences() => new()
    {
        "agent", "matricule", "nul", "compte", "donnees", "fiche",
    };

    [Theory]
    [MemberData(nameof(Incoherences))]
    public void Importer_PaquetIncoherentMaisRescelle_RefusClair(string cas)
    {
        var (c, e) = Preparer();
        var paquet = Json(Exporter(c, e), o =>
        {
            switch (cas)
            {
                case "agent": o["Mouvements"]![0]!["AgentId"] = 9999; break;
                case "matricule": o["Agents"]!.AsArray().Add(o["Agents"]![0]!.DeepClone()); o["Agents"]![1]!["Id"] = 9998; break;
                case "nul": o["Agents"] = null; break;
                case "compte": o["Budget"]![0]!["Code"] = "000000"; break;
                case "donnees": o["Mouvements"]![0]!["DonneesJson"] = "{}"; break;
                case "fiche": o["Versions"] = System.Text.Json.Nodes.JsonNode.Parse(
                    "[{\"Numero\":1,\"Statut\":1,\"ValideePar\":\"chef\",\"ValideeLe\":\"2026-12-11T10:00:00Z\",\"ParametresJson\":\"{}\",\"FicheJson\":\"{}\",\"MotifReouverture\":\"x\"}]"); break;
            }
        });
        using var poste = new AutrePoste();
        poste.OuvrirExercice(2027);
        using var db = poste.Contexte();
        var ex = Assert.Throws<ErreurMetier>(() => new ServicePaquets(db).Importer(paquet));
        Assert.StartsWith("Paquet incohérent", ex.Message);
        Assert.Empty(db.Epns.AsNoTracking());
    }

    [Fact]
    public void Lire_ModificationsLocalesPosterieures_Signalees()
    {
        var (c, e) = Preparer();
        var paquet = Exporter(c, e);
        using (var db = NouveauContexte()) new ServiceBudget(db).EnregistrerLigne(c, e, CleCompte.Permanent("661200"), 0m, 5m, 0m, 0m, 0m, null);
        using var db2 = NouveauContexte();
        var r = new ServicePaquets(db2).Lire(paquet);
        Assert.NotNull(r.DerniereModificationLocale);
        Assert.True(r.DerniereModificationLocale >= r.LeUtc);
    }

    [Fact]
    public void Lire_ComptesTiresDuContenu()
    {
        var (c, e) = Preparer();
        var paquet = Resceller(Modifier(Exporter(c, e), json => json)); // manifeste inchangé
        using var db = NouveauContexte();
        Assert.Equal(2, new ServicePaquets(db).Lire(paquet).Mouvements);
    }

    private static byte[] Modifier(byte[] paquet, Func<string, string> modification)
    {
        var flux = new MemoryStream();
        flux.Write(paquet);
        using (var zip = new ZipArchive(flux, ZipArchiveMode.Update, true))
        {
            var entree = zip.GetEntry("paquet.json")!;
            string json;
            using (var r = new StreamReader(entree.Open())) json = r.ReadToEnd();
            entree.Delete();
            using var w = new StreamWriter(zip.CreateEntry("paquet.json").Open());
            w.Write(modification(json));
        }
        return flux.ToArray();
    }
}
