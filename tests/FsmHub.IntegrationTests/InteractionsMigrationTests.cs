using FsmHub.IntegrationTests.Infrastructure;
using FsmHub.Modules.Classroom.Infrastructure;
using FsmHub.Modules.Communities.Infrastructure;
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

    [Fact]
    public async Task Community_comments_reports_and_escalations_move_with_their_ids()
    {
        var cs = await CreateEmptyDatabaseAsync();
        await using var interactions = Create<InteractionsDbContext>(cs, (o, c) => InteractionsDbContext.Configure(o, c), o => new InteractionsDbContext(o));
        await using var communities = Create<CommunitiesDbContext>(cs, (o, c) => CommunitiesDbContext.Configure(o, c), o => new CommunitiesDbContext(o));
        await interactions.Database.MigrateAsync();
        await communities.GetService<IMigrator>().MigrateAsync("ThumbnailSizes");

        var group = Guid.Parse("01a40000-0000-7000-8000-000000000001");
        var author = Guid.Parse("01a40000-0000-7000-8000-000000000100");
        var u = Enumerable.Range(1, 3).Select(i => Guid.Parse($"01a40000-0000-7000-8000-00000000010{i}")).ToList();
        var removed = Guid.Parse("01a40000-0000-7000-8000-000000000005");
#pragma warning disable EF1002
        await communities.Database.ExecuteSqlRawAsync($"""
            INSERT INTO communities.communities (id, kind, name, name_key, slug, description, status, created_by, video_quota_bytes, video_used_bytes,
                follower_count, member_count, created_at, updated_at, files_purged) VALUES
              ('{group}', 'Groupe', 'Révisions', 'revisions', 'revisions', '', 'Actif', '{author}', 0, 0, 0, 3, now(), now(), false);
            INSERT INTO communities.posts (id, community_id, author_id, author_first_name, author_last_name, author_role, kind, body, status,
                interested_count, comment_count, report_count, created_at, updated_at) VALUES
              ('{Post}', '{group}', '{author}', 'Nour', 'Zeroual', 'Etudiant', 'Texte', 'Qui vient ?', 'Visible', 0, 0, 1, now(), now());
            INSERT INTO communities.post_comments (id, post_id, parent_id, community_id, author_id, author_first_name, author_last_name, author_role,
                body, status, report_count, created_at, updated_at) VALUES
              ('{Visible}', '{Post}', NULL, '{group}', '{u[0]}', 'A', 'B', 'Etudiant', 'Moi', 'Visible', 1, now() - interval '3 hours', now()),
              ('{Reply}', '{Post}', '{Visible}', '{group}', '{author}', 'N', 'Z', 'Etudiant', 'Super', 'Visible', 0, now() - interval '2 hours', now()),
              ('{Hidden}', '{Post}', NULL, '{group}', '{u[1]}', 'C', 'D', 'Etudiant', 'Spam', 'Masque', 3, now() - interval '1 hour', now()),
              ('{removed}', '{Post}', NULL, '{group}', '{u[2]}', 'E', 'F', 'Etudiant', 'Insulte', 'Retire', 0, now(), now());
            INSERT INTO communities.community_reports (id, community_id, target_type, target_id, reporter_id, reason, comment, created_at, active, escalated_at) VALUES
              ('01a40000-0000-7000-8000-000000000201', '{group}', 'Publication', '{Post}', '{u[0]}', 'HorsSujet', 'Pub', now() - interval '4 days', true, now() - interval '1 day'),
              ('01a40000-0000-7000-8000-000000000202', '{group}', 'Commentaire', '{Visible}', '{u[1]}', 'Inapproprie', NULL, now(), true, NULL),
              ('01a40000-0000-7000-8000-000000000203', '{group}', 'Commentaire', '{Hidden}', '{u[0]}', 'Inapproprie', NULL, now(), true, NULL),
              ('01a40000-0000-7000-8000-000000000204', '{group}', 'Commentaire', '{Hidden}', '{u[2]}', 'Inapproprie', NULL, now(), true, NULL),
              ('01a40000-0000-7000-8000-000000000205', '{group}', 'Commentaire', '{Hidden}', '{author}', 'Doublon', NULL, now(), true, NULL);
            INSERT INTO communities.community_logs (id, community_id, target_id, actor_id, actor_name, action, note, created_at) VALUES
              ('01a40000-0000-7000-8000-000000000301', '{group}', '{removed}', '{author}', 'Nour Zeroual (gestion)', 'Retrait', 'Insulte grave', now()),
              ('01a40000-0000-7000-8000-000000000302', '{group}', NULL, '{author}', 'Nour Zeroual', 'ChangementRole', NULL, now());
            """);
#pragma warning restore EF1002

        await communities.Database.MigrateAsync();

        Assert.Empty(await communities.Database.GetPendingMigrationsAsync());
        var comments = await interactions.Comments.AsNoTracking().Where(c => c.Module == "Communities").OrderBy(c => c.CreatedAt).ToListAsync();
        Assert.Equal([Visible, Reply, Hidden, removed], comments.Select(c => c.Id));
        Assert.All(comments, c => Assert.Equal(("Post", Post), (c.ContentType, c.ContentId)));
        Assert.Equal((InteractionCommentStatus.Supprime, CommentDeletedBy.Moderation, "Insulte grave"), (comments[3].Status, comments[3].DeletedBy, comments[3].RemovalReason));
        Assert.Equal(InteractionCommentStatus.Masque, comments[2].Status);
        // Signalements en attente intacts, mêmes identifiants ; la transmission à l'administration est tracée.
        var reports = await interactions.Reports.AsNoTracking().Where(r => r.Module == "Communities" && r.Active).ToListAsync();
        Assert.Equal(5, reports.Count);
        Assert.Equal(3, reports.Count(r => r.TargetType == "Comment" && r.TargetId == Hidden));
        Assert.Contains(reports, r => r.Id == Guid.Parse("01a40000-0000-7000-8000-000000000201") && r.TargetType == "Post");
        Assert.True(await communities.Logs.AnyAsync(l => l.TargetId == Post && l.Action == FsmHub.Modules.Communities.Domain.CommunityAction.Escalade));
        // Historique de la communauté conservé ; trace de modération recopiée dans le moteur.
        Assert.Equal(3, await communities.Logs.CountAsync());
        Assert.True(await interactions.Log.AnyAsync(l => l.Module == "Communities" && l.TargetId == removed && l.TargetType == "Comment" && l.Action == "Retrait"));
        Assert.Equal(2, await communities.Posts.Where(p => p.Id == Post).Select(p => p.CommentCount).SingleAsync());
        Assert.Equal(0, await communities.Database.SqlQueryRaw<int>(
            "SELECT count(*)::int AS \"Value\" FROM information_schema.tables WHERE table_schema = 'communities' AND table_name IN ('post_comments', 'community_reports')").SingleAsync());
    }

    [Fact]
    public async Task Announcement_comments_reports_and_log_move_with_their_ids()
    {
        var cs = await CreateEmptyDatabaseAsync();
        await using var interactions = Create<InteractionsDbContext>(cs, (o, c) => InteractionsDbContext.Configure(o, c), o => new InteractionsDbContext(o));
        await using var announcements = Create<FsmHub.Modules.Announcements.Infrastructure.AnnouncementsDbContext>(cs,
            (o, c) => FsmHub.Modules.Announcements.Infrastructure.AnnouncementsDbContext.Configure(o, c), o => new FsmHub.Modules.Announcements.Infrastructure.AnnouncementsDbContext(o));
        await interactions.Database.MigrateAsync();
        await announcements.GetService<IMigrator>().MigrateAsync("AnnouncementSearch");

        var author = Guid.Parse("01a50000-0000-7000-8000-000000000100");
        var u = Enumerable.Range(1, 3).Select(i => Guid.Parse($"01a50000-0000-7000-8000-00000000010{i}")).ToList();
        var byAuthor = Guid.Parse("01a50000-0000-7000-8000-000000000005");
        var removed = Guid.Parse("01a50000-0000-7000-8000-000000000006");
#pragma warning disable EF1002
        await announcements.Database.ExecuteSqlRawAsync($"""
            INSERT INTO announcements.announcements (id, author_id, author_first_name, author_last_name, author_role, title, body, category, is_important,
                comments_enabled, status, report_count, comment_count, created_at, updated_at) VALUES
              ('{Post}', '{author}', 'Amel', 'Prof', 'Enseignant', 'Examen', 'Salle 102', 'Examen', false, true, 'Visible', 2, 0, now(), now());
            INSERT INTO announcements.comments (id, announcement_id, parent_id, author_id, author_first_name, author_last_name, author_role, author_program, author_level,
                body, status, report_count, created_at, updated_at) VALUES
              ('{Visible}', '{Post}', NULL, '{u[0]}', 'A', 'B', 'Etudiant', 'LEEA', 1, 'Quelle heure ?', 'Visible', 0, now() - interval '4 hours', now()),
              ('{Reply}', '{Post}', '{Visible}', '{author}', 'Amel', 'Prof', 'Enseignant', NULL, NULL, '9 h', 'Visible', 0, now() - interval '3 hours', now()),
              ('{Hidden}', '{Post}', NULL, '{u[1]}', 'C', 'D', 'Etudiant', 'LEEA', 1, 'Spam', 'Masque', 3, now() - interval '2 hours', now()),
              ('{byAuthor}', '{Post}', NULL, '{u[2]}', 'E', 'F', 'Etudiant', 'LEEA', 1, 'Hors sujet', 'SupprimeParAuteurAnnonce', 0, now() - interval '1 hour', now()),
              ('{removed}', '{Post}', NULL, '{u[2]}', 'E', 'F', 'Etudiant', 'LEEA', 1, 'Insulte', 'Retire', 0, now(), now());
            INSERT INTO announcements.content_reports (id, target_type, target_id, reporter_id, reason, comment, created_at, active) VALUES
              ('01a50000-0000-7000-8000-000000000201', 'Annonce', '{Post}', '{u[0]}', 'HorsSujet', 'Pas officiel', now(), true),
              ('01a50000-0000-7000-8000-000000000202', 'Annonce', '{Post}', '{u[1]}', 'HorsSujet', NULL, now(), true),
              ('01a50000-0000-7000-8000-000000000203', 'Commentaire', '{Hidden}', '{u[0]}', 'Inapproprie', NULL, now(), true);
            INSERT INTO announcements.moderation_actions (id, target_type, target_id, moderator_id, moderator_name, action, reason, note, created_at) VALUES
              ('01a50000-0000-7000-8000-000000000301', 'Commentaire', '{removed}', '{author}', 'Karim D. (délégué)', 'Retrait', 'Inapproprie', 'Propos insultants', now()),
              ('01a50000-0000-7000-8000-000000000302', 'Commentaire', '{byAuthor}', '{author}', 'Amel Prof', 'SuppressionParAuteur', NULL, NULL, now());
            """);
#pragma warning restore EF1002

        await announcements.Database.MigrateAsync();

        Assert.Empty(await announcements.Database.GetPendingMigrationsAsync());
        var comments = await interactions.Comments.AsNoTracking().Where(c => c.Module == "Announcements").OrderBy(c => c.CreatedAt).ToListAsync();
        Assert.Equal([Visible, Reply, Hidden, byAuthor, removed], comments.Select(c => c.Id));
        Assert.All(comments, c => Assert.Equal(("Annonce", Post), (c.ContentType, c.ContentId)));
        Assert.Equal((InteractionCommentStatus.Supprime, CommentDeletedBy.AuteurContenu), (comments[3].Status, comments[3].DeletedBy));
        Assert.Equal((CommentDeletedBy.Moderation, "Propos insultants"), (comments[4].DeletedBy, comments[4].RemovalReason));
        // Signalements en attente intacts (annonce : jamais masquée), trace recopiée avec les actions du moteur.
        var reports = await interactions.Reports.AsNoTracking().Where(r => r.Module == "Announcements" && r.Active).ToListAsync();
        Assert.Equal(2, reports.Count(r => r.TargetType == "Annonce" && r.TargetId == Post));
        Assert.Equal(1, reports.Count(r => r.TargetType == "Comment" && r.TargetId == Hidden));
        Assert.Equal(["Retrait", "Suppression"], await interactions.Log.Where(l => l.Module == "Announcements").OrderBy(l => l.Id).Select(l => l.Action).ToListAsync());
        Assert.Equal(2, await announcements.Announcements.Where(a => a.Id == Post).Select(a => a.CommentCount).SingleAsync());
        Assert.Equal(0, await announcements.Database.SqlQueryRaw<int>(
            "SELECT count(*)::int AS \"Value\" FROM information_schema.tables WHERE table_schema = 'announcements' AND table_name IN ('comments', 'content_reports', 'moderation_actions')").SingleAsync());
    }

    [Fact]
    public async Task Resource_reports_and_log_move_with_their_ids()
    {
        var cs = await CreateEmptyDatabaseAsync();
        await using var interactions = Create<InteractionsDbContext>(cs, (o, c) => InteractionsDbContext.Configure(o, c), o => new InteractionsDbContext(o));
        await using var resources = Create<FsmHub.Modules.Resources.Infrastructure.ResourcesDbContext>(cs,
            (o, c) => FsmHub.Modules.Resources.Infrastructure.ResourcesDbContext.Configure(o, c), o => new FsmHub.Modules.Resources.Infrastructure.ResourcesDbContext(o));
        await interactions.Database.MigrateAsync();
        await resources.GetService<IMigrator>().MigrateAsync("InitialResources");

        var file = Guid.Parse("01a60000-0000-7000-8000-000000000001");
        var restored = Guid.Parse("01a60000-0000-7000-8000-000000000002");
        var uploader = Guid.Parse("01a60000-0000-7000-8000-000000000100");
        var u = Enumerable.Range(1, 3).Select(i => Guid.Parse($"01a60000-0000-7000-8000-00000000010{i}")).ToList();
#pragma warning disable EF1002
        await resources.Database.ExecuteSqlRawAsync($"""
            INSERT INTO resources.stored_files (id, sha256, kind, content_type, size_bytes, storage_key, original_name, uploaded_by, created_at, attached, blocked, blob_deleted)
              VALUES ('{file}', 'abc', 'Pdf', 'application/pdf', 10, 'k', 'a.pdf', '{uploader}', now(), true, false, false);
            INSERT INTO resources.resources (id, program, level, subject_key, subject_name, type, title, file_id, uploader_id, uploader_first_name, uploader_last_name,
                uploaded_as_teacher, anonymous, status, download_count, report_count, created_at, updated_at) VALUES
              ('{Post}', 'LEEA', 1, 'ana', 'Analyse', 'Cours', 'Livre scanné', '{file}', '{uploader}', 'A', 'B', false, false, 'Masquee', 0, 3, now(), now()),
              ('{restored}', 'LEEA', 1, 'ana', 'Analyse', 'Cours', 'Résumé', '{file}', '{uploader}', 'A', 'B', false, false, 'Visible', 0, 0, now(), now());
            INSERT INTO resources.resource_reports (id, resource_id, reporter_id, reason, comment, created_at, active) VALUES
              ('01a60000-0000-7000-8000-000000000201', '{Post}', '{u[0]}', 'ContenuProtege', 'Livre', now(), true),
              ('01a60000-0000-7000-8000-000000000202', '{Post}', '{u[1]}', 'ContenuProtege', NULL, now(), true),
              ('01a60000-0000-7000-8000-000000000203', '{Post}', '{u[2]}', 'ContenuProtege', NULL, now(), true),
              ('01a60000-0000-7000-8000-000000000204', '{restored}', '{u[0]}', 'Doublon', NULL, now() - interval '1 day', false);
            INSERT INTO resources.moderation_actions (id, resource_id, moderator_id, moderator_name, action, reason, note, created_at) VALUES
              ('01a60000-0000-7000-8000-000000000301', '{Post}', NULL, 'Automatique', 'MasquageAutomatique', NULL, '3 signalements', now()),
              ('01a60000-0000-7000-8000-000000000302', '{restored}', '{u[1]}', 'Karim D. (délégué)', 'Restauration', NULL, 'RAS', now());
            """);
#pragma warning restore EF1002

        await resources.Database.MigrateAsync();

        Assert.Empty(await resources.Database.GetPendingMigrationsAsync());
        var reports = await interactions.Reports.AsNoTracking().Where(r => r.Module == "Resources").ToListAsync();
        Assert.Equal(4, reports.Count);
        Assert.Equal(3, reports.Count(r => r.Active && r.TargetType == "Ressource" && r.TargetId == Post));
        Assert.Contains(reports, r => r.Id == Guid.Parse("01a60000-0000-7000-8000-000000000201") && r.Comment == "Livre");
        var log = await interactions.Log.AsNoTracking().Where(l => l.Module == "Resources").ToDictionaryAsync(l => l.TargetId, l => l.Action);
        Assert.Equal(("MasquageAutomatique", "SignalementsRejetes"), (log[Post], log[restored]));
        Assert.Equal(0, await resources.Database.SqlQueryRaw<int>(
            "SELECT count(*)::int AS \"Value\" FROM information_schema.tables WHERE table_schema = 'resources' AND table_name IN ('resource_reports', 'moderation_actions')").SingleAsync());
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
