using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Securite;
using Sigemas.Noyau;

namespace Sigemas.Donnees;

public class SigemasContext(DbContextOptions<SigemasContext> options) : DbContext(options)
{
    public DbSet<Section> Sections => Set<Section>();
    public DbSet<Programme> Programmes => Set<Programme>();
    public DbSet<Epn> Epns => Set<Epn>();
    public DbSet<Compte> Comptes => Set<Compte>();
    public DbSet<Exercice> Exercices => Set<Exercice>();
    public DbSet<Agent> Agents => Set<Agent>();
    public DbSet<MouvementSaisi> Mouvements => Set<MouvementSaisi>();
    public DbSet<PieceJustificative> Pieces => Set<PieceJustificative>();
    public DbSet<LigneBudgetSaisie> LignesBudget => Set<LigneBudgetSaisie>();
    public DbSet<Utilisateur> Utilisateurs => Set<Utilisateur>();
    public DbSet<Affectation> Affectations => Set<Affectation>();
    public DbSet<EntreeJournal> Journal => Set<EntreeJournal>();
    public DbSet<VersionFiche> VersionsFiche => Set<VersionFiche>();
    public DbSet<CommentaireAlerte> CommentairesAlerte => Set<CommentaireAlerte>();
    public DbSet<ExecutionAnterieure> ExecutionsAnterieures => Set<ExecutionAnterieure>();
    public DbSet<ComplementFiche> ComplementsFiche => Set<ComplementFiche>();
    public DbSet<FichierImporte> FichiersImportes => Set<FichierImporte>();
    public DbSet<IndiceGrille> IndicesGrille => Set<IndiceGrille>();
    public DbSet<Cadrage> Cadrages => Set<Cadrage>();
    public DbSet<FicheFigee> FichesFigees => Set<FicheFigee>();
    public DbSet<DecisionChef> DecisionsChef => Set<DecisionChef>();

    /// <summary>Utilisateur connecté ; obligatoire pour toute écriture (sauf installation).</summary>
    public Session? Session { get; set; }

    /// <summary>Horloge de l'horodatage du journal (remplaçable dans les tests).</summary>
    public TimeProvider Horloge { get; set; } = TimeProvider.System;

    /// <summary>Identité sous laquelle on écrit sans session (installation, tentative de connexion).</summary>
    internal (string Utilisateur, string Poste)? Identite { get; private set; }

    /// <summary>Écritures de l'installation (nomenclature, premier compte), sans session.</summary>
    internal void ExecuterEnInstallation(Action action)
        => ExecuterSousIdentite(JournalChaine.UtilisateurInstallation, Environment.MachineName, action);

    internal void ExecuterSousIdentite(string utilisateur, string poste, Action action)
    {
        Identite = (utilisateur, poste);
        try { action(); }
        finally { Identite = null; }
    }

    /// <summary>Repère du dernier maillon du journal, gardé hors de la base (voir <see cref="IAncreJournal"/>).</summary>
    public IAncreJournal? Ancre { get; set; }

    /// <summary>
    /// Enregistre les changements et, dans la même transaction, leurs lignes de journal chaînées.
    /// En cas de refus ou d'erreur, rien n'est écrit et le contexte est vidé : rien de refusé ne reste en attente.
    /// </summary>
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
        => Proteger(() =>
        {
            var brouillons = JournalChaine.Capturer(this);
            if (brouillons.Count == 0) return base.SaveChanges(true);
            return DansTransaction(() =>
            {
                var n = base.SaveChanges(true);
                JournalChaine.Ecrire(this, brouillons);
                base.SaveChanges(true);
                return n;
            });
        });

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
        => Task.FromResult(SaveChanges(acceptAllChangesOnSuccess));

    /// <summary>Écrit des lignes de journal qui ne correspondent à aucun changement d'entité (connexion, export…).</summary>
    internal void Journaliser(params BrouillonJournal[] brouillons)
    {
        ChangeTracker.DetectChanges();
        if (ChangeTracker.Entries().Any(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
            throw new ErreurMetier("Des modifications non enregistrées sont en attente : enregistrez-les ou abandonnez-les d'abord.");
        if (Identite is null) Droits.Exiger(this);
        Proteger(() => DansTransaction(() =>
        {
            JournalChaine.Ecrire(this, brouillons);
            return base.SaveChanges(true);
        }));
    }

    private int Proteger(Func<int> travail)
    {
        try { return travail(); }
        catch
        {
            ChangeTracker.Clear();
            throw;
        }
    }

    private int DansTransaction(Func<int> travail)
    {
        var transaction = Database.CurrentTransaction is null ? Database.BeginTransaction() : null;
        try
        {
            var n = travail();
            if (transaction is null) return n;
            transaction.Commit();
            // Repère mis à jour seulement quand la transaction est la nôtre et validée (sinon à l'écriture suivante).
            if (Ancre is not null && JournalChaine.Dernier(this) is { } dernier) Ancre.Ecrire(dernier.Id, dernier.Empreinte);
            return n;
        }
        finally
        {
            transaction?.Dispose();
        }
    }

    /// <summary>Ajoute ce que tout contexte SIGEMAS doit avoir, quel que soit le fournisseur.</summary>
    public static void Configurer(DbContextOptionsBuilder builder)
        => builder.AddInterceptors(new GardeExerciceClos(), new GardeFicheValidee());

    /// <summary>
    /// Contexte sur la base SQLite locale du poste (un fichier par installation).
    /// Appeler <c>Database.Migrate()</c> au démarrage pour créer ou mettre à jour le fichier.
    /// </summary>
    public static SigemasContext Sqlite(string cheminFichier)
    {
        var b = new DbContextOptionsBuilder<SigemasContext>().UseSqlite($"Data Source={cheminFichier}");
        Configurer(b);
        return new SigemasContext(b.Options) { Ancre = new AncreFichier(cheminFichier + ".ancre") };
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<decimal>().HavePrecision(18, 3);
        configurationBuilder.Properties<Enum>().HaveConversion<string>().HaveMaxLength(40);
    }

    protected override void OnModelCreating(ModelBuilder m)
    {
        m.Entity<Section>().HasIndex(s => s.Code).IsUnique();
        m.Entity<Programme>().HasOne<Section>().WithMany().HasForeignKey(p => p.SectionId);

        m.Entity<Epn>(e =>
        {
            e.HasIndex(x => new { x.ExerciceId, x.Code }).IsUnique();
            e.HasOne<Exercice>().WithMany().HasForeignKey(x => x.ExerciceId);
            e.HasOne<Section>().WithMany().HasForeignKey(x => x.SectionId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Programme>().WithMany().HasForeignKey(x => x.ProgrammeId).OnDelete(DeleteBehavior.Restrict);
        });

        m.Entity<Compte>(e =>
        {
            e.HasKey(x => new { x.Code, x.Population });
            e.Property(x => x.Code).HasMaxLength(10);
        });

        m.Entity<Exercice>(e =>
        {
            e.HasIndex(x => x.ExerciceN1).IsUnique();
            e.Property(x => x.Parametres).HasConversion(Json<ParametresExercice>()).Metadata.SetValueComparer(ComparateurJson<ParametresExercice>());
        });

        m.Entity<Agent>(e =>
        {
            e.HasIndex(x => new { x.EpnId, x.Matricule }).IsUnique();
            e.HasOne<Epn>().WithMany().HasForeignKey(x => x.EpnId);
            e.HasOne<Exercice>().WithMany().HasForeignKey(x => x.ExerciceId).OnDelete(DeleteBehavior.Restrict);
            e.Ignore(x => x.Bulletin);
            e.Property(x => x.Indemnites).HasConversion(Json<List<IndemniteMensuelle>>()).Metadata.SetValueComparer(ComparateurJson<List<IndemniteMensuelle>>());
        });

        ConfigurerSaisies(m);

        m.Entity<Utilisateur>(e =>
        {
            e.HasIndex(x => x.Identifiant).IsUnique();
            e.Property(x => x.Identifiant).HasMaxLength(60);
            e.HasOne<Utilisateur>().WithMany().HasForeignKey(x => x.ChefEquipeId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.Courriel).HasMaxLength(200);
            e.Property(x => x.CourrielChef).HasMaxLength(200);
        });
        m.Entity<DecisionChef>(e =>
        {
            e.HasIndex(x => new { x.ExerciceId, x.CodeEpn }).IsUnique();
            e.HasOne<Exercice>().WithMany().HasForeignKey(x => x.ExerciceId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.CodeEpn).HasMaxLength(50);
            e.Property(x => x.Par).HasMaxLength(60);
            e.Property(x => x.Motif).HasMaxLength(500);
        });
        m.Entity<VersionFiche>(e =>
        {
            e.HasIndex(x => new { x.ExerciceId, x.EpnId, x.Numero }).IsUnique();
            e.HasOne<Epn>().WithMany().HasForeignKey(x => x.EpnId);
            e.HasOne<Exercice>().WithMany().HasForeignKey(x => x.ExerciceId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.MotifReouverture).HasMaxLength(500);
        });
        m.Entity<CommentaireAlerte>(e =>
        {
            e.HasIndex(x => new { x.ExerciceId, x.EpnId, x.Code, x.Cle }).IsUnique();
            e.HasOne<Epn>().WithMany().HasForeignKey(x => x.EpnId);
            e.HasOne<Exercice>().WithMany().HasForeignKey(x => x.ExerciceId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.Code).HasMaxLength(10);
            e.Property(x => x.Cle).HasMaxLength(60);
            e.Property(x => x.Texte).HasMaxLength(2000);
        });
        m.Entity<EntreeJournal>(e =>
        {
            e.ToTable("Journal");
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.HorodatageUtc).HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
            e.Property(x => x.Empreinte).HasMaxLength(64);
            e.Property(x => x.EmpreintePrecedente).HasMaxLength(64);
            e.HasIndex(x => new { x.CodeEpn, x.HorodatageUtc });
        });
        m.Entity<Affectation>(e =>
        {
            e.HasIndex(x => new { x.UtilisateurId, x.CodeEpn }).IsUnique();
            e.HasOne<Utilisateur>().WithMany().HasForeignKey(x => x.UtilisateurId);
        });
    }

    private static void ConfigurerSaisies(ModelBuilder m)
    {
        m.Entity<MouvementSaisi>(e =>
        {
            e.HasIndex(x => new { x.ExerciceId, x.EpnId });
            e.Property(x => x.MotifAnnulation).HasMaxLength(500);
            e.HasOne<Epn>().WithMany().HasForeignKey(x => x.EpnId);
            e.HasOne<Exercice>().WithMany().HasForeignKey(x => x.ExerciceId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Agent>().WithMany().HasForeignKey(x => x.AgentId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<FichierImporte>().WithMany().HasForeignKey(x => x.FichierImporteId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Piece).WithOne().HasForeignKey<PieceJustificative>(p => p.MouvementId).OnDelete(DeleteBehavior.Cascade);
        });
        m.Entity<PieceJustificative>(e =>
        {
            e.HasIndex(x => x.MouvementId).IsUnique();
            e.Property(x => x.NomFichier).HasMaxLength(260);
            e.HasOne<Exercice>().WithMany().HasForeignKey(x => x.ExerciceId).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<ExecutionAnterieure>(e =>
        {
            e.HasIndex(x => new { x.ExerciceId, x.EpnId, x.Annee }).IsUnique();
            e.HasOne<Epn>().WithMany().HasForeignKey(x => x.EpnId);
            e.HasOne<Exercice>().WithMany().HasForeignKey(x => x.ExerciceId).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<IndiceGrille>(e =>
        {
            e.HasIndex(x => new { x.Grille, x.Grade, x.Indice }).IsUnique();
            e.Property(x => x.Grille).HasMaxLength(100);
            e.Property(x => x.Grade).HasMaxLength(10);
        });
        m.Entity<FichierImporte>(e =>
        {
            e.HasIndex(x => new { x.ExerciceId, x.EpnId, x.Type, x.Empreinte });
            e.HasOne<Epn>().WithMany().HasForeignKey(x => x.EpnId);
            e.HasOne<Exercice>().WithMany().HasForeignKey(x => x.ExerciceId).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<FicheFigee>(e =>
        {
            e.HasIndex(x => new { x.ExerciceId, x.EpnId }).IsUnique();
            e.HasOne<Epn>().WithMany().HasForeignKey(x => x.EpnId);
            e.HasOne<Exercice>().WithMany().HasForeignKey(x => x.ExerciceId).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<Cadrage>(e =>
        {
            e.HasIndex(x => x.ExerciceId).IsUnique();
            e.Ignore(x => x.NouveauCadrage);
            e.HasOne<Exercice>().WithMany().HasForeignKey(x => x.ExerciceId).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<ComplementFiche>(e =>
        {
            e.Property(x => x.PriseEnCompte).HasMaxLength(4000);
            e.HasIndex(x => new { x.ExerciceId, x.EpnId }).IsUnique();
            e.HasOne<Epn>().WithMany().HasForeignKey(x => x.EpnId);
            e.HasOne<Exercice>().WithMany().HasForeignKey(x => x.ExerciceId).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<LigneBudgetSaisie>(e =>
        {
            e.HasIndex(x => new { x.ExerciceId, x.EpnId, x.Code, x.Population }).IsUnique();
            e.Property(x => x.Code).HasMaxLength(10);
            e.Ignore(x => x.Cle);
            e.HasOne<Epn>().WithMany().HasForeignKey(x => x.EpnId);
            e.HasOne<Exercice>().WithMany().HasForeignKey(x => x.ExerciceId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Compte>().WithMany().HasForeignKey(x => new { x.Code, x.Population }).OnDelete(DeleteBehavior.Restrict);
        });
    }

    internal static readonly JsonSerializerOptions OptionsJson = new(JsonSerializerDefaults.General);

    private static ValueConverter<T, string> Json<T>() => new(
        v => JsonSerializer.Serialize(v, OptionsJson),
        s => JsonSerializer.Deserialize<T>(s, OptionsJson)!);

    private static ValueComparer<T> ComparateurJson<T>() => new(
        (a, b) => JsonSerializer.Serialize(a, OptionsJson) == JsonSerializer.Serialize(b, OptionsJson),
        v => JsonSerializer.Serialize(v, OptionsJson).GetHashCode(),
        v => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(v, OptionsJson), OptionsJson)!);
}
