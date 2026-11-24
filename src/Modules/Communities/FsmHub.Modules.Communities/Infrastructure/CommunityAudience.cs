using FsmHub.Modules.Communities.Application;
using FsmHub.Modules.Communities.Domain;
using FsmHub.Modules.Notifications.Contracts;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Communities.Infrastructure;

/// <summary>
/// Destinataires des clubs et groupes, par identifiant croissant (ordre de PostgreSQL, curseur compris) : abonnés et
/// membres d'un club, membres d'un groupe, administrateurs, comptes intéressés par un événement encore accessible.
/// </summary>
internal sealed class CommunityAudience(CommunitiesDbContext db) : ICommunityAudience
{
    public async Task<IReadOnlyList<Guid>> PageAsync(AudienceKind kind, Guid id, Guid? after, int take, CancellationToken cancellationToken = default)
    {
        var cursor = after ?? Guid.Empty;
        var hasCursor = after is not null;
        return kind switch
        {
            AudienceKind.ClubAudience => await db.Database.SqlQuery<Guid>($"""
                SELECT DISTINCT x.user_id AS "Value" FROM (
                  SELECT f.user_id FROM communities.club_followers f WHERE f.community_id = {id}
                  UNION SELECT p.user_id FROM communities.community_people p
                  WHERE p.community_id = {id} AND (p.membership = 'Confirme' OR p.role <> 'Aucun')) x
                WHERE EXISTS (SELECT 1 FROM communities.communities c WHERE c.id = {id} AND c.status = 'Actif')
                  AND (NOT {hasCursor} OR x.user_id > {cursor})
                ORDER BY 1 LIMIT {take}
                """).ToListAsync(cancellationToken),
            AudienceKind.GroupMembers => await db.Database.SqlQuery<Guid>($"""
                SELECT p.user_id AS "Value" FROM communities.community_people p
                WHERE p.community_id = {id} AND p.membership = 'Confirme'
                  AND EXISTS (SELECT 1 FROM communities.communities c WHERE c.id = {id} AND c.status = 'Actif')
                  AND (NOT {hasCursor} OR p.user_id > {cursor})
                ORDER BY 1 LIMIT {take}
                """).ToListAsync(cancellationToken),
            AudienceKind.CommunityManagers => await db.Database.SqlQuery<Guid>($"""
                SELECT p.user_id AS "Value" FROM communities.community_people p
                WHERE p.community_id = {id} AND p.role IN ('Admin', 'Responsable')
                  AND (NOT {hasCursor} OR p.user_id > {cursor})
                ORDER BY 1 LIMIT {take}
                """).ToListAsync(cancellationToken),
            // Intéressés qui ont encore accès : publication visible, communauté active ; groupe : membre confirmé.
            AudienceKind.EventInterested => await db.Database.SqlQuery<Guid>($"""
                SELECT i.user_id AS "Value" FROM communities.event_interests i
                JOIN communities.posts po ON po.id = i.post_id AND po.status = 'Visible'
                JOIN communities.communities c ON c.id = po.community_id AND c.status = 'Actif'
                WHERE i.post_id = {id}
                  AND (c.kind = 'Club' OR EXISTS (SELECT 1 FROM communities.community_people p
                       WHERE p.community_id = c.id AND p.user_id = i.user_id AND p.membership = 'Confirme'))
                  AND (NOT {hasCursor} OR i.user_id > {cursor})
                ORDER BY 1 LIMIT {take}
                """).ToListAsync(cancellationToken),
            _ => [],
        };
    }
}

/// <summary>Accès aux contenus des clubs et groupes à l'affichage d'une notification.</summary>
internal sealed class CommunityNotificationSources(CommunityService communities, PostService posts, FsmHub.Modules.Interactions.Contracts.IInteractions interactions)
    : INotificationSourceProvider
{
    public string Module => CommunityNotifications.Module;

    public async Task<IReadOnlySet<string>> AccessibleAsync(Guid viewerId, IReadOnlyCollection<NotificationSource> sources, CancellationToken cancellationToken = default)
    {
        var result = new HashSet<string>();
        CommunityCaller caller;
        try
        {
            caller = await communities.CallerAsync(viewerId, cancellationToken);
        }
        catch (CommunityException)
        {
            return result;
        }

        foreach (var source in sources)
        {
            if (await AccessibleAsync(caller, source, cancellationToken))
            {
                result.Add(source.Id);
            }
        }

        return result;
    }

    private async Task<bool> AccessibleAsync(CommunityCaller caller, NotificationSource source, CancellationToken ct)
    {
        try
        {
            switch (source.Type)
            {
                case "Community" when Guid.TryParse(source.Id, out var id):
                    var (c, _) = await communities.ReadableAsync(caller, id, ct);
                    return c.Status == CommunityStatus.Actif;
                case "Post" when Guid.TryParse(source.Id, out var postId):
                    return await posts.CanReadAsync(caller, postId, ct);
                case "Queue" when source.Id == "platform":
                    return caller.IsPlatformAdmin && ((await posts.PlatformQueueAsync(caller, ct)).Count > 0
                        || await interactions.CommentQueueCountAsync(caller.UserId, CommunityContent.Module, ct) > 0);
                case "Queue" when Guid.TryParse(source.Id, out var communityId):
                    return (await posts.CommunityQueueAsync(caller, communityId, ct)).Count > 0
                        || await interactions.CommentQueueCountAsync(caller.UserId, CommunityContent.Module, ct) > 0;
                default:
                    return false;
            }
        }
        catch (CommunityException)
        {
            return false;
        }
    }
}
