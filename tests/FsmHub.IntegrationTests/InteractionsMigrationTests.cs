using FsmHub.IntegrationTests.Infrastructure;
using FsmHub.Modules.Classroom.Infrastructure;
using FsmHub.Modules.Interactions.Domain;
using FsmHub.Modules.Interactions.Infrastructure;
using FsmHub.Modules.Network.Infrastructure;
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

    [Fact]
    public async Task Network_comments_reports_and_log_move_with_their_ids()
    {
        var cs = await CreateEmptyDatabaseAsync();
        await using var interactions = Create<InteractionsDbContext>(cs, (o, c) => InteractionsDbContext.Configure(o, c), o => new InteractionsDbContext(o));
        await using var network = Create<NetworkDbContext>(cs, (o, c) => NetworkDbContext.Configure(o, c), o => new NetworkDbContext(o));
        await interactions.Database.MigrateAsync();
        await network.GetService<IMigrator>().MigrateAsync("StorageSizes");

        var author = Guid.Parse("01a30000-0000-7000-8000-000000000100");
        var reporters = Enumerable.Range(1, 3).Select(i => Guid.Parse($"01a30000-0000-7000-8000-00000000010{i}")).ToList();
        var removed = Guid.Parse("01a30000-0000-7000-8000-000000000005");
        var postReport = Guid.Parse("01a30000-0000-7000-8000-000000000201");
        var log = Guid.Parse("01a30000-0000-7000-8000-000000000301");
#pragma warning disable EF1002
        await network.Database.ExecuteSqlRawAsync($"""
            INSERT INTO network.posts (id, author_id, body, visibility, status, comments_enabled, like_count, comment_count, report_count, created_at) VALUES
              ('{Post}', '{author}', 'Bonjour', 'Fsm', 'Visible', true, 0, 0, 1, now());
            INSERT INTO network.post_comments (id, post_id, parent_id, author_id, body, status, report_count, created_at) VALUES
              ('{Visible}', '{Post}', NULL, '{reporters[0]}', 'Salut', 'Visible', 0, now() - interval '3 hours'),
              ('{Reply}', '{Post}', '{Visible}', '{author}', 'Merci', 'Visible', 0, now() - interval '2 hours'),
              ('{Hidden}', '{Post}', NULL, '{reporters[1]}', 'Spam', 'Masque', 3, now() - interval '1 hour'),
              ('{removed}', '{Post}', NULL, '{reporters[2]}', 'Injure', 'Retire', 0, now());
            INSERT INTO network.reports (id, target_type, target_id, target_user_id, reporter_id, reason, comment, active, created_at) VALUES
              ('{postReport}', 'Publication', '{Post}', '{author}', '{reporters[0]}', 'HorsSujet', 'Pub', true, now()),
              ('01a30000-0000-7000-8000-000000000202', 'Commentaire', '{Hidden}', '{reporters[1]}', '{reporters[0]}', 'Inapproprie', NULL, true, now()),
              ('01a30000-0000-7000-8000-000000000203', 'Commentaire', '{Hidden}', '{reporters[1]}', '{reporters[2]}', 'Inapproprie', NULL, true, now()),
              ('01a30000-0000-7000-8000-000000000204', 'Commentaire', '{Hidden}', '{reporters[1]}', '{author}', 'Doublon', NULL, true, now()),
              ('01a30000-0000-7000-8000-000000000205', 'Profil', '{author}', '{author}', '{reporters[2]}', 'Inapproprie', NULL, false, now());
            INSERT INTO network.moderation_log (id, actor_id, actor_name, action, target_type, target_id, target_user_id, note, created_at) VALUES
              ('{log}', NULL, 'Automatique', 'MasquageAutomatique', 'Commentaire', '{Hidden}', '{reporters[1]}', '3 signalements', now()),
              ('01a30000-0000-7000-8000-000000000302', '{author}', 'Admin', 'Restauration', 'Publication', '{Post}', '{author}', NULL, now()),
              ('01a30000-0000-7000-8000-000000000303', '{author}', 'Admin', 'SuspensionPublication', NULL, NULL, '{reporters[2]}', 'Spam', now()),
              ('01a30000-0000-7000-8000-000000000304', '{author}', 'Admin', 'Retrait', 'Commentaire', '{removed}', '{reporters[2]}', 'Injure grave', now());
            """);
#pragma warning restore EF1002

        await network.Database.MigrateAsync();

        Assert.Empty(await network.Database.GetPendingMigrationsAsync());
        var comments = await interactions.Comments.AsNoTracking().Where(c => c.Module == "Network").OrderBy(c => c.CreatedAt).ToListAsync();
        Assert.Equal([Visible, Reply, Hidden, removed], comments.Select(c => c.Id));
        Assert.All(comments, c => Assert.Equal(("Publication", Post), (c.ContentType, c.ContentId)));
        Assert.Equal(Visible, comments[1].ParentId);
        Assert.Equal([InteractionCommentStatus.Visible, InteractionCommentStatus.Visible, InteractionCommentStatus.Masque, InteractionCommentStatus.Supprime],
            comments.Select(c => c.Status));
        // Retiré par la modération : qui et pourquoi conservés (montrés à l'auteur du commentaire).
        Assert.Equal((CommentDeletedBy.Moderation, "Injure grave"), (comments[3].DeletedBy, comments[3].RemovalReason));
        Assert.Null(comments[0].DeletedBy);
        // Signalements en attente intacts (mêmes identifiants, mêmes compteurs) ; ceux classés restent inactifs.
        var reports = await interactions.Reports.AsNoTracking().Where(r => r.Module == "Network").ToListAsync();
        Assert.Equal(5, reports.Count);
        Assert.Equal(("Publication", Post, true, "Pub"), reports.Where(r => r.Id == postReport).Select(r => (r.TargetType, r.TargetId, r.Active, r.Comment)).Single());
        Assert.Equal(3, reports.Count(r => r.Active && r.TargetType == InteractionRules.CommentType && r.TargetId == Hidden));
        Assert.False(reports.Single(r => r.TargetType == "Profil").Active);
        // Trace : mêmes identifiants, actions renommées comme celles du moteur ; suspension sur le compte.
        var entries = await interactions.Log.AsNoTracking().Where(l => l.Module == "Network").ToDictionaryAsync(l => l.Id);
        Assert.Equal((InteractionRules.CommentType, Hidden, "MasquageAutomatique"), (entries[log].TargetType, entries[log].TargetId, entries[log].Action));
        Assert.Contains(entries.Values, l => l.TargetType == "Publication" && l.Action == "Retablissement");
        Assert.Contains(entries.Values, l => l.TargetType == "Compte" && l.TargetId == reporters[2] && l.Action == "SuspensionPublication");
        // Compteur de la publication recalculé (commentaires visibles), anciennes tables supprimées.
        Assert.Equal(2, await network.Posts.Where(p => p.Id == Post).Select(p => p.CommentCount).SingleAsync());
        Assert.Equal(0, await network.Database.SqlQueryRaw<int>(
            "SELECT count(*)::int AS \"Value\" FROM information_schema.tables WHERE table_schema = 'network' AND table_name IN ('post_comments', 'reports', 'moderation_log')").SingleAsync());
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
