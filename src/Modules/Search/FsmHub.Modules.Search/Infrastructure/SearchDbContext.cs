using FsmHub.Modules.Search.Application;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FsmHub.Modules.Search.Infrastructure;

/// <summary>Schéma search : seulement le journal des plafonds atteints (jamais les termes recherchés).</summary>
internal sealed class SearchDbContext(DbContextOptions<SearchDbContext> options) : DbContext(options), ISearchDb
{
    public const string Schema = "search";

    public DbSet<PeopleLimitHit> PeopleLimits => Set<PeopleLimitHit>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.Entity<PeopleLimitHit>(b =>
        {
            b.ToTable("people_limit_hits");
            b.HasKey(h => h.Id);
            b.Property(h => h.Id).ValueGeneratedNever();
            b.HasIndex(h => new { h.UserId, h.HourStart }).IsUnique();
            b.HasIndex(h => h.HourStart);
        });
    }

    internal static void Configure(DbContextOptionsBuilder builder, string connectionString) =>
        builder
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", Schema))
            .UseSnakeCaseNamingConvention();
}

/// <summary>Utilisé uniquement par « dotnet ef » pour générer les migrations.</summary>
internal sealed class SearchDbContextDesignFactory : IDesignTimeDbContextFactory<SearchDbContext>
{
    public SearchDbContext CreateDbContext(string[] args)
    {
        var builder = new DbContextOptionsBuilder<SearchDbContext>();
        SearchDbContext.Configure(builder, Environment.GetEnvironmentVariable("ConnectionStrings__Postgres")
            ?? "Host=localhost;Database=fsmhub;Username=fsmhub;Password=design-time-only");
        return new SearchDbContext(builder.Options);
    }
}
