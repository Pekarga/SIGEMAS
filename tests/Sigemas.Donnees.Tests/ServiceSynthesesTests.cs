using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Securite;
using Sigemas.Donnees.Services;
using Sigemas.Noyau;

namespace Sigemas.Donnees.Tests;

public class ServiceSynthesesTests : BaseDeTest
{
    private (int C, int Inphb, int Ensea, int Cepici) Preparer()
    {
        using var db = NouveauContexte();
        var c = new ServiceExercice(db).Ouvrir(2027).Id;
        var inphb = AjouterEpn(db, c).Epn.Id;
        var ensea = AjouterEpn(db, c, "ENSEA").Epn.Id;
        var presidence = db.Sections.Add(new Section { Code = "103", Libelle = "Présidence de la République" }).Entity;
        db.SaveChanges();
        var cepici = db.Epns.Add(new Epn { ExerciceId = c, Code = "CEPICI", Sigle = "CEPICI", Nom = "Centre de promotion", SectionId = presidence.Id }).Entity;
        db.SaveChanges();
        var b = new ServiceBudget(db);
        b.EnregistrerLigne(c, inphb, CleCompte.Permanent("661100"), 900m, 1_000m, 400m, 1_100m, 200m, null);
        b.EnregistrerLigne(c, inphb, CleCompte.Permanent("665950"), 0m, 50m, 0m, 0m, 0m, null);
        b.EnregistrerLigne(c, ensea, new CleCompte("662110", Population.Contractuel), 0m, 300m, 0m, 0m, 0m, null);
        b.EnregistrerLigne(c, cepici.Id, CleCompte.Permanent("661200"), 0m, 500m, 0m, 0m, 0m, null);
        b.EnregistrerComplement(c, inphb, null, "Projet conforme", "Observations reprises");
        return (c, inphb, ensea, cepici.Id);
    }

    [Fact]
    public void Recapitulatif_Administrateur_National()
    {
        var (c, _, _, _) = Preparer();
        using var db = NouveauContexte();
        var r = new ServiceSyntheses(db).Recapitulatif(c, null);

        Assert.True(r.National);
        Assert.Equal(2027, r.ExerciceN1);
        Assert.Equal(["103", "333"], r.Recap.Sections.Select(s => s.Code));
        var inphb = r.Recap.Sections[1].Lignes.Single(l => l.CodeEpn == "INPHB");
        Assert.Equal(1_250m, inphb.Totaux.Projet);
        Assert.Equal(50m, inphb.Totaux.RessourcesPropres);
        Assert.Equal((900m, 1_050m, 400m, 1_100m), (inphb.Totaux.Vote, inphb.Totaux.Actuel, inphb.Totaux.Execution, inphb.Totaux.Demande));
        Assert.Equal(("Projet conforme", "Observations reprises", "Non validée"), (inphb.Commentaire, inphb.PriseEnCompte, inphb.Statut));
        Assert.Equal(2_050m, r.Recap.Total.Projet);
        Assert.DoesNotContain(r.Anomalies, a => a.Anomalie.Code == "CI-10");
        Assert.Equal(6, r.MoisReference);
    }

    [Fact]
    public void Recapitulatif_ReprendLeMoisDeReferenceDeLExercice()
    {
        var (c, _, _, _) = Preparer();
        using (var db = NouveauContexte())
        {
            var s = new ServiceExercice(db);
            s.ModifierParametres(c, db.Exercices.Single().Parametres with { MoisReference = 5 });
        }
        using var db2 = NouveauContexte();
        Assert.Equal(5, new ServiceSyntheses(db2).Recapitulatif(c, null).MoisReference);
    }

    [Fact]
    public void Recapitulatif_ChargeEtude_LimiteASesEpn()
    {
        var (c, _, _, _) = Preparer();
        using var db = NouveauContexte("aya");
        var r = new ServiceSyntheses(db).Recapitulatif(c, null);

        Assert.False(r.National);
        Assert.Equal(["INPHB"], r.Recap.Sections.SelectMany(s => s.Lignes).Select(l => l.CodeEpn));
    }

    [Fact]
    public void Recapitulatif_FiltreSection()
    {
        var (c, _, _, _) = Preparer();
        using var db = NouveauContexte();
        var section = db.Sections.Single(s => s.Code == "333").Id;
        var r = new ServiceSyntheses(db).Recapitulatif(c, section);

        Assert.False(r.National);
        Assert.Equal(["333"], r.Recap.Sections.Select(s => s.Code));
        Assert.Equal(2, r.Recap.Sections[0].Lignes.Count);
    }

    [Fact]
    public void Recapitulatif_AnomaliesDesFichesAvecEpn()
    {
        var (c, _, _, _) = Preparer();
        using var db = NouveauContexte();
        var r = new ServiceSyntheses(db).Recapitulatif(c, null);
        Assert.All(r.Anomalies, a => Assert.False(string.IsNullOrEmpty(a.CodeEpn)));
    }

    [Fact]
    public void Recapitulatif_FicheValideeDontLeProjetFigeDiffere_Ci10()
    {
        var (c, _, ensea, _) = Preparer();
        using (var db = NouveauContexte())
        {
            db.Affectations.Add(new Affectation { UtilisateurId = db.Utilisateurs.Single(u => u.Identifiant == "chef").Id, CodeEpn = "ENSEA" });
            db.SaveChanges();
        }
        using (var db = NouveauContexte("chef")) new ServiceValidation(db).Valider(c, ensea);
        using (var db = NouveauContexte())
            db.Database.ExecuteSqlRaw("UPDATE VersionsFiche SET FicheJson = {0}", "[{\"Code\":\"662110\",\"Projet\":999}]");

        using var db2 = NouveauContexte();
        var r = new ServiceSyntheses(db2).Recapitulatif(c, null);
        var l = r.Recap.Sections.SelectMany(s => s.Lignes).Single(l => l.CodeEpn == "ENSEA");
        Assert.Equal(("Validée", 999m), (l.Statut, l.ProjetFige));
        Assert.Contains(r.Anomalies, a => a.Anomalie.Code == "CI-10" && a.CodeEpn == "ENSEA");
    }

    [Fact]
    public void Cadrage_ReserveALAdministrateur_EtRelu()
    {
        var (c, _, _, _) = Preparer();
        using (var db = NouveauContexte("chef"))
            Assert.Throws<AccesRefuse>(() => new ServiceSyntheses(db).EnregistrerCadrage(c, 1m, 2m, 3m, 4m, -5m));
        using (var db = NouveauContexte()) new ServiceSyntheses(db).EnregistrerCadrage(c, 212_193m, 3_000m, 11_590m, 0m, -2_710m);
        using (var db = NouveauContexte()) new ServiceSyntheses(db).EnregistrerCadrage(c, 212_193m, 3_000m, 11_590m, 100m, -2_710m);

        using var db2 = NouveauContexte("aya");
        var k = new ServiceSyntheses(db2).Recapitulatif(c, null).Cadrage!;
        Assert.Equal(224_173m, k.NouveauCadrage);
        Assert.Equal(1, db2.Cadrages.Count());
    }

    [Fact]
    public void JournaliserExport_LigneDeJournal()
    {
        var (c, _, _, _) = Preparer();
        using (var db = NouveauContexte()) new ServiceSyntheses(db).JournaliserExport(c, @"C:\x\Recap_2027.xlsx");
        using var db2 = NouveauContexte();
        var j = db2.Journal.AsNoTracking().Where(x => x.Action == ActionJournal.Export && x.TypeObjet == "Recapitulatif").ToList().Single();
        Assert.Contains("Recap_2027.xlsx", j.NouvelleValeur);
    }
}
