using FsmHub.Modules.Interactions.Application;
using FsmHub.Modules.Interactions.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FsmHub.Modules.Interactions.Infrastructure;

internal sealed class InteractionsDbContext(DbContextOptions<InteractionsDbContext> options) : DbContext(options), IInteractionsDb
{
    public const string Schema = "interactions";

    public DbSet<Comment> Comments => Set<Comment>();
    public DbSet<Report> Reports => Set<Report>();
    public DbSet<ModerationLog> Log => Set<ModerationLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<Comment>(b =>
        {
            b.ToTable("comments");
            b.HasKey(c => c.Id);
            b.Property(c => c.Id).ValueGeneratedNever();
            b.Property(c => c.Module).HasMaxLength(24);
            b.Property(c => c.ContentType).HasMaxLength(24);
            b.Property(c => c.Body).HasMaxLength(InteractionRules.CommentMax);
            b.Property(c => c.Status).HasConversion<string>().HasMaxLength(10);
            b.Property(c => c.DeletedBy).HasConversion<string>().HasMaxLength(16);
            b.Property(c => c.RemovalReason).HasMaxLength(InteractionRules.NoteMax);
            b.HasIndex(c => new { c.Module, c.ContentType, c.ContentId, c.CreatedAt });
            b.HasIndex(c => new { c.AuthorId, c.Module, c.CreatedAt });
            // File de modération : commentaires masqués ou signalés.
            b.HasIndex(c => new { c.Module, c.Status, c.ReportCount });
        });

        modelBuilder.Entity<Report>(b =>
        {
            b.ToTable("reports");
            b.HasKey(r => r.Id);
            b.Property(r => r.Id).ValueGeneratedNever();
            b.Property(r => r.Module).HasMaxLength(24);
            b.Property(r => r.TargetType).HasMaxLength(24);
            b.Property(r => r.Reason).HasConversion<string>().HasMaxLength(24);
            b.Property(r => r.Comment).HasMaxLength(InteractionRules.ReportCommentMax);
            b.HasIndex(r => new { r.Module, r.TargetType, r.TargetId, r.Active });
            // Un seul signalement actif par compte et par cible.
            b.HasIndex(r => new { r.Module, r.TargetType, r.TargetId, r.ReporterId }).IsUnique().HasFilter("active");
        });

        modelBuilder.Entity<ModerationLog>(b =>
        {
            b.ToTable("moderation_log");
            b.HasKey(l => l.Id);
            b.Property(l => l.Id).ValueGeneratedNever();
            b.Property(l => l.Module).HasMaxLength(24);
            b.Property(l => l.TargetType).HasMaxLength(24);
            b.Property(l => l.ActorName).HasMaxLength(120);
            b.Property(l => l.Action).HasMaxLength(40);
            b.Property(l => l.Reason).HasMaxLength(40);
            b.Property(l => l.Note).HasMaxLength(1000);
            b.HasIndex(l => new { l.Module, l.TargetType, l.TargetId, l.CreatedAt });
            // Trace d'un module (journal de l'administration).
            b.HasIndex(l => new { l.Module, l.CreatedAt });
        });
    }

    internal static void Configure(DbContextOptionsBuilder builder, string connectionString) =>
        builder
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", Schema))
            .UseSnakeCaseNamingConvention();
}

/// <summary>Utilisé uniquement par « dotnet ef » pour générer les migrations.</summary>
internal sealed class InteractionsDbContextDesignFactory : IDesignTimeDbContextFactory<InteractionsDbContext>
{
    public InteractionsDbContext CreateDbContext(string[] args)
    {
        var builder = new DbContextOptionsBuilder<InteractionsDbContext>();
        InteractionsDbContext.Configure(builder, Environment.GetEnvironmentVariable("ConnectionStrings__Postgres")
            ?? "Host=localhost;Database=fsmhub;Username=fsmhub;Password=design-time-only");
        return new InteractionsDbContext(builder.Options);
    }
}
