using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Seed;
using Sigemas.Donnees.Services;
using Sigemas.Noyau;
using Sigemas.Presentation;

namespace Sigemas.Presentation.Tests;

/// <summary>Faux dialogues : réponses préparées par le test.</summary>
public sealed class DialoguesTest : IDialogues
{
    public string? Fichier { get; set; }
    public bool Reponse { get; set; } = true;
    public Queue<string?> Textes { get; } = new();
    public string? DernierFiltre { get; private set; }
    public string? ChoisirFichier(string filtre) { DernierFiltre = filtre; return Fichier; }
    /// <summary>Choix multiple : la liste préparée, sinon le fichier seul.</summary>
    public List<string>? Fichiers { get; set; }
    public IReadOnlyList<string> ChoisirFichiers(string filtre) => Fichiers ?? (Fichier is null ? [] : [Fichier]);
    /// <summary>Emplacement d'enregistrement renvoyé par le faux dialogue (null = annulation).</summary>
    public string? Emplacement { get; set; }
    public string? NomPropose { get; private set; }
    public string? ChoisirEmplacement(string filtre, string nomPropose) { NomPropose = nomPropose; return Emplacement; }
    public string? DerniereQuestion { get; private set; }
    public bool Confirmer(string question) { DerniereQuestion = question; return Reponse; }
    public string? Demander(string question) { Questions.Add(question); return Textes.Count > 0 ? Textes.Dequeue() : null; }
    public List<string> Questions { get; } = [];
    /// <summary>Fichiers ouverts avec leur programme habituel (brouillons de mail).</summary>
    public List<string> Ouverts { get; } = [];
    public void Ouvrir(string chemin) => Ouverts.Add(chemin);
}

/// <summary>
/// Base SQLite en mémoire migrée, nomenclature chargée. Avec <c>avecDonnees</c> : admin, chef, aya (affectée à INPHB,
/// équipe de chef), exercice 2027, EPN INPHB et ENSEA, un agent « AUTO-001 » par EPN.
/// </summary>
public abstract class BaseEcran : IDisposable
{
    public const string Mdp = "Budget2027!";
    private readonly SqliteConnection _connexion = new("DataSource=:memory:");
    private readonly AncreMemoire _ancre = new();
    protected readonly DialoguesTest Dialogues = new();
    protected int ExerciceId, Inphb, Ensea, AgentInphb;

    protected BaseEcran(bool avecDonnees = true)
    {
        _connexion.Open();
        using var db = Nouveau();
        db.Database.Migrate();
        ChargeurNomenclature.Initialiser(db);
        if (avecDonnees) Peupler();
    }

    private SigemasContext Nouveau()
    {
        var b = new DbContextOptionsBuilder<SigemasContext>().UseSqlite(_connexion);
        SigemasContext.Configurer(b);
        return new SigemasContext(b.Options) { Ancre = _ancre };
    }

    /// <summary>Fabrique sans session, comme au lancement du programme.</summary>
    protected FabriqueContexte Fabrique() => new(Nouveau);

    /// <summary>Fabrique avec la session de l'utilisateur indiqué.</summary>
    protected FabriqueContexte Fabrique(string identifiant)
    {
        var f = Fabrique();
        using var db = f.Ouvrir();
        f.Session = new ServiceComptes(db).Connecter(identifiant, Mdp, "POSTE-TEST");
        return f;
    }

    private void Peupler()
    {
        using (var db = Nouveau()) new ServiceComptes(db).CreerPremierCompte("admin", "Administrateur", Profil.ChefEquipe, Mdp);
        var f = Fabrique("admin");
        using var a = f.Ouvrir();
        var comptes = new ServiceComptes(a);
        var chef = comptes.Creer("chef", "Traoré Awa", Profil.ChefEquipe, Mdp);
        var aya = comptes.Creer("aya", "Kouassi Aya", Profil.ChargeEtude, Mdp, chef.Id);
        comptes.Affecter(aya.Id, "INPHB");
        ExerciceId = new ServiceExercice(a).Ouvrir(2027).Id;
        var r = new ServiceReferentiels(a);
        Inphb = r.AjouterEpn(ExerciceId, "333", "Enseignement supérieur", "INPHB", "INPHB", "Institut polytechnique", TypeEpn.EPA).Id;
        Ensea = r.AjouterEpn(ExerciceId, "333", "", "ENSEA", "ENSEA", "École de statistique", TypeEpn.EPA).Id;
        foreach (var e in new[] { Inphb, Ensea })
        {
            var id = new ServiceAgents(a).Enregistrer(new Agent
            {
                ExerciceId = ExerciceId, EpnId = e, Matricule = "AUTO-001", Nom = "KOUASSI Aya", Emploi = "Professeur",
                Categorie = Categorie.B, Indice = 1050, SoldeBase = 300_000m, Its = 30_000m, BrutImposable = 400_000m,
                Indemnites = [new("663200", 50_000m)],
            }).Id;
            if (e == Inphb) AgentInphb = id;
        }
    }

    public void Dispose()
    {
        _connexion.Dispose();
        GC.SuppressFinalize(this);
    }
}
