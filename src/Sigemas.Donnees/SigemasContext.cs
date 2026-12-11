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
    public DbSet<Campagne> Campagnes => Set<Campagne>();
    public DbSet<Agent> Agents => Set<Agent>();
    public DbSet<MouvementSaisi> Mouvements => Set<MouvementSaisi>();
    public DbSet<PieceJustificative> Pieces => Set<PieceJustificative>();
    public DbSet<LigneBudgetSaisie> LignesBudget => Set<LigneBudgetSaisie>();
    public DbSet<Utilisateur> Utilisateurs => Set<Utilisateur>();
    public DbSet<Affectation> Affectations => Set<Affectation>();

    /// <summary>Utilisateur connecté ; obligatoire pour toute écriture (sauf installation).</summary>
    public Session? Session { get; set; }

    internal bool EnInstallation { get; private set; }

    /// <summary>Écritures de l'installation (nomenclature, premier administrateur), sans session.</summary>
    internal void ExecuterEnInstallation(Action action)
    {
        EnInstallation = true;
        try { action(); }
        finally { EnInstallation = false; }
    }

    /// <summary>Ajoute ce que tout contexte SIGEMAS doit avoir, quel que soit le fournisseur.</summary>
    public static void Configurer(DbContextOptionsBuilder builder)
        => builder.AddInterceptors(new GardeSession(), new GardeCampagneCloturee());

    /// <summary>
    /// Contexte sur la base SQLite locale du poste (un fichier par installation).
    /// Appeler <c>Database.Migrate()</c> au démarrage pour créer ou mettre à jour le fichier.
    /// </summary>
    public static SigemasContext Sqlite(string cheminFichier)
    {
        var b = new DbContextOptionsBuilder<SigemasContext>().UseSqlite($"Data Source={cheminFichier}");
        Configurer(b);
        return new SigemasContext(b.Options);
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
            e.HasIndex(x => new { x.CampagneId, x.Code }).IsUnique();
            e.HasOne<Campagne>().WithMany().HasForeignKey(x => x.CampagneId);
            e.HasOne<Section>().WithMany().HasForeignKey(x => x.SectionId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Programme>().WithMany().HasForeignKey(x => x.ProgrammeId).OnDelete(DeleteBehavior.Restrict);
        });

        m.Entity<Compte>(e =>
        {
            e.HasKey(x => new { x.Code, x.Population });
            e.Property(x => x.Code).HasMaxLength(10);
        });

        m.Entity<Campagne>(e =>
        {
            e.HasIndex(x => x.ExerciceN1).IsUnique();
            e.Property(x => x.Parametres).HasConversion(Json<ParametresCampagne>()).Metadata.SetValueComparer(ComparateurJson<ParametresCampagne>());
        });

        m.Entity<Agent>(e =>
        {
            e.HasIndex(x => new { x.EpnId, x.Matricule }).IsUnique();
            e.HasOne<Epn>().WithMany().HasForeignKey(x => x.EpnId);
            e.HasOne<Campagne>().WithMany().HasForeignKey(x => x.CampagneId).OnDelete(DeleteBehavior.Restrict);
            e.Ignore(x => x.Bulletin);
            e.Property(x => x.Indemnites).HasConversion(Json<List<IndemniteMensuelle>>()).Metadata.SetValueComparer(ComparateurJson<List<IndemniteMensuelle>>());
        });

        ConfigurerSaisies(m);

        m.Entity<Utilisateur>(e =>
        {
            e.HasIndex(x => x.Identifiant).IsUnique();
            e.Property(x => x.Identifiant).HasMaxLength(60);
            e.HasOne<Utilisateur>().WithMany().HasForeignKey(x => x.ChefEquipeId).OnDelete(DeleteBehavior.Restrict);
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
            e.HasIndex(x => new { x.CampagneId, x.EpnId });
            e.HasOne<Epn>().WithMany().HasForeignKey(x => x.EpnId);
            e.HasOne<Campagne>().WithMany().HasForeignKey(x => x.CampagneId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Agent>().WithMany().HasForeignKey(x => x.AgentId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Piece).WithOne().HasForeignKey<PieceJustificative>(p => p.MouvementId).OnDelete(DeleteBehavior.Cascade);
        });
        m.Entity<PieceJustificative>(e =>
        {
            e.HasIndex(x => x.MouvementId).IsUnique();
            e.Property(x => x.NomFichier).HasMaxLength(260);
            e.HasOne<Campagne>().WithMany().HasForeignKey(x => x.CampagneId).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<LigneBudgetSaisie>(e =>
        {
            e.HasIndex(x => new { x.CampagneId, x.EpnId, x.Code, x.Population }).IsUnique();
            e.Property(x => x.Code).HasMaxLength(10);
            e.Ignore(x => x.Cle);
            e.HasOne<Epn>().WithMany().HasForeignKey(x => x.EpnId);
            e.HasOne<Campagne>().WithMany().HasForeignKey(x => x.CampagneId).OnDelete(DeleteBehavior.Restrict);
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
