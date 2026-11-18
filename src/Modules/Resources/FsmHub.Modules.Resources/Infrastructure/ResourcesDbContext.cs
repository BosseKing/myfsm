using FsmHub.Modules.Resources.Application;
using FsmHub.Modules.Resources.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using NpgsqlTypes;

namespace FsmHub.Modules.Resources.Infrastructure;

internal sealed class ResourcesDbContext(DbContextOptions<ResourcesDbContext> options) : DbContext(options), IResourcesDb
{
    public const string Schema = "resources";

    /// <summary>
    /// Recherche plein texte : titre (poids A), matière (B), description (C), en français et sans accents
    /// (fonction immuable resources.f_unaccent créée par la migration, l'extension unaccent n'étant pas immuable).
    /// </summary>
    public const string SearchVectorSql =
        "setweight(to_tsvector('french', resources.f_unaccent(coalesce(title, ''))), 'A') || " +
        "setweight(to_tsvector('french', resources.f_unaccent(coalesce(subject_name, ''))), 'B') || " +
        "setweight(to_tsvector('french', resources.f_unaccent(coalesce(description, ''))), 'C')";

    public DbSet<Resource> Resources => Set<Resource>();
    public DbSet<StoredFile> Files => Set<StoredFile>();
    public DbSet<ResourceDownload> Downloads => Set<ResourceDownload>();
    public DbSet<ResourceReport> Reports => Set<ResourceReport>();
    public DbSet<ModerationEntry> Moderation => Set<ModerationEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<Resource>(b =>
        {
            b.ToTable("resources");
            b.HasKey(r => r.Id);
            b.Property(r => r.Id).ValueGeneratedNever();
            b.Property(r => r.Program).HasMaxLength(32);
            b.Property(r => r.SubjectKey).HasMaxLength(128);
            b.Property(r => r.SubjectName).HasMaxLength(256);
            b.Property(r => r.Type).HasConversion<string>().HasMaxLength(16);
            b.Property(r => r.ExamSession).HasConversion<string>().HasMaxLength(16);
            b.Property(r => r.Status).HasConversion<string>().HasMaxLength(16);
            b.Property(r => r.Title).HasMaxLength(160);
            b.Property(r => r.Description).HasMaxLength(2000);
            b.Property(r => r.UploaderFirstName).HasMaxLength(100);
            b.Property(r => r.UploaderLastName).HasMaxLength(100);
            b.Property<NpgsqlTsVector>("SearchVector").HasComputedColumnSql(SearchVectorSql, stored: true);
            b.HasIndex("SearchVector").HasMethod("GIN");
            b.HasIndex(r => new { r.Program, r.Level, r.SubjectKey, r.Status });
            b.HasIndex(r => new { r.UploaderId, r.CreatedAt });
            b.HasIndex(r => r.FileId);
            b.HasOne(r => r.File).WithMany().HasForeignKey(r => r.FileId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<StoredFile>(b =>
        {
            b.ToTable("stored_files");
            b.HasKey(f => f.Id);
            b.Property(f => f.Id).ValueGeneratedNever();
            b.Property(f => f.Sha256).HasMaxLength(64);
            b.HasIndex(f => f.Sha256).IsUnique();
            b.Property(f => f.Kind).HasConversion<string>().HasMaxLength(8);
            b.Property(f => f.ContentType).HasMaxLength(128);
            b.Property(f => f.StorageKey).HasMaxLength(256);
            b.Property(f => f.OriginalName).HasMaxLength(200);
            b.HasIndex(f => new { f.UploadedBy, f.CreatedAt });
        });

        modelBuilder.Entity<ResourceDownload>(b =>
        {
            b.ToTable("resource_downloads");
            b.HasKey(d => new { d.ResourceId, d.UserId });
        });

        modelBuilder.Entity<ResourceReport>(b =>
        {
            b.ToTable("resource_reports");
            b.HasKey(r => r.Id);
            b.Property(r => r.Id).ValueGeneratedNever();
            b.Property(r => r.Reason).HasConversion<string>().HasMaxLength(24);
            b.Property(r => r.Comment).HasMaxLength(500);
            // Un seul signalement ACTIF par compte et par ressource.
            b.HasIndex(r => new { r.ResourceId, r.ReporterId }).IsUnique().HasFilter("active");
        });

        modelBuilder.Entity<ModerationEntry>(b =>
        {
            b.ToTable("moderation_actions");
            b.HasKey(m => m.Id);
            b.Property(m => m.Id).ValueGeneratedNever();
            b.Property(m => m.ModeratorName).HasMaxLength(200);
            b.Property(m => m.Action).HasConversion<string>().HasMaxLength(24);
            b.Property(m => m.Reason).HasConversion<string>().HasMaxLength(24);
            b.Property(m => m.Note).HasMaxLength(500);
            b.HasIndex(m => m.ResourceId);
        });
    }

    internal static void Configure(DbContextOptionsBuilder builder, string connectionString) =>
        builder
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", Schema))
            .UseSnakeCaseNamingConvention();
}

/// <summary>Utilisé uniquement par « dotnet ef » pour générer les migrations.</summary>
internal sealed class ResourcesDbContextDesignFactory : IDesignTimeDbContextFactory<ResourcesDbContext>
{
    public ResourcesDbContext CreateDbContext(string[] args)
    {
        var builder = new DbContextOptionsBuilder<ResourcesDbContext>();
        ResourcesDbContext.Configure(builder, Environment.GetEnvironmentVariable("ConnectionStrings__Postgres")
            ?? "Host=localhost;Database=fsmhub;Username=fsmhub;Password=design-time-only");
        return new ResourcesDbContext(builder.Options);
    }
}
