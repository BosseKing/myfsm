using FsmHub.Modules.Groups.Application;
using FsmHub.Modules.Groups.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FsmHub.Modules.Groups.Infrastructure;

internal sealed class GroupsDbContext(DbContextOptions<GroupsDbContext> options) : DbContext(options), IGroupsDbContext
{
    public const string Schema = "groups";

    public DbSet<StudentGroup> Groups => Set<StudentGroup>();

    public DbSet<GroupSyncRun> SyncRuns => Set<GroupSyncRun>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfiguration(new StudentGroupConfiguration());
        modelBuilder.ApplyConfiguration(new GroupSyncRunConfiguration());
    }

    internal static void Configure(DbContextOptionsBuilder builder, string connectionString) =>
        builder
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", Schema))
            .UseSnakeCaseNamingConvention();
}

internal sealed class StudentGroupConfiguration : IEntityTypeConfiguration<StudentGroup>
{
    public void Configure(EntityTypeBuilder<StudentGroup> builder)
    {
        builder.ToTable("student_groups");
        builder.HasKey(g => g.Id);
        builder.Property(g => g.Id).ValueGeneratedNever();

        builder.Property(g => g.EdupageId).HasMaxLength(64).IsRequired();
        // EduPage recrée ses identifiants chaque année : unicité par (année, identifiant).
        // NULLS NOT DISTINCT : un import sans année reste unique par identifiant.
        builder.HasIndex(g => new { g.EdupageYear, g.EdupageId }).IsUnique().AreNullsDistinct(false);

        builder.Property(g => g.FullName).HasMaxLength(64).IsRequired();
        builder.Property(g => g.DisplayName).HasMaxLength(256);
        builder.Property(g => g.Program).HasMaxLength(16);
        builder.Property(g => g.Section).HasMaxLength(16);
        builder.Property(g => g.Level).HasColumnType("smallint");
        builder.Property(g => g.Td).HasColumnType("smallint");
        builder.Property(g => g.Tp).HasColumnType("smallint");

        builder.Ignore(g => g.IsParsed);

        // Ciblage futur : « tous les LEEA1 », « LEEA1 TD2 »…
        builder.HasIndex(g => new { g.Program, g.Level, g.Td, g.Tp });
        builder.HasIndex(g => g.IsActive).HasFilter("is_active");
    }
}

internal sealed class GroupSyncRunConfiguration : IEntityTypeConfiguration<GroupSyncRun>
{
    public void Configure(EntityTypeBuilder<GroupSyncRun> builder)
    {
        builder.ToTable("sync_runs");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Source).HasConversion<string>().HasMaxLength(16);
        builder.Property(r => r.Trigger).HasConversion<string>().HasMaxLength(16);
        builder.Property(r => r.Error).HasMaxLength(2000);
        builder.Property(r => r.TimetableId).HasMaxLength(32);
        builder.Property(r => r.UnparsedNames).HasColumnType("text[]");
        // Valeurs par défaut en base aussi (lignes écrites hors EF : scripts, tests).
        builder.Property(r => r.ReassignedGroups).HasColumnType("text[]").HasDefaultValueSql("'{}'::text[]");
        builder.Property(r => r.GroupsWithoutReplacement).HasColumnType("text[]").HasDefaultValueSql("'{}'::text[]");
        builder.Property(r => r.AcademicYearChanged).HasDefaultValue(false);
        builder.Property(r => r.StudentsFlaggedForReselection).HasDefaultValue(0);
        builder.Property(r => r.StudentsReassigned).HasDefaultValue(0);
        builder.HasIndex(r => r.FinishedAt);
    }
}

/// <summary>Utilisé uniquement par « dotnet ef » pour générer les migrations.</summary>
internal sealed class GroupsDbContextDesignFactory : IDesignTimeDbContextFactory<GroupsDbContext>
{
    public GroupsDbContext CreateDbContext(string[] args)
    {
        var builder = new DbContextOptionsBuilder<GroupsDbContext>();
        GroupsDbContext.Configure(builder, Environment.GetEnvironmentVariable("ConnectionStrings__Postgres")
            ?? "Host=localhost;Database=fsmhub;Username=fsmhub;Password=design-time-only");
        return new GroupsDbContext(builder.Options);
    }
}
