using FsmHub.Modules.Communities.Application;
using FsmHub.Modules.Communities.Contracts;
using FsmHub.Modules.Communities.Domain;
using FsmHub.SharedKernel.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FsmHub.Modules.Communities.Infrastructure;

/// <summary>
/// Toutes les heures :
/// - fichiers jamais publiés (24 h), originaux des vidéos en échec (24 h), fichiers des publications supprimées ou
///   retirées et des clubs / groupes supprimés : effacés de S3 (les lignes restent, trace conservée) ;
/// - signalements de groupe non traités depuis 72 h : transmis à l'administration.
/// </summary>
internal sealed partial class CommunityMaintenanceService(IServiceScopeFactory scopes, TimeProvider clock, ILogger<CommunityMaintenanceService> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1), clock);
        do
        {
            try
            {
                await RunAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogFailed(ex);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    internal async Task RunAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CommunitiesDbContext>();
        var storage = scope.ServiceProvider.GetRequiredService<IFileStorage>();
        var now = clock.GetUtcNow();
        var dayAgo = now - FileLimits.PendingFileLifetime;

        // Fichiers jamais rattachés, ou détachés d'une publication modifiée.
        var orphans = await db.Media.Where(m => !m.BlobDeleted && !m.Attached && m.PostId == null && m.CreatedAt < dayAgo
            && (m.Kind != MediaKind.Video || m.VideoState == VideoState.Prete || m.VideoState == VideoState.Echec)).Take(200).ToListAsync(ct);

        // Fichiers des publications supprimées / retirées et des communautés supprimées.
        var dead = await db.Media.Where(m => !m.BlobDeleted && (
                (m.PostId != null && db.Posts.Any(p => p.Id == m.PostId && (p.Status == PostStatus.Supprimee || p.Status == PostStatus.Retiree)))
                || db.Communities.Any(c => c.Id == m.CommunityId && c.Status == CommunityStatus.Supprime)))
            .Take(500).ToListAsync(ct);

        var purged = 0;
        foreach (var m in orphans.Concat(dead).DistinctBy(m => m.Id))
        {
            foreach (var key in new[] { m.StorageKey, m.RawKey, m.ThumbnailKey }.Where(k => k is not null))
            {
                await storage.DeleteAsync(key!, ct);
            }

            if (m.Kind == MediaKind.Video && m.VideoState == VideoState.Prete && !m.Attached && m.PostId == null && m.SizeBytes > 0)
            {
                // Vidéo prête mais jamais publiée : sa place est rendue au quota du club.
                var owner = await db.Communities.FirstOrDefaultAsync(c => c.Id == m.CommunityId, ct);
                if (owner is not null) owner.VideoUsedBytes = Math.Max(0, owner.VideoUsedBytes - m.SizeBytes);
            }

            m.BlobDeleted = true;
            m.RawKey = null;
            purged++;
        }

        // Originaux des vidéos en échec, gardés 24 h.
        var failedRaw = await db.Media.Where(m => m.Kind == MediaKind.Video && m.VideoState == VideoState.Echec && m.RawKey != null
            && m.CreatedAt < now - CommunityLimits.FailedRawRetention).Take(200).ToListAsync(ct);
        foreach (var m in failedRaw)
        {
            await storage.DeleteAsync(m.RawKey!, ct);
            m.RawKey = null;
            purged++;
        }

        await db.SaveChangesAsync(ct);
        foreach (var c in await db.Communities.Where(c => c.Status == CommunityStatus.Supprime && !c.FilesPurged
                     && !db.Media.Any(m => m.CommunityId == c.Id && !m.BlobDeleted)).ToListAsync(ct))
        {
            c.FilesPurged = true;
            c.VideoUsedBytes = 0;
        }

        // Escalade automatique : contenus de groupe signalés sans traitement depuis 72 h (tracé, ce qui les transmet).
        var posts = scope.ServiceProvider.GetRequiredService<PostService>();
        var open = (await posts.OpenAsync(ct)).Where(x => !x.Community.IsClub && x.Report.FirstAt < now - CommunityLimits.EscalateAfter).ToList();
        var escalated = await posts.EscalatedAsync(open.Select(x => x.Report).ToList(), ct);
        var stale = open.Where(x => !escalated.Contains(x.Report.Content.Id)).ToList();
        foreach (var (report, _, community) in stale)
        {
            db.Logs.Add(new CommunityLog
            {
                Id = Guid.CreateVersion7(now), CommunityId = community.Id, TargetId = report.Content.Id, ActorName = "Automatique",
                Action = CommunityAction.Escalade, Note = "Signalement sans traitement depuis 72 h", CreatedAt = now,
            });
        }

        await db.SaveChangesAsync(ct);
        if (stale.Count > 0)
        {
            await scope.ServiceProvider.GetRequiredService<CommunityNotifications>().PlatformQueueAsync(ct);
        }

        if (purged > 0 || stale.Count > 0) LogDone(purged, stale.Count);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Clubs et groupes : {Purged} fichier(s) effacé(s), {Escalated} signalement(s) transmis à l'administration.")]
    private partial void LogDone(int purged, int escalated);

    [LoggerMessage(Level = LogLevel.Error, Message = "Maintenance des clubs et groupes en échec.")]
    private partial void LogFailed(Exception ex);
}

/// <summary>Fournit au fil d'accueil les publications des clubs suivis et des groupes dont le lecteur est membre.</summary>
internal sealed class CommunityFeed(PostService posts) : ICommunityFeed
{
    public Task<IReadOnlyList<FeedPost>> GetPostsAsync(Guid userId, DateTimeOffset since, DateTimeOffset? before, int take, CancellationToken cancellationToken = default) =>
        posts.FeedAsync(userId, since, before, take, cancellationToken);

    public Task<int> CountNewAsync(Guid userId, DateTimeOffset since, CancellationToken cancellationToken = default) =>
        posts.CountNewAsync(userId, since, cancellationToken);
}
