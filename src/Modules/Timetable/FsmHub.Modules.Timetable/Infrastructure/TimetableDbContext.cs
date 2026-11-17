using System.Text.Json;
using FsmHub.Modules.Timetable.Application;
using FsmHub.Modules.Timetable.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Caching.Memory;

namespace FsmHub.Modules.Timetable.Infrastructure;

/// <summary>Instantané stocké en jsonb (structure libre, lu en entier).</summary>
internal sealed class RoomOccupancySnapshotRecord
{
    public Guid Id { get; set; }
    public DateTimeOffset FetchedAt { get; set; }
    public int? EdupageYear { get; set; }
    public string TimetableNumber { get; set; } = string.Empty;
    public string Payload { get; set; } = string.Empty;
}

internal sealed class TimetableDbContext(DbContextOptions<TimetableDbContext> options) : DbContext(options)
{
    public const string Schema = "timetable";

    public DbSet<RoomOccupancySnapshotRecord> RoomOccupancySnapshots => Set<RoomOccupancySnapshotRecord>();
    public DbSet<TimetableVersionRecord> Versions => Set<TimetableVersionRecord>();
    public DbSet<TimetableSessionRecord> Sessions => Set<TimetableSessionRecord>();
    public DbSet<TimetableSessionClassRecord> SessionClasses => Set<TimetableSessionClassRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.Entity<RoomOccupancySnapshotRecord>(b =>
        {
            b.ToTable("room_occupancy_snapshots");
            b.HasKey(s => s.Id);
            b.Property(s => s.Id).ValueGeneratedNever();
            b.Property(s => s.TimetableNumber).HasMaxLength(32);
            b.Property(s => s.Payload).HasColumnType("jsonb");
            b.HasIndex(s => s.FetchedAt);
        });

        ClassTimetableModel.Configure(modelBuilder);
    }

    internal static void Configure(DbContextOptionsBuilder builder, string connectionString) =>
        builder
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", Schema))
            .UseSnakeCaseNamingConvention();
}

/// <summary>Utilisé uniquement par « dotnet ef » pour générer les migrations.</summary>
internal sealed class TimetableDbContextDesignFactory : IDesignTimeDbContextFactory<TimetableDbContext>
{
    public TimetableDbContext CreateDbContext(string[] args)
    {
        var builder = new DbContextOptionsBuilder<TimetableDbContext>();
        TimetableDbContext.Configure(builder, Environment.GetEnvironmentVariable("ConnectionStrings__Postgres")
            ?? "Host=localhost;Database=fsmhub;Username=fsmhub;Password=design-time-only");
        return new TimetableDbContext(builder.Options);
    }
}

/// <summary>Garde les 10 derniers instantanés ; le plus récent est mis en cache mémoire (désérialisé une fois).</summary>
internal sealed class RoomOccupancyStore(TimetableDbContext db, IMemoryCache cache, TimeProvider clock) : IRoomOccupancyStore
{
    private const int Keep = 10;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task SaveAsync(RoomOccupancySnapshot snapshot, CancellationToken cancellationToken)
    {
        db.RoomOccupancySnapshots.Add(new RoomOccupancySnapshotRecord
        {
            Id = Guid.CreateVersion7(clock.GetUtcNow()),
            FetchedAt = snapshot.FetchedAt,
            EdupageYear = snapshot.EdupageYear,
            TimetableNumber = snapshot.TimetableNumber,
            Payload = JsonSerializer.Serialize(snapshot, Json),
        });
        await db.SaveChangesAsync(cancellationToken);

        var obsolete = await db.RoomOccupancySnapshots.OrderByDescending(s => s.FetchedAt).Skip(Keep).Select(s => s.Id).ToListAsync(cancellationToken);
        if (obsolete.Count > 0)
        {
            await db.RoomOccupancySnapshots.Where(s => obsolete.Contains(s.Id)).ExecuteDeleteAsync(cancellationToken);
        }
    }

    public async Task<RoomOccupancySnapshot?> GetLatestAsync(CancellationToken cancellationToken)
    {
        var latestId = await db.RoomOccupancySnapshots.OrderByDescending(s => s.FetchedAt).Select(s => (Guid?)s.Id).FirstOrDefaultAsync(cancellationToken);
        if (latestId is null)
        {
            return null;
        }

        return await cache.GetOrCreateAsync($"room-occupancy:{latestId}", async entry =>
        {
            entry.SlidingExpiration = TimeSpan.FromHours(6);
            var payload = await db.RoomOccupancySnapshots.Where(s => s.Id == latestId).Select(s => s.Payload).SingleAsync(cancellationToken);
            return JsonSerializer.Deserialize<RoomOccupancySnapshot>(payload, Json);
        });
    }
}
