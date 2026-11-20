using FsmHub.Modules.Timetable.Application;
using FsmHub.Modules.Timetable.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FsmHub.Modules.Timetable.Infrastructure;

internal sealed class TimetableDbContext(DbContextOptions<TimetableDbContext> options) : DbContext(options)
{
    public const string Schema = "timetable";

    public DbSet<RoomRecord> Rooms => Set<RoomRecord>();
    public DbSet<RoomFavoriteRecord> RoomFavorites => Set<RoomFavoriteRecord>();
    public DbSet<RoomReportRecord> RoomReports => Set<RoomReportRecord>();
    public DbSet<ClosureRecord> Closures => Set<ClosureRecord>();
    public DbSet<TimetableVersionRecord> Versions => Set<TimetableVersionRecord>();
    public DbSet<TimetableSessionRecord> Sessions => Set<TimetableSessionRecord>();
    public DbSet<TimetableSessionClassRecord> SessionClasses => Set<TimetableSessionClassRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        RoomModel.Configure(modelBuilder);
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
