using FsmHub.Modules.Network.Application;
using FsmHub.Modules.Network.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FsmHub.Modules.Network.Infrastructure;

internal sealed class NetworkDbContext(DbContextOptions<NetworkDbContext> options) : DbContext(options), INetworkDb
{
    public const string Schema = "network";

    public DbSet<Profile> Profiles => Set<Profile>();
    public DbSet<Connection> Connections => Set<Connection>();
    public DbSet<ConnectionRequest> Requests => Set<ConnectionRequest>();
    public DbSet<Block> Blocks => Set<Block>();
    public DbSet<Post> Posts => Set<Post>();
    public DbSet<PostImage> Images => Set<PostImage>();
    public DbSet<PostLike> Likes => Set<PostLike>();
    public DbSet<Comment> Comments => Set<Comment>();
    public DbSet<Report> Reports => Set<Report>();
    public DbSet<ModerationEntry> Log => Set<ModerationEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<Profile>(b =>
        {
            b.ToTable("profiles");
            b.HasKey(p => p.UserId);
            b.Property(p => p.UserId).ValueGeneratedNever();
            b.Property(p => p.Handle).HasMaxLength(NetworkLimits.HandleMax);
            b.HasIndex(p => p.Handle).IsUnique();
            b.Property(p => p.Bio).HasMaxLength(NetworkLimits.BioMax);
            b.Property(p => p.LinkedIn).HasMaxLength(NetworkLimits.LinkMax);
            b.Property(p => p.GitHub).HasMaxLength(NetworkLimits.LinkMax);
            b.Property(p => p.Website).HasMaxLength(NetworkLimits.LinkMax);
            b.Property(p => p.RequestPolicy).HasConversion<string>().HasMaxLength(32);
            b.Property(p => p.ConnectionsVisibility).HasConversion<string>().HasMaxLength(16);
            b.Property(p => p.PostingSuspensionReason).HasMaxLength(NetworkLimits.ReasonMax);
        });

        modelBuilder.Entity<Connection>(b =>
        {
            b.ToTable("connections", t => t.HasCheckConstraint("ck_connections_ordered", "user_a < user_b"));
            b.HasKey(c => new { c.UserA, c.UserB });
            b.HasIndex(c => c.UserB);
        });

        modelBuilder.Entity<ConnectionRequest>(b =>
        {
            b.ToTable("connection_requests");
            b.HasKey(r => r.Id);
            b.Property(r => r.Id).ValueGeneratedNever();
            b.Property(r => r.Message).HasMaxLength(NetworkLimits.MessageMax);
            b.Property(r => r.Status).HasConversion<string>().HasMaxLength(12);
            // Une seule demande ouverte par paire, quel que soit le sens (demandes croisées : une seule connexion).
            b.HasIndex(r => new { r.PairLow, r.PairHigh }).IsUnique().HasFilter("status IN ('EnAttente', 'Ignoree')");
            b.HasIndex(r => new { r.RecipientId, r.Status });
            b.HasIndex(r => new { r.SenderId, r.Status, r.CreatedAt });
        });

        modelBuilder.Entity<Block>(b =>
        {
            b.ToTable("blocks");
            b.HasKey(x => new { x.BlockerId, x.BlockedId });
            b.HasIndex(x => x.BlockedId);
        });

        modelBuilder.Entity<Post>(b =>
        {
            b.ToTable("posts");
            b.HasKey(p => p.Id);
            b.Property(p => p.Id).ValueGeneratedNever();
            b.Property(p => p.Body).HasMaxLength(NetworkLimits.PostBodyMax);
            b.Property(p => p.Visibility).HasConversion<string>().HasMaxLength(10);
            b.Property(p => p.VideoSource).HasMaxLength(10);
            b.Property(p => p.VideoRef).HasMaxLength(300);
            b.Property(p => p.Status).HasConversion<string>().HasMaxLength(10);
            b.HasIndex(p => new { p.Status, p.Visibility, p.CreatedAt });
            b.HasIndex(p => new { p.AuthorId, p.CreatedAt });
            b.HasMany(p => p.Images).WithOne().HasForeignKey(i => i.PostId).OnDelete(DeleteBehavior.Restrict);
            // Recherche plein texte (français, sans accents : fonction immuable network.f_unaccent créée par la migration).
            b.Property<NpgsqlTypes.NpgsqlTsVector>("SearchVector")
                .HasComputedColumnSql("to_tsvector('french', network.f_unaccent(coalesce(body, '')))", stored: true);
            b.HasIndex("SearchVector").HasMethod("GIN");
        });

        modelBuilder.Entity<PostImage>(b =>
        {
            b.ToTable("post_images");
            b.HasKey(i => i.Id);
            b.Property(i => i.Id).ValueGeneratedNever();
            b.HasIndex(i => new { i.UploadedBy, i.CreatedAt });
        });

        modelBuilder.Entity<PostLike>(b =>
        {
            b.ToTable("post_likes");
            b.HasKey(l => new { l.PostId, l.UserId });
            b.HasIndex(l => new { l.PostId, l.CreatedAt });
        });

        modelBuilder.Entity<Comment>(b =>
        {
            b.ToTable("post_comments");
            b.HasKey(c => c.Id);
            b.Property(c => c.Id).ValueGeneratedNever();
            b.Property(c => c.Body).HasMaxLength(NetworkLimits.CommentMax);
            b.Property(c => c.Status).HasConversion<string>().HasMaxLength(10);
            b.HasIndex(c => new { c.PostId, c.CreatedAt });
            b.HasIndex(c => new { c.AuthorId, c.CreatedAt });
        });

        modelBuilder.Entity<Report>(b =>
        {
            b.ToTable("reports");
            b.HasKey(r => r.Id);
            b.Property(r => r.Id).ValueGeneratedNever();
            b.Property(r => r.TargetType).HasConversion<string>().HasMaxLength(12);
            b.Property(r => r.Reason).HasConversion<string>().HasMaxLength(24);
            b.Property(r => r.Comment).HasMaxLength(NetworkLimits.ReasonMax);
            b.HasIndex(r => new { r.TargetType, r.TargetId, r.ReporterId }).IsUnique().HasFilter("active");
            b.HasIndex(r => new { r.Active, r.CreatedAt });
        });

        modelBuilder.Entity<ModerationEntry>(b =>
        {
            b.ToTable("moderation_log");
            b.HasKey(l => l.Id);
            b.Property(l => l.Id).ValueGeneratedNever();
            b.Property(l => l.ActorName).HasMaxLength(200);
            b.Property(l => l.Action).HasConversion<string>().HasMaxLength(24);
            b.Property(l => l.TargetType).HasConversion<string>().HasMaxLength(12);
            b.Property(l => l.Note).HasMaxLength(NetworkLimits.ReasonMax + 100);
            b.HasIndex(l => new { l.TargetUserId, l.CreatedAt });
            b.HasIndex(l => l.CreatedAt);
        });
    }

    internal static void Configure(DbContextOptionsBuilder builder, string connectionString) =>
        builder
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", Schema))
            .UseSnakeCaseNamingConvention();
}

/// <summary>Utilisé uniquement par « dotnet ef » pour générer les migrations.</summary>
internal sealed class NetworkDbContextDesignFactory : IDesignTimeDbContextFactory<NetworkDbContext>
{
    public NetworkDbContext CreateDbContext(string[] args)
    {
        var builder = new DbContextOptionsBuilder<NetworkDbContext>();
        NetworkDbContext.Configure(builder, Environment.GetEnvironmentVariable("ConnectionStrings__Postgres")
            ?? "Host=localhost;Database=fsmhub;Username=fsmhub;Password=design-time-only");
        return new NetworkDbContext(builder.Options);
    }
}
