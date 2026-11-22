using FsmHub.Modules.Notifications.Application;
using FsmHub.Modules.Notifications.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FsmHub.Modules.Notifications.Infrastructure;

internal sealed class NotificationsDbContext(DbContextOptions<NotificationsDbContext> options) : DbContext(options), INotificationsDb
{
    public const string Schema = "notifications";

    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<NotificationJob> Jobs => Set<NotificationJob>();
    public DbSet<PushSubscription> Subscriptions => Set<PushSubscription>();
    public DbSet<NotificationSettings> Settings => Set<NotificationSettings>();
    public DbSet<Mute> Mutes => Set<Mute>();
    public DbSet<DeferredPush> DeferredPushes => Set<DeferredPush>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<Notification>(b =>
        {
            b.ToTable("notifications");
            b.HasKey(n => n.Id);
            b.Property(n => n.Id).ValueGeneratedNever();
            b.Property(n => n.Category).HasConversion<string>().HasMaxLength(24);
            b.Property(n => n.Kind).HasConversion<string>().HasMaxLength(32);
            b.Property(n => n.GroupKey).HasMaxLength(120);
            b.Property(n => n.SourceModule).HasMaxLength(24);
            b.Property(n => n.SourceType).HasMaxLength(24);
            b.Property(n => n.SourceId).HasMaxLength(64);
            b.Property(n => n.Url).HasMaxLength(300);
            b.Property(n => n.Params).HasConversion(JsonMap.Converter, JsonMap.Comparer).HasColumnType("jsonb");
            // Une seule notification vivante par compte et par clé de regroupement.
            b.HasIndex(n => new { n.RecipientId, n.GroupKey }).IsUnique();
            b.HasIndex(n => new { n.RecipientId, n.UpdatedAt });
            b.HasIndex(n => n.UpdatedAt);
        });

        modelBuilder.Entity<NotificationJob>(b =>
        {
            b.ToTable("jobs");
            b.HasKey(j => j.Id);
            b.Property(j => j.Id).ValueGeneratedNever();
            b.Property(j => j.EventJson).HasColumnType("jsonb");
            b.Property(j => j.ScheduleKey).HasMaxLength(120);
            b.Property(j => j.Status).HasConversion<string>().HasMaxLength(12);
            b.Property(j => j.Error).HasMaxLength(1000);
            b.HasIndex(j => j.ScheduleKey).IsUnique().HasFilter("schedule_key IS NOT NULL");
            b.HasIndex(j => new { j.Status, j.NotBefore });
        });

        modelBuilder.Entity<PushSubscription>(b =>
        {
            b.ToTable("push_subscriptions");
            b.HasKey(s => s.Id);
            b.Property(s => s.Id).ValueGeneratedNever();
            b.Property(s => s.Endpoint).HasMaxLength(1000);
            b.Property(s => s.P256dh).HasMaxLength(200);
            b.Property(s => s.Auth).HasMaxLength(100);
            b.Property(s => s.Label).HasMaxLength(120);
            b.HasIndex(s => s.Endpoint).IsUnique();
            b.HasIndex(s => s.UserId);
        });

        modelBuilder.Entity<NotificationSettings>(b =>
        {
            b.ToTable("settings");
            b.HasKey(s => s.UserId);
            b.Property(s => s.UserId).ValueGeneratedNever();
            b.Property(s => s.Modes).HasConversion(JsonMap.Converter, JsonMap.Comparer).HasColumnType("jsonb");
        });

        modelBuilder.Entity<Mute>(b =>
        {
            b.ToTable("mutes");
            b.HasKey(m => new { m.UserId, m.Key });
            b.Property(m => m.Key).HasMaxLength(60);
            b.Property(m => m.Label).HasMaxLength(120);
        });

        modelBuilder.Entity<DeferredPush>(b =>
        {
            b.ToTable("deferred_pushes");
            b.HasKey(d => d.NotificationId);
            b.Property(d => d.NotificationId).ValueGeneratedNever();
            b.HasIndex(d => d.DueAt);
        });
    }

    internal static void Configure(DbContextOptionsBuilder builder, string connectionString) =>
        builder
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", Schema))
            .UseSnakeCaseNamingConvention();
}

/// <summary>Dictionnaire texte → texte stocké en jsonb.</summary>
internal static class JsonMap
{
    public static readonly Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<Dictionary<string, string>, string> Converter = new(
        v => System.Text.Json.JsonSerializer.Serialize(v, (System.Text.Json.JsonSerializerOptions?)null),
        v => System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(v, (System.Text.Json.JsonSerializerOptions?)null) ?? new());

    public static readonly Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer<Dictionary<string, string>> Comparer = new(
        (a, b) => a!.Count == b!.Count && !a.Except(b).Any(),
        v => v.Aggregate(0, (h, kv) => HashCode.Combine(h, kv.Key, kv.Value)),
        v => new Dictionary<string, string>(v));
}

/// <summary>Utilisé uniquement par « dotnet ef » pour générer les migrations.</summary>
internal sealed class NotificationsDbContextDesignFactory : IDesignTimeDbContextFactory<NotificationsDbContext>
{
    public NotificationsDbContext CreateDbContext(string[] args)
    {
        var builder = new DbContextOptionsBuilder<NotificationsDbContext>();
        NotificationsDbContext.Configure(builder, Environment.GetEnvironmentVariable("ConnectionStrings__Postgres")
            ?? "Host=localhost;Database=fsmhub;Username=fsmhub;Password=design-time-only");
        return new NotificationsDbContext(builder.Options);
    }
}
