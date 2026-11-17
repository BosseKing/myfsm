using FsmHub.IntegrationTests.Infrastructure;
using FsmHub.Modules.Groups.Infrastructure;
using FsmHub.Modules.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace FsmHub.IntegrationTests;

/// <summary>
/// Les migrations doivent s'appliquer sur une base qui contient DÉJÀ des données (cas de la
/// production), pas seulement sur une base vide. Régression : colonnes text[] NOT NULL ajoutées
/// sans valeur par défaut à groups.sync_runs.
/// </summary>
[Collection(EduPageCollection.Name)]
public sealed class MigrationUpgradeTests(EduPageApiFactory factory)
{
    [Fact]
    public async Task Migrations_apply_on_a_database_with_existing_rows()
    {
        var connectionString = await CreateEmptyDatabaseAsync();

        await using var groups = CreateGroups(connectionString);
        await using var identity = CreateIdentity(connectionString);

        // 1. Schéma de la première version, avec des données.
        await groups.GetService<IMigrator>().MigrateAsync("EduPageSync");
        await identity.GetService<IMigrator>().MigrateAsync("InitialIdentity");
        await groups.Database.ExecuteSqlRawAsync("""
            INSERT INTO groups.student_groups (id, edupage_year, edupage_id, full_name, is_active, created_at, updated_at, last_synced_at)
            VALUES ('01a1e5e2-0000-7000-8000-000000000001', 2026, '-1', 'LEEA1ATD1TP1', true, now(), now(), now());
            INSERT INTO groups.sync_runs (id, started_at, finished_at, source, trigger, succeeded, guard_triggered, received, active_before,
                created, updated, reactivated, deactivated, unchanged, unparsed_names)
            VALUES ('01a1e5e2-0000-7000-8000-000000000002', now(), now(), 'EduPage', 'Scheduled', true, false, 1, 0, 1, 0, 0, 0, 0, ARRAY[]::text[]);
            """);
        await identity.Database.ExecuteSqlRawAsync("""
            INSERT INTO identity.users (id, first_name, last_name, email, password_hash, role, status, group_id, must_reselect_group, created_at, updated_at)
            VALUES ('01a1e5e2-0000-7000-8000-000000000003', 'Sami', 'T', 'sami@example.com', 'x', 'Etudiant', 'Active',
                '01a1e5e2-0000-7000-8000-000000000001', false, now(), now());
            """);

        // 2. Mise à jour vers la dernière version : ne doit pas échouer.
        await groups.Database.MigrateAsync();
        await identity.Database.MigrateAsync();

        Assert.Empty(await groups.Database.GetPendingMigrationsAsync());
        Assert.Empty(await identity.Database.GetPendingMigrationsAsync());
        var run = await groups.SyncRuns.SingleAsync();
        Assert.Empty(run.ReassignedGroups);
        Assert.Empty(run.GroupsWithoutReplacement);
        Assert.False((await identity.Users.SingleAsync()).MustChangePassword);
    }

    private async Task<string> CreateEmptyDatabaseAsync()
    {
        var name = $"upgrade_{Guid.NewGuid():N}";
        await using (var admin = new NpgsqlConnection(factory.PostgresConnectionString))
        {
            await admin.OpenAsync();
            await using var create = new NpgsqlCommand($"CREATE DATABASE {name}", admin);
            await create.ExecuteNonQueryAsync();
        }

        return new NpgsqlConnectionStringBuilder(factory.PostgresConnectionString) { Database = name }.ConnectionString;
    }

    private static GroupsDbContext CreateGroups(string connectionString)
    {
        var options = new DbContextOptionsBuilder<GroupsDbContext>();
        GroupsDbContext.Configure(options, connectionString);
        return new GroupsDbContext(options.Options);
    }

    private static IdentityDbContext CreateIdentity(string connectionString)
    {
        var options = new DbContextOptionsBuilder<IdentityDbContext>();
        IdentityDbContext.Configure(options, connectionString);
        return new IdentityDbContext(options.Options);
    }
}
