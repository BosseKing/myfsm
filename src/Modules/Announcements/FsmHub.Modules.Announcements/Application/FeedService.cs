using FsmHub.Modules.Announcements.Domain;
using FsmHub.Modules.Communities.Contracts;
using FsmHub.Modules.Network.Contracts;
using FsmHub.Modules.Resources.Contracts;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Announcements.Application;

/// <summary>
/// Fil d'actualité : annonces qui me concernent (non expirées) et nouvelles ressources de ma filière et de mon
/// niveau regroupées par matière et par jour, mélangées par date. Les 3 épinglées affichées en haut n'y sont
/// pas répétées. Pastille « Nouveau » : arrivé depuis ma visite précédente (jamais mes propres publications).
/// </summary>
internal sealed class FeedService(
    IAnnouncementsDb db, AnnouncementService announcements, IResourceFeed resources, ICommunityFeed communities, INetworkFeed network, TimeProvider clock)
{
    /// <summary>Sans visite enregistrée, « Nouveau » couvre les 7 derniers jours.</summary>
    private static readonly TimeSpan FirstVisitWindow = TimeSpan.FromDays(7);

    public async Task<FeedPage> GetAsync(
        Caller caller, FeedFilter filter, AnnouncementCategory? category, DateTimeOffset? cursor, DateTimeOffset? since, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        cursor = cursor?.ToUniversalTime();
        var seen = since?.ToUniversalTime() ?? await LastSeenAsync(caller.UserId, now, ct);
        var size = AnnouncementLimits.FeedPageSize;
        var wantAnnouncements = filter is FeedFilter.Tout or FeedFilter.Annonces;
        var wantResources = filter is FeedFilter.Tout or FeedFilter.Ressources && category is null && caller.Class is { Program: not null, Level: not null };
        var wantPosts = filter is FeedFilter.Tout or FeedFilter.Communautes && category is null;
        var wantNetwork = filter is FeedFilter.Tout or FeedFilter.Reseau && category is null;

        var pinned = new List<Announcement>();
        var items = new List<FeedItem>();
        if (wantAnnouncements)
        {
            var current = announcements.VisibleTo(caller).Where(a => a.ExpiresAt == null || a.ExpiresAt > now);
            if (category is { } c)
            {
                current = current.Where(a => a.Category == c);
            }

            var candidates = await current.AsNoTracking().Include(a => a.Targets).Include(a => a.Files)
                .Where(a => a.IsImportant && a.PinnedUntil > now).ToListAsync(ct);
            pinned = PinRules.SelectShown(candidates, now).ToList();
            var pinnedIds = pinned.Select(a => a.Id).ToList();

            var stream = current.Where(a => !pinnedIds.Contains(a.Id));
            if (cursor is { } before)
            {
                stream = stream.Where(a => a.CreatedAt < before);
            }

            var list = await stream.AsNoTracking().Include(a => a.Targets).Include(a => a.Files)
                .OrderByDescending(a => a.CreatedAt).Take(size).ToListAsync(ct);
            items.AddRange(list.Select(a =>
            {
                var summary = announcements.Summary(a, caller, now, seen);
                return new FeedItem(FeedItemType.Annonce, a.CreatedAt, summary.IsNew, summary, null);
            }));
        }

        if (wantResources)
        {
            var groups = await resources.GetGroupsAsync(caller.Class.Program!, caller.Class.Level!.Value, caller.UserId, seen, cursor, size, ct);
            items.AddRange(groups.Select(g => new FeedItem(FeedItemType.Ressources, g.LatestAt, g.NewCount > 0, null,
                new ResourceGroupDto(g.Program, g.Level, g.SubjectKey, g.SubjectName, g.Day, g.Count, g.NewCount, g.LatestTitles))));
        }

        if (wantPosts)
        {
            var posts = await communities.GetPostsAsync(caller.UserId, seen, cursor, size, ct);
            items.AddRange(posts.Select(p => new FeedItem(FeedItemType.Publication, p.CreatedAt, p.IsNew, null, null, p)));
        }

        if (wantNetwork)
        {
            var posts = await network.GetPostsAsync(caller.UserId, seen, cursor, size, ct);
            items.AddRange(posts.Select(p => new FeedItem(FeedItemType.Reseau, p.CreatedAt, p.IsNew, null, null, null, p)));
        }

        var page = items.OrderByDescending(i => i.At).Take(size).ToList();
        var next = page.Count == size ? page[^1].At : (DateTimeOffset?)null;
        var shownPinned = cursor is null ? pinned.Select(a => announcements.Summary(a, caller, now, seen)).ToList() : [];
        return new FeedPage(shownPinned, page, next, seen, caller.Class.Program is not null);
    }

    /// <summary>Compteur de l'onglet : annonces et ressources arrivées depuis ma dernière visite.</summary>
    public async Task<UnreadCountResponse> UnreadCountAsync(Caller caller, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var seen = await LastSeenAsync(caller.UserId, now, ct);
        var count = await announcements.VisibleTo(caller)
            .CountAsync(a => a.AuthorId != caller.UserId && a.CreatedAt > seen && (a.ExpiresAt == null || a.ExpiresAt > now), ct);
        if (caller.Class is { Program: { } program, Level: { } level })
        {
            count += await resources.CountNewAsync(program, level, caller.UserId, seen, ct);
        }

        count += await communities.CountNewAsync(caller.UserId, seen, ct);
        count += await network.CountNewAsync(caller.UserId, seen, ct);

        return new UnreadCountResponse(count);
    }

    public async Task<FeedSeenResponse> MarkSeenAsync(Caller caller, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var visit = await db.FeedVisits.FirstOrDefaultAsync(v => v.UserId == caller.UserId, ct);
        var previous = visit?.LastSeenAt ?? now - FirstVisitWindow;
        if (visit is null)
        {
            db.FeedVisits.Add(new FeedVisit { UserId = caller.UserId, LastSeenAt = now });
        }
        else
        {
            visit.LastSeenAt = now;
        }

        await db.SaveChangesAsync(ct);
        return new FeedSeenResponse(previous, now);
    }

    private async Task<DateTimeOffset> LastSeenAsync(Guid userId, DateTimeOffset now, CancellationToken ct) =>
        await db.FeedVisits.AsNoTracking().Where(v => v.UserId == userId).Select(v => (DateTimeOffset?)v.LastSeenAt).FirstOrDefaultAsync(ct)
        ?? now - FirstVisitWindow;
}
