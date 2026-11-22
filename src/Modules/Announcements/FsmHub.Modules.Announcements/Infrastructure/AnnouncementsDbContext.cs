using FsmHub.Modules.Announcements.Application;
using FsmHub.Modules.Announcements.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FsmHub.Modules.Announcements.Infrastructure;

internal sealed class AnnouncementsDbContext(DbContextOptions<AnnouncementsDbContext> options) : DbContext(options), IAnnouncementsDb
{
    public const string Schema = "announcements";

    public DbSet<Announcement> Announcements => Set<Announcement>();
    public DbSet<AnnouncementTarget> Targets => Set<AnnouncementTarget>();
    public DbSet<AnnouncementRevision> Revisions => Set<AnnouncementRevision>();
    public DbSet<AnnouncementFile> Files => Set<AnnouncementFile>();
    public DbSet<Comment> Comments => Set<Comment>();
    public DbSet<ContentReport> Reports => Set<ContentReport>();
    public DbSet<ModerationLog> Moderation => Set<ModerationLog>();
    public DbSet<FeedVisit> FeedVisits => Set<FeedVisit>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<Announcement>(b =>
        {
            b.ToTable("announcements");
            b.HasKey(a => a.Id);
            b.Property(a => a.Id).ValueGeneratedNever();
            b.Property(a => a.AuthorFirstName).HasMaxLength(100);
            b.Property(a => a.AuthorLastName).HasMaxLength(100);
            b.Property(a => a.AuthorRole).HasConversion<string>().HasMaxLength(16);
            b.Property(a => a.Title).HasMaxLength(AnnouncementLimits.TitleMax);
            b.Property(a => a.Body).HasMaxLength(AnnouncementLimits.BodyMax);
            // Recherche globale : titre (A) et texte (B), français sans accents (announcements.f_unaccent).
            b.Property<NpgsqlTypes.NpgsqlTsVector>("SearchVector").HasComputedColumnSql(
                "setweight(to_tsvector('french', announcements.f_unaccent(coalesce(title, ''))), 'A') || " +
                "setweight(to_tsvector('french', announcements.f_unaccent(coalesce(body, ''))), 'B')", stored: true);
            b.HasIndex("SearchVector").HasMethod("GIN");
            b.Property(a => a.Category).HasConversion<string>().HasMaxLength(32);
            b.Property(a => a.Status).HasConversion<string>().HasMaxLength(16);
            b.HasIndex(a => new { a.Status, a.CreatedAt });
            b.HasIndex(a => new { a.AuthorId, a.CreatedAt });
            b.HasMany(a => a.Targets).WithOne().HasForeignKey(t => t.AnnouncementId).OnDelete(DeleteBehavior.Cascade);
            b.HasMany(a => a.Files).WithOne().HasForeignKey(f => f.AnnouncementId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AnnouncementTarget>(b =>
        {
            b.ToTable("announcement_targets");
            b.HasKey(t => t.Id);
            b.Property(t => t.Id).ValueGeneratedNever();
            b.Property(t => t.Kind).HasConversion<string>().HasMaxLength(16);
            b.Property(t => t.Program).HasMaxLength(32);
            b.Property(t => t.Section).HasMaxLength(32);
            b.Property(t => t.Label).HasMaxLength(120);
            b.HasIndex(t => new { t.Kind, t.Program, t.Level });
            b.HasIndex(t => t.GroupId);
            b.HasIndex(t => t.AnnouncementId);
        });

        modelBuilder.Entity<AnnouncementRevision>(b =>
        {
            b.ToTable("announcement_revisions");
            b.HasKey(r => r.Id);
            b.Property(r => r.Id).ValueGeneratedNever();
            b.Property(r => r.Title).HasMaxLength(AnnouncementLimits.TitleMax);
            b.Property(r => r.Body).HasMaxLength(AnnouncementLimits.BodyMax);
            b.Property(r => r.Category).HasConversion<string>().HasMaxLength(32);
            b.HasIndex(r => r.AnnouncementId);
        });

        modelBuilder.Entity<AnnouncementFile>(b =>
        {
            b.ToTable("announcement_files");
            b.HasKey(f => f.Id);
            b.Property(f => f.Id).ValueGeneratedNever();
            b.Property(f => f.Kind).HasConversion<string>().HasMaxLength(8);
            b.Property(f => f.ContentType).HasMaxLength(128);
            b.Property(f => f.StorageKey).HasMaxLength(256);
            b.Property(f => f.OriginalName).HasMaxLength(200);
            b.HasIndex(f => new { f.UploadedBy, f.CreatedAt });
        });

        modelBuilder.Entity<Comment>(b =>
        {
            b.ToTable("comments");
            b.HasKey(c => c.Id);
            b.Property(c => c.Id).ValueGeneratedNever();
            b.Property(c => c.AuthorFirstName).HasMaxLength(100);
            b.Property(c => c.AuthorLastName).HasMaxLength(100);
            b.Property(c => c.AuthorRole).HasMaxLength(16);
            b.Property(c => c.AuthorProgram).HasMaxLength(32);
            b.Property(c => c.Body).HasMaxLength(AnnouncementLimits.CommentMax);
            b.Property(c => c.Status).HasConversion<string>().HasMaxLength(32);
            b.HasIndex(c => new { c.AnnouncementId, c.CreatedAt });
            b.HasIndex(c => new { c.AuthorId, c.CreatedAt });
            b.HasIndex(c => new { c.AuthorProgram, c.AuthorLevel, c.Status });
            b.HasOne<Announcement>().WithMany().HasForeignKey(c => c.AnnouncementId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ContentReport>(b =>
        {
            b.ToTable("content_reports");
            b.HasKey(r => r.Id);
            b.Property(r => r.Id).ValueGeneratedNever();
            b.Property(r => r.TargetType).HasConversion<string>().HasMaxLength(16);
            b.Property(r => r.Reason).HasConversion<string>().HasMaxLength(24);
            b.Property(r => r.Comment).HasMaxLength(AnnouncementLimits.ReportCommentMax);
            // Un seul signalement ACTIF par compte et par contenu.
            b.HasIndex(r => new { r.TargetType, r.TargetId, r.ReporterId }).IsUnique().HasFilter("active");
        });

        modelBuilder.Entity<ModerationLog>(b =>
        {
            b.ToTable("moderation_actions");
            b.HasKey(m => m.Id);
            b.Property(m => m.Id).ValueGeneratedNever();
            b.Property(m => m.TargetType).HasConversion<string>().HasMaxLength(16);
            b.Property(m => m.ModeratorName).HasMaxLength(200);
            b.Property(m => m.Action).HasConversion<string>().HasMaxLength(24);
            b.Property(m => m.Reason).HasConversion<string>().HasMaxLength(24);
            b.Property(m => m.Note).HasMaxLength(500);
            b.HasIndex(m => new { m.TargetType, m.TargetId });
        });

        modelBuilder.Entity<FeedVisit>(b =>
        {
            b.ToTable("feed_visits");
            b.HasKey(v => v.UserId);
            b.Property(v => v.UserId).ValueGeneratedNever();
        });
    }

    internal static void Configure(DbContextOptionsBuilder builder, string connectionString) =>
        builder
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", Schema))
            .UseSnakeCaseNamingConvention();
}

/// <summary>Utilisé uniquement par « dotnet ef » pour générer les migrations.</summary>
internal sealed class AnnouncementsDbContextDesignFactory : IDesignTimeDbContextFactory<AnnouncementsDbContext>
{
    public AnnouncementsDbContext CreateDbContext(string[] args)
    {
        var builder = new DbContextOptionsBuilder<AnnouncementsDbContext>();
        AnnouncementsDbContext.Configure(builder, Environment.GetEnvironmentVariable("ConnectionStrings__Postgres")
            ?? "Host=localhost;Database=fsmhub;Username=fsmhub;Password=design-time-only");
        return new AnnouncementsDbContext(builder.Options);
    }
}
