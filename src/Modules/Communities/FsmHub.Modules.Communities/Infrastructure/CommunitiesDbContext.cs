using FsmHub.Modules.Communities.Application;
using FsmHub.Modules.Communities.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FsmHub.Modules.Communities.Infrastructure;

internal sealed class CommunitiesDbContext(DbContextOptions<CommunitiesDbContext> options) : DbContext(options), ICommunitiesDb
{
    public const string Schema = "communities";

    public DbSet<Community> Communities => Set<Community>();
    public DbSet<CommunityPerson> People => Set<CommunityPerson>();
    public DbSet<ClubFollower> Followers => Set<ClubFollower>();
    public DbSet<Post> Posts => Set<Post>();
    public DbSet<PostMedia> Media => Set<PostMedia>();
    public DbSet<EventInterest> Interests => Set<EventInterest>();
    public DbSet<PostComment> Comments => Set<PostComment>();
    public DbSet<CommunityReport> Reports => Set<CommunityReport>();
    public DbSet<CommunityLog> Logs => Set<CommunityLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<Community>(b =>
        {
            b.ToTable("communities");
            b.HasKey(c => c.Id);
            b.Property(c => c.Id).ValueGeneratedNever();
            b.Property(c => c.Kind).HasConversion<string>().HasMaxLength(8);
            b.Property(c => c.Name).HasMaxLength(CommunityLimits.NameMax);
            b.Property(c => c.NameKey).HasMaxLength(CommunityLimits.NameMax);
            b.Property(c => c.Slug).HasMaxLength(80);
            b.Property(c => c.Description).HasMaxLength(CommunityLimits.DescriptionMax);
            b.Property(c => c.Category).HasConversion<string>().HasMaxLength(16);
            b.Property(c => c.Contact).HasMaxLength(CommunityLimits.ContactMax);
            b.Property(c => c.Visibility).HasConversion<string>().HasMaxLength(8);
            b.Property(c => c.Status).HasConversion<string>().HasMaxLength(12);
            b.Property(c => c.StatusReason).HasMaxLength(500);
            // Nom de club unique (sans accents ni casse) parmi les clubs en attente, actifs ou suspendus.
            b.HasIndex(c => c.NameKey).IsUnique().HasFilter("kind = 'Club' AND status IN ('EnAttente', 'Actif', 'Suspendu')");
            b.HasIndex(c => new { c.Kind, c.Slug });
            // Recherche globale : nom sans accents (trigrammes) et nom + description (plein texte, communities.f_unaccent).
            b.HasIndex(c => c.NameKey, "ix_communities_name_key_trgm").HasMethod("GIN").HasOperators("gin_trgm_ops");
            b.Property<NpgsqlTypes.NpgsqlTsVector>("SearchVector").HasComputedColumnSql(
                "setweight(to_tsvector('french', communities.f_unaccent(coalesce(name, ''))), 'A') || " +
                "setweight(to_tsvector('french', communities.f_unaccent(coalesce(description, ''))), 'B')", stored: true);
            b.HasIndex("SearchVector").HasMethod("GIN");
            b.HasIndex(c => new { c.Kind, c.Status });
            b.HasIndex(c => c.CreatedBy);
        });

        modelBuilder.Entity<CommunityPerson>(b =>
        {
            b.ToTable("community_people");
            b.HasKey(p => new { p.CommunityId, p.UserId });
            b.Property(p => p.Role).HasConversion<string>().HasMaxLength(12);
            b.Property(p => p.Membership).HasConversion<string>().HasMaxLength(10);
            b.Property(p => p.Position).HasMaxLength(CommunityLimits.PositionMax);
            b.HasIndex(p => new { p.UserId, p.Membership });
            b.HasIndex(p => new { p.InvitedBy, p.InvitedAt });
        });

        modelBuilder.Entity<ClubFollower>(b =>
        {
            b.ToTable("club_followers");
            b.HasKey(f => new { f.CommunityId, f.UserId });
            b.HasIndex(f => f.UserId);
        });

        modelBuilder.Entity<Post>(b =>
        {
            b.ToTable("posts");
            b.HasKey(p => p.Id);
            b.Property(p => p.Id).ValueGeneratedNever();
            b.Property(p => p.AuthorFirstName).HasMaxLength(100);
            b.Property(p => p.AuthorLastName).HasMaxLength(100);
            b.Property(p => p.AuthorRole).HasMaxLength(16);
            b.Property(p => p.Kind).HasConversion<string>().HasMaxLength(10);
            b.Property(p => p.Body).HasMaxLength(CommunityLimits.PostBodyMax);
            b.Property(p => p.VideoProvider).HasConversion<string>().HasMaxLength(10);
            b.Property(p => p.VideoRef).HasMaxLength(300);
            b.Property(p => p.EventPlace).HasMaxLength(CommunityLimits.EventPlaceMax);
            b.Property(p => p.Status).HasConversion<string>().HasMaxLength(14);
            b.HasIndex(p => new { p.CommunityId, p.Status, p.CreatedAt });
            b.HasIndex(p => new { p.AuthorId, p.CreatedAt });
            b.HasMany(p => p.Media).WithOne().HasForeignKey(m => m.PostId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PostMedia>(b =>
        {
            b.ToTable("post_media");
            b.HasKey(m => m.Id);
            b.Property(m => m.Id).ValueGeneratedNever();
            b.Property(m => m.Kind).HasConversion<string>().HasMaxLength(8);
            b.Property(m => m.StorageKey).HasMaxLength(256);
            b.Property(m => m.RawKey).HasMaxLength(256);
            b.Property(m => m.ThumbnailKey).HasMaxLength(256);
            b.Property(m => m.ContentType).HasMaxLength(64);
            b.Property(m => m.VideoState).HasConversion<string>().HasMaxLength(10);
            b.Property(m => m.Error).HasMaxLength(500);
            b.HasIndex(m => new { m.Kind, m.VideoState, m.CreatedAt });
            b.HasIndex(m => new { m.CommunityId, m.Kind });
        });

        modelBuilder.Entity<EventInterest>(b =>
        {
            b.ToTable("event_interests");
            b.HasKey(i => new { i.PostId, i.UserId });
        });

        modelBuilder.Entity<PostComment>(b =>
        {
            b.ToTable("post_comments");
            b.HasKey(c => c.Id);
            b.Property(c => c.Id).ValueGeneratedNever();
            b.Property(c => c.AuthorFirstName).HasMaxLength(100);
            b.Property(c => c.AuthorLastName).HasMaxLength(100);
            b.Property(c => c.AuthorRole).HasMaxLength(16);
            b.Property(c => c.Body).HasMaxLength(CommunityLimits.CommentMax);
            b.Property(c => c.Status).HasConversion<string>().HasMaxLength(10);
            b.HasIndex(c => new { c.PostId, c.CreatedAt });
            b.HasIndex(c => new { c.AuthorId, c.CreatedAt });
        });

        modelBuilder.Entity<CommunityReport>(b =>
        {
            b.ToTable("community_reports");
            b.HasKey(r => r.Id);
            b.Property(r => r.Id).ValueGeneratedNever();
            b.Property(r => r.TargetType).HasConversion<string>().HasMaxLength(12);
            b.Property(r => r.Reason).HasConversion<string>().HasMaxLength(24);
            b.Property(r => r.Comment).HasMaxLength(500);
            b.HasIndex(r => new { r.TargetType, r.TargetId, r.ReporterId }).IsUnique().HasFilter("active");
            b.HasIndex(r => new { r.CommunityId, r.Active });
        });

        modelBuilder.Entity<CommunityLog>(b =>
        {
            b.ToTable("community_logs");
            b.HasKey(l => l.Id);
            b.Property(l => l.Id).ValueGeneratedNever();
            b.Property(l => l.ActorName).HasMaxLength(200);
            b.Property(l => l.Action).HasConversion<string>().HasMaxLength(24);
            b.Property(l => l.Note).HasMaxLength(600);
            b.HasIndex(l => new { l.CommunityId, l.CreatedAt });
        });
    }

    internal static void Configure(DbContextOptionsBuilder builder, string connectionString) =>
        builder
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", Schema))
            .UseSnakeCaseNamingConvention();
}

/// <summary>Utilisé uniquement par « dotnet ef » pour générer les migrations.</summary>
internal sealed class CommunitiesDbContextDesignFactory : IDesignTimeDbContextFactory<CommunitiesDbContext>
{
    public CommunitiesDbContext CreateDbContext(string[] args)
    {
        var builder = new DbContextOptionsBuilder<CommunitiesDbContext>();
        CommunitiesDbContext.Configure(builder, Environment.GetEnvironmentVariable("ConnectionStrings__Postgres")
            ?? "Host=localhost;Database=fsmhub;Username=fsmhub;Password=design-time-only");
        return new CommunitiesDbContext(builder.Options);
    }
}
