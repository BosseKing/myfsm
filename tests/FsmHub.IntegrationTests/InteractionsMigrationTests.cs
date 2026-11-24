using FsmHub.IntegrationTests.Infrastructure;
using FsmHub.Modules.Classroom.Infrastructure;
using FsmHub.Modules.Interactions.Domain;
using FsmHub.Modules.Interactions.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace FsmHub.IntegrationTests;

/// <summary>
/// Migration vers le moteur d'interactions sur une base qui contient DÉJÀ des commentaires et des signalements
/// (cas de la production) : identifiants conservés, signalements en attente et file de modération intacts,
/// anciennes tables supprimées.
/// </summary>
[Collection(EduPageCollection.Name)]
public sealed class InteractionsMigrationTests(EduPageApiFactory factory)
{
    private static readonly Guid Post = Guid.Parse("01a20000-0000-7000-8000-000000000001");
    private static readonly Guid Visible = Guid.Parse("01a20000-0000-7000-8000-000000000002");
    private static readonly Guid Reply = Guid.Parse("01a20000-0000-7000-8000-000000000003");
    private static readonly Guid Hidden = Guid.Parse("01a20000-0000-7000-8000-000000000004");

    [Fact]
    public async Task Classroom_comments_and_reports_move_with_their_ids()
    {
        var cs = await CreateEmptyDatabaseAsync();
        await using var interactions = Create<InteractionsDbContext>(cs, (o, c) => InteractionsDbContext.Configure(o, c), o => new InteractionsDbContext(o));
        await using var classroom = Create<ClassroomDbContext>(cs, (o, c) => ClassroomDbContext.Configure(o, c), o => new ClassroomDbContext(o));
        await interactions.Database.MigrateAsync();
        await classroom.GetService<IMigrator>().MigrateAsync("InitialClassroom");

        var reporters = Enumerable.Range(1, 3).Select(i => Guid.Parse($"01a20000-0000-7000-8000-00000000010{i}")).ToList();
        // Identifiants constants du test (aucune donnée extérieure dans le SQL).
#pragma warning disable EF1002
        await classroom.Database.ExecuteSqlRawAsync($"""
            INSERT INTO classroom.post_comments (id, post_id, course_id, author_id, parent_id, body, status, report_count, created_at) VALUES
              ('{Visible}', '{Post}', '{Post}', '{reporters[0]}', NULL, 'Merci !', 'Visible', 1, now() - interval '2 hours'),
              ('{Reply}', '{Post}', '{Post}', '{reporters[1]}', '{Visible}', 'Avec plaisir', 'Visible', 0, now() - interval '1 hour'),
              ('{Hidden}', '{Post}', '{Post}', '{reporters[2]}', NULL, 'Hors sujet', 'Masque', 3, now());
            INSERT INTO classroom.comment_reports (comment_id, reporter_id, reason, created_at) VALUES
              ('{Visible}', '{reporters[1]}', 'HorsSujet', now()),
              ('{Hidden}', '{reporters[0]}', 'Inapproprie', now()),
              ('{Hidden}', '{reporters[1]}', 'Inapproprie', now()),
              ('{Hidden}', '{Post}', 'Doublon', now());
            """);
#pragma warning restore EF1002

        await classroom.Database.MigrateAsync();

        Assert.Empty(await classroom.Database.GetPendingMigrationsAsync());
        var comments = await interactions.Comments.AsNoTracking().OrderBy(c => c.CreatedAt).ToListAsync();
        Assert.Equal([Visible, Reply, Hidden], comments.Select(c => c.Id));
        Assert.All(comments, c => Assert.Equal(("Classroom", "Post", Post), (c.Module, c.ContentType, c.ContentId)));
        Assert.Equal(Visible, comments[1].ParentId);
        Assert.Equal(InteractionCommentStatus.Masque, comments[2].Status);
        Assert.Equal(3, comments[2].ReportCount);
        // Signalements en attente intacts : mêmes éléments, mêmes compteurs.
        var reports = await interactions.Reports.AsNoTracking().Where(r => r.Active).ToListAsync();
        Assert.Equal(1, reports.Count(r => r.TargetId == Visible));
        Assert.Equal(3, reports.Count(r => r.TargetId == Hidden));
        Assert.All(reports, r => Assert.Equal(("Classroom", InteractionRules.CommentType), (r.Module, r.TargetType)));
        // Anciennes tables supprimées.
        Assert.Equal(0, await classroom.Database.SqlQueryRaw<int>(
            "SELECT count(*)::int AS \"Value\" FROM information_schema.tables WHERE table_schema = 'classroom' AND table_name IN ('post_comments', 'comment_reports')").SingleAsync());
    }

    private static T Create<T>(string cs, Action<DbContextOptionsBuilder, string> configure, Func<DbContextOptions<T>, T> build)
        where T : DbContext
    {
        var options = new DbContextOptionsBuilder<T>();
        configure(options, cs);
        return build(options.Options);
    }

    private async Task<string> CreateEmptyDatabaseAsync()
    {
        var name = $"interactions_{Guid.NewGuid():N}";
        await using (var admin = new NpgsqlConnection(factory.PostgresConnectionString))
        {
            await admin.OpenAsync();
            await using var create = new NpgsqlCommand($"CREATE DATABASE {name}", admin);
            await create.ExecuteNonQueryAsync();
        }

        return new NpgsqlConnectionStringBuilder(factory.PostgresConnectionString) { Database = name }.ConnectionString;
    }
}
