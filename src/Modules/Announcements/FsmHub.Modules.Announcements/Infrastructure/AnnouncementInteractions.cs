using FsmHub.Modules.Announcements.Application;
using FsmHub.Modules.Announcements.Domain;
using FsmHub.Modules.Groups.Contracts;
using FsmHub.Modules.Identity.Contracts;
using FsmHub.Modules.Interactions.Contracts;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Announcements.Infrastructure;

/// <summary>
/// Droits des annonces pour le moteur d'interactions. Voir = annonce lisible (ciblée, la mienne, ou administration) ;
/// commenter = en ligne et commentaires ouverts ; l'auteur de l'annonce supprime les commentaires ; l'administration
/// modère tout ; le délégué modère les commentaires des étudiants de sa filière et de son niveau (sous les annonces
/// qu'il peut lire). Une annonce n'est JAMAIS masquée automatiquement : ses signalements vont à l'administration.
/// </summary>
internal sealed class AnnouncementInteractions(
    AnnouncementsDbContext db,
    AnnouncementService announcements,
    AnnouncementNotifications notifications,
    IUserDirectory users,
    IGroupLookup groups,
    IInteractions interactions,
    TimeProvider clock) : IInteractionModule
{
    public string Module => AnnouncementContent.Module;

    public async Task<IReadOnlyDictionary<ContentRef, ContentAccess>> AccessAsync(Guid viewerId, IReadOnlyCollection<ContentRef> contents, CancellationToken cancellationToken = default)
    {
        var result = new Dictionary<ContentRef, ContentAccess>();
        var ids = contents.Where(c => c.Type == AnnouncementContent.Type).Select(c => c.Id).Distinct().ToList();
        if (ids.Count == 0 || await CallerAsync(viewerId, cancellationToken) is not { } caller)
        {
            return result;
        }

        foreach (var a in await announcements.ReadableManyAsync(caller, ids, cancellationToken))
        {
            result[AnnouncementContent.Ref(a.Id)] = new ContentAccess(true, a.Status == AnnouncementStatus.Visible && a.CommentsEnabled,
                caller.IsAdmin, a.AuthorId, HideOnReports: false, Label: a.Title, CanDeleteComments: a.AuthorId == viewerId, ShortAuthorNames: true);
        }

        return result;
    }

    /// <summary>Délégué : commentaires des étudiants de sa filière et de son niveau (classe actuelle de l'auteur).</summary>
    public async Task<IReadOnlySet<Guid>> ExtraModeratedCommentsAsync(Guid viewerId, IReadOnlyCollection<CommentEvent> comments, CancellationToken cancellationToken = default)
    {
        var result = new HashSet<Guid>();
        if (await CallerAsync(viewerId, cancellationToken) is not { IsDelegate: true, Class.Program: not null } caller)
        {
            return result;
        }

        var authors = await users.FindManyAsync(comments.Select(c => c.AuthorId).Distinct(), cancellationToken);
        var classes = new Dictionary<Guid, GroupInfo?>();
        foreach (var groupId in authors.Values.Select(u => u.GroupId).OfType<Guid>().Distinct())
        {
            classes[groupId] = await groups.FindAsync(groupId, cancellationToken);
        }

        foreach (var c in comments)
        {
            var group = authors.GetValueOrDefault(c.AuthorId)?.GroupId is { } g ? classes.GetValueOrDefault(g) : null;
            if (group is not null && ModerationRules.CanModerateLevel(false, true, caller.Class.Program, caller.Class.Level, group.Program, group.Level))
            {
                result.Add(c.CommentId);
            }
        }

        return result;
    }

    public async Task OnCommentAddedAsync(CommentEvent comment, CancellationToken cancellationToken = default)
    {
        var a = await RecountAsync(comment.Content.Id, cancellationToken, added: true);
        if (a is null)
        {
            return;
        }

        if (comment.ParentId is { } parentId && comment.ParentAuthorId is { } parentAuthor)
        {
            await notifications.RepliedAsync(a, parentId, parentAuthor, comment.AuthorId, cancellationToken);
        }

        if (comment.ParentAuthorId != a.AuthorId)
        {
            await notifications.CommentedAsync(a, comment.AuthorId, cancellationToken);
        }
    }

    public async Task OnCommentChangedAsync(CommentEvent comment, CommentChange change, string? reason, CancellationToken cancellationToken = default)
    {
        if (change != CommentChange.Signale)
        {
            await RecountAsync(comment.Content.Id, cancellationToken);
        }

        switch (change)
        {
            case CommentChange.Masque:
                await notifications.HiddenAsync(comment.AuthorId, comment.Content.Id, cancellationToken);
                await QueueAsync(comment.AuthorId, cancellationToken);
                break;
            case CommentChange.Signale:
                await QueueAsync(comment.AuthorId, cancellationToken);
                break;
            case CommentChange.Retire:
                await notifications.RemovedAsync(comment.AuthorId, "commentaire", reason, cancellationToken);
                break;
        }
    }

    /// <summary>Annonce signalée : jamais masquée ; file de l'administration.</summary>
    public Task OnContentReportedAsync(ContentRef content, int activeReports, bool hide, CancellationToken cancellationToken = default) =>
        notifications.AnnouncementQueueAsync(cancellationToken);

    /// <summary>File des commentaires : délégués de la filière et du niveau de l'auteur, et administration.</summary>
    private async Task QueueAsync(Guid authorId, CancellationToken ct)
    {
        var author = await users.FindAsync(authorId, ct);
        var group = author?.GroupId is { } g ? await groups.FindAsync(g, ct) : null;
        await notifications.CommentQueueAsync(group?.Program, group?.Level, ct);
    }

    private async Task<Caller?> CallerAsync(Guid viewerId, CancellationToken ct) =>
        await users.FindAsync(viewerId, ct) is { IsActive: true, IsVerified: true } me
            ? await announcements.CallerAsync(me.Id, me.Role, me.GroupId, ct)
            : null;

    /// <summary>Compteur recopié du moteur (listes et fil sans requête de plus) ; dernier commentaire pour le fil.</summary>
    private async Task<Announcement?> RecountAsync(Guid id, CancellationToken ct, bool added = false)
    {
        var count = (await interactions.CommentCountsAsync(Module, AnnouncementContent.Type, [id], ct)).GetValueOrDefault(id);
        var now = clock.GetUtcNow();
        await (added
            ? db.Announcements.Where(a => a.Id == id).ExecuteUpdateAsync(s => s.SetProperty(a => a.CommentCount, count).SetProperty(a => a.LastCommentAt, now), ct)
            : db.Announcements.Where(a => a.Id == id).ExecuteUpdateAsync(s => s.SetProperty(a => a.CommentCount, count), ct));
        return await db.Announcements.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id, ct);
    }
}
