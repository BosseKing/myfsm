using FsmHub.Modules.Communities.Application;
using FsmHub.Modules.Communities.Domain;
using FsmHub.Modules.Identity.Contracts;
using FsmHub.Modules.Interactions.Contracts;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Communities.Infrastructure;

/// <summary>
/// Droits des clubs et des groupes pour le moteur d'interactions. Voir = lire la publication (membres d'un groupe,
/// blocages, publication masquée : auteur et administrateurs) ; commenter = publication visible d'une communauté
/// active ; l'auteur de la publication supprime les commentaires ; les administrateurs du club ou du groupe modèrent ;
/// l'administration de la plateforme modère les commentaires qui lui ont été transmis (Escalade). Étudiants affichés
/// « Prénom N. ». La trace de la communauté (historique) reçoit aussi les décisions sur les commentaires.
/// </summary>
internal sealed class CommunityInteractions(
    CommunitiesDbContext db,
    CommunityService communities,
    PostService posts,
    CommunityNotifications notifications,
    IUserDirectory users,
    IInteractions interactions,
    TimeProvider clock) : IInteractionModule
{
    public string Module => CommunityContent.Module;

    public async Task<IReadOnlyDictionary<ContentRef, ContentAccess>> AccessAsync(Guid viewerId, IReadOnlyCollection<ContentRef> contents, CancellationToken cancellationToken = default)
    {
        var result = new Dictionary<ContentRef, ContentAccess>();
        var ids = contents.Where(c => c.Type == CommunityContent.PostType).Select(c => c.Id).Distinct().ToList();
        if (ids.Count == 0)
        {
            return result;
        }

        CommunityCaller caller;
        try
        {
            caller = await communities.CallerAsync(viewerId, cancellationToken);
        }
        catch (CommunityException)
        {
            return result;
        }

        foreach (var (post, c, me) in await posts.ReadableManyAsync(caller, ids, cancellationToken))
        {
            var manager = me is not null && CommunityPolicy.CanManage(me.Role);
            // Commenter : club (tout compte qui le lit) ou membre confirmé du groupe ; l'administration qui lit un groupe
            // pour modérer un signalement n'y commente pas.
            var canComment = post.Status == PostStatus.Visible && c.Status == CommunityStatus.Actif
                && (c.IsClub || manager || CommunityPolicy.CanSeeContent(c.Kind, me?.Membership ?? Membership.Aucun));
            result[CommunityContent.Ref(post.Id)] = new ContentAccess(true, canComment, manager, post.AuthorId,
                Label: c.Name, CanDeleteComments: post.AuthorId == viewerId, Scope: c.Id.ToString(), ShortAuthorNames: true);
        }

        return result;
    }

    /// <summary>
    /// Administration de la plateforme : tout commentaire SIGNALÉ d'un club ou d'un groupe (transmis ou non : cas grave,
    /// équipe inactive), avec trace et motif. Le contenu non signalé d'un groupe secret reste invisible.
    /// </summary>
    public async Task<IReadOnlySet<Guid>> ExtraModeratedCommentsAsync(Guid viewerId, IReadOnlyCollection<CommentEvent> comments, CancellationToken cancellationToken = default)
    {
        var caller = await communities.CallerAsync(viewerId, cancellationToken);
        return caller.IsPlatformAdmin ? (await ReportedCommentsAsync(comments, cancellationToken)).Select(r => r.Content.Id).ToHashSet() : new HashSet<Guid>();
    }

    /// <summary>File de l'administration : commentaires transmis (manuellement ou après 72 h) en tête.</summary>
    public async Task<IReadOnlySet<Guid>> PriorityCommentsAsync(Guid viewerId, IReadOnlyCollection<CommentEvent> comments, CancellationToken cancellationToken = default)
    {
        var caller = await communities.CallerAsync(viewerId, cancellationToken);
        return caller.IsPlatformAdmin ? await posts.EscalatedAsync(await ReportedCommentsAsync(comments, cancellationToken), cancellationToken) : new HashSet<Guid>();
    }

    private async Task<List<ReportSummary>> ReportedCommentsAsync(IReadOnlyCollection<CommentEvent> comments, CancellationToken ct)
    {
        var ids = comments.Select(c => c.CommentId).ToHashSet();
        return (await interactions.OpenReportsAsync(Module, includeComments: true, ct))
            .Where(r => r.Content.Type == CommunityContent.CommentType && ids.Contains(r.Content.Id)).ToList();
    }

    public async Task OnCommentAddedAsync(CommentEvent comment, CancellationToken cancellationToken = default)
    {
        var (post, c) = await RecountAsync(comment.Content.Id, cancellationToken);
        if (post is null)
        {
            return;
        }

        if (comment.ParentId is { } parentId && comment.ParentAuthorId is { } parentAuthor)
        {
            await notifications.RepliedAsync(c!, post, parentId, parentAuthor, comment.AuthorId, cancellationToken);
        }

        if (comment.ParentAuthorId != post.AuthorId)
        {
            await notifications.CommentedAsync(c!, post, comment.AuthorId, cancellationToken);
        }
    }

    public async Task OnCommentChangedAsync(CommentEvent comment, CommentChange change, string? reason, CancellationToken cancellationToken = default)
    {
        var (post, c) = change == CommentChange.Signale
            ? await LoadAsync(comment.Content.Id, cancellationToken)
            : await RecountAsync(comment.Content.Id, cancellationToken);
        if (post is null)
        {
            return;
        }

        switch (change)
        {
            case CommentChange.Masque:
                await LogAsync(c!, comment, null, CommunityAction.MasquageAutomatique, $"{ModerationRules.ReportsToHide} signalements", cancellationToken);
                await notifications.HiddenAsync(comment.AuthorId, "commentaire", cancellationToken);
                await notifications.CommunityQueueAsync(c!, cancellationToken);
                break;
            case CommentChange.Signale:
                await notifications.CommunityQueueAsync(c!, cancellationToken);
                break;
            case CommentChange.Retire:
                await LogAsync(c!, comment, comment.ActorId, CommunityAction.Retrait, reason, cancellationToken);
                await notifications.RemovedAsync(comment.AuthorId, "commentaire", reason, cancellationToken);
                break;
            case CommentChange.Retabli:
                await LogAsync(c!, comment, comment.ActorId, CommunityAction.Restauration, reason, cancellationToken);
                break;
            case CommentChange.Supprime when comment.ActorId != comment.AuthorId:
                await LogAsync(c!, comment, comment.ActorId, CommunityAction.Suppression, "Commentaire supprimé", cancellationToken);
                break;
        }
    }

    /// <summary>Publication signalée : masquée au 3e signalement (tracé), file prévenue (club : administration ; groupe : ses administrateurs).</summary>
    public async Task OnContentReportedAsync(ContentRef content, int activeReports, bool hide, CancellationToken cancellationToken = default)
    {
        var post = await db.Posts.FirstOrDefaultAsync(p => p.Id == content.Id, cancellationToken);
        if (post is null)
        {
            return;
        }

        var c = await db.Communities.AsNoTracking().FirstAsync(x => x.Id == post.CommunityId, cancellationToken);
        if (hide && post.Status == PostStatus.Visible)
        {
            post.Status = PostStatus.Masquee;
            db.Logs.Add(new CommunityLog
            {
                Id = Guid.CreateVersion7(clock.GetUtcNow()), CommunityId = c.Id, TargetId = post.Id, ActorName = "Automatique",
                Action = CommunityAction.MasquageAutomatique, Note = $"{activeReports} signalements", CreatedAt = clock.GetUtcNow(),
            });
            await db.SaveChangesAsync(cancellationToken);
            await notifications.HiddenAsync(post.AuthorId, "publication", cancellationToken);
            await notifications.CancelReminderAsync(post.Id, cancellationToken);
        }

        await (c.IsClub ? notifications.PlatformQueueAsync(cancellationToken) : notifications.CommunityQueueAsync(c, cancellationToken));
    }

    private async Task<(Post? Post, Community? Community)> LoadAsync(Guid postId, CancellationToken ct)
    {
        var post = await db.Posts.AsNoTracking().FirstOrDefaultAsync(p => p.Id == postId, ct);
        return post is null ? (null, null) : (post, await db.Communities.AsNoTracking().FirstAsync(c => c.Id == post.CommunityId, ct));
    }

    /// <summary>Compteur de la publication recopié du moteur (listes et fil sans requête de plus).</summary>
    private async Task<(Post? Post, Community? Community)> RecountAsync(Guid postId, CancellationToken ct)
    {
        var counts = await interactions.CommentCountsAsync(Module, CommunityContent.PostType, [postId], ct);
        await db.Posts.Where(p => p.Id == postId).ExecuteUpdateAsync(s => s.SetProperty(p => p.CommentCount, counts.GetValueOrDefault(postId)), ct);
        return await LoadAsync(postId, ct);
    }

    private async Task LogAsync(Community c, CommentEvent comment, Guid? actorId, CommunityAction action, string? note, CancellationToken ct)
    {
        var actor = actorId is { } id ? await users.FindAsync(id, ct) : null;
        db.Logs.Add(new CommunityLog
        {
            Id = Guid.CreateVersion7(clock.GetUtcNow()), CommunityId = c.Id, TargetId = comment.CommentId, ActorId = actorId,
            ActorName = actor is null ? "Automatique" : $"{actor.FirstName} {actor.LastName}", Action = action,
            Note = note is { Length: > 600 } ? note[..600] : note, CreatedAt = clock.GetUtcNow(),
        });
        await db.SaveChangesAsync(ct);
    }
}
