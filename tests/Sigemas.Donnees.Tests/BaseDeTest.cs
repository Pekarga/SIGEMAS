using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Securite;
using Sigemas.Donnees.Seed;
using Sigemas.Donnees.Services;

namespace Sigemas.Donnees.Tests;

/// <summary>
/// Base SQLite en mémoire créée par les migrations, nomenclature chargée, trois utilisateurs :
/// admin (ChefEquipe, gère le poste), chef (ChefEquipe) et aya (ChargeEtude, affectée à INPHB, membre de l'équipe de chef).
/// Mot de passe de tous : <see cref="MotDePasseTest"/>.
/// </summary>
public abstract class BaseDeTest : IDisposable
{
    public const string MotDePasseTest = "Budget2027!";
    private static readonly Lazy<string> Hache = new(() => MotDePasse.Hacher(MotDePasseTest));
    private readonly SqliteConnection _connexion;
    private bool _utilisateursCrees;

    protected BaseDeTest()
    {
        _connexion = new SqliteConnection("DataSource=:memory:");
        _connexion.Open();
        using var db = Contexte();
        db.Database.Migrate();
        ChargeurNomenclature.Initialiser(db);
    }

    private SigemasContext Contexte()
    {
        var b = new DbContextOptionsBuilder<SigemasContext>().UseSqlite(_connexion);
        SigemasContext.Configurer(b);
        return new SigemasContext(b.Options) { Ancre = _ancre };
    }

    private readonly AncreMemoire _ancre = new();

    private void CreerUtilisateurs()
    {
        if (_utilisateursCrees) return;
        _utilisateursCrees = true;
        using var db = Contexte();
        var admin = new Utilisateur { Identifiant = "admin", NomComplet = "Chef du poste", Profil = Profil.ChefEquipe, HacheMotDePasse = Hache.Value };
        db.Utilisateurs.Add(admin);
        db.ExecuterEnInstallation(() => db.SaveChanges());
        db.Session = new ServiceComptes(db).OuvrirSession(admin, "POSTE-TEST");
        var chef = new Utilisateur { Identifiant = "chef", NomComplet = "Traoré Awa", Profil = Profil.ChefEquipe, HacheMotDePasse = Hache.Value };
        db.Utilisateurs.Add(chef);
        db.SaveChanges();
        var aya = new Utilisateur { Identifiant = "aya", NomComplet = "Kouassi Aya", Profil = Profil.ChargeEtude, ChefEquipeId = chef.Id, HacheMotDePasse = Hache.Value };
        db.Utilisateurs.Add(aya);
        db.SaveChanges();
        db.Affectations.Add(new Affectation { UtilisateurId = aya.Id, CodeEpn = "INPHB" });
        db.SaveChanges();
    }

    /// <summary>Nouveau contexte avec la session de l'utilisateur indiqué (admin par défaut).</summary>
    protected SigemasContext NouveauContexte(string identifiant = "admin")
    {
        CreerUtilisateurs();
        var db = Contexte();
        db.Session = SessionDe(db, identifiant);
        return db;
    }

    protected SigemasContext ContexteSansSession(bool avecUtilisateurs = true)
    {
        if (avecUtilisateurs) CreerUtilisateurs();
        return Contexte();
    }

    protected static Session SessionDe(SigemasContext db, string identifiant)
        => new ServiceComptes(db).OuvrirSession(db.Utilisateurs.AsNoTracking().Single(u => u.Identifiant == identifiant), "POSTE-TEST");

    protected static (Section Section, Epn Epn) AjouterEpn(SigemasContext db, int exerciceId, string code = "INPHB")
    {
        var section = db.Sections.FirstOrDefault(s => s.Code == "333")
            ?? db.Sections.Add(new Section { Code = "333", Libelle = "Ministère de l'Enseignement Supérieur et de la Recherche Scientifique" }).Entity;
        db.SaveChanges();
        var epn = new Epn { ExerciceId = exerciceId, Sigle = code, Code = code, Nom = "Institut " + code, Type = TypeEpn.EPA, SectionId = section.Id };
        db.Epns.Add(epn);
        db.SaveChanges();
        db.Agents.Add(ReferentielsTests.NouvelAgent(exerciceId, epn.Id, MatriculeAuto));
        db.SaveChanges();
        return (section, epn);
    }

    /// <summary>Matricule de l'agent créé avec chaque EPN de test (CI-01 exige un agent pour certains mouvements).</summary>
    protected const string MatriculeAuto = "AUTO-001";

    /// <summary>Id de l'agent créé avec l'EPN par <see cref="AjouterEpn"/>.</summary>
    protected int AgentDe(int epnId)
    {
        using var db = ContexteSansSession();
        return db.Agents.Single(a => a.EpnId == epnId && a.Matricule == MatriculeAuto).Id;
    }

    public void Dispose()
    {
        _connexion.Dispose();
        GC.SuppressFinalize(this);
    }
}
