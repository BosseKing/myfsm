using FsmHub.Modules.Notifications.Application;
using FsmHub.Modules.Notifications.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FsmHub.Modules.Notifications.Infrastructure;

/// <summary>
/// File des notifications : un événement à la fois, verrou par ligne (FOR UPDATE SKIP LOCKED), reprise d'un événement
/// interrompu là où il s'était arrêté. Chaque minute : push reportés (fin des heures calmes) ; chaque heure : nettoyage
/// (90 jours).
/// </summary>
internal sealed partial class NotificationWorker(
    IServiceScopeFactory scopes,
    JobSignal signal,
    IOptions<NotificationOptions> options,
    TimeProvider clock,
    ILogger<NotificationWorker> logger) : BackgroundService
{
    private DateTimeOffset _nextMinute;
    private DateTimeOffset _nextCleanup;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.WorkerEnabled)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var worked = await RunOnceAsync(stoppingToken);
                var now = clock.GetUtcNow();
                if (now >= _nextMinute)
                {
                    _nextMinute = now.AddMinutes(1);
                    await DeferredPushesAsync(stoppingToken);
                }

                if (now >= _nextCleanup)
                {
                    _nextCleanup = now.AddHours(1);
                    await CleanupAsync(stoppingToken);
                }

                if (!worked)
                {
                    await signal.WaitAsync(TimeSpan.FromSeconds(2), stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                LogLoopFailed(ex);
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }

    /// <summary>Traite l'événement dû le plus ancien ; faux s'il n'y en a aucun.</summary>
    internal async Task<bool> RunOnceAsync(CancellationToken ct, int maxBatches = int.MaxValue)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<NotificationsDbContext>();
        var now = clock.GetUtcNow();
        var lockUntil = now.AddMinutes(5);
        var claimed = await db.Database.SqlQuery<Guid>($"""
            UPDATE notifications.jobs SET status = 'EnCours', locked_until = {lockUntil}, attempts = attempts + 1, updated_at = {now}
            WHERE id = (
              SELECT id FROM notifications.jobs
              WHERE (status = 'EnAttente' AND not_before <= {now}) OR (status = 'EnCours' AND locked_until < {now})
              ORDER BY not_before, created_at
              LIMIT 1 FOR UPDATE SKIP LOCKED)
            RETURNING id AS "Value"
            """).ToListAsync(ct);
        if (claimed.Count == 0)
        {
            return false;
        }

        var job = await db.Jobs.FirstAsync(j => j.Id == claimed[0], ct);
        await ProcessAsync(scope.ServiceProvider, db, job, maxBatches, ct);
        return true;
    }

    internal async Task ProcessAsync(IServiceProvider services, NotificationsDbContext db, NotificationJob job, int maxBatches, CancellationToken ct)
    {
        try
        {
            await services.GetRequiredService<Dispatcher>().ProcessAsync(job, maxBatches, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            db.ChangeTracker.Clear();
            var failed = job.Attempts >= 5;
            await db.Jobs.Where(j => j.Id == job.Id).ExecuteUpdateAsync(s => s
                .SetProperty(j => j.Status, failed ? JobStatus.Echec : JobStatus.EnAttente)
                .SetProperty(j => j.NotBefore, clock.GetUtcNow().AddSeconds(30))
                .SetProperty(j => j.LockedUntil, (DateTimeOffset?)null)
                .SetProperty(j => j.Error, ex.GetType().Name), ct);
            LogJobFailed(ex, job.Id, job.Attempts);
        }
    }

    /// <summary>Annonces importantes arrivées pendant les heures calmes : push à leur fin, si toujours visibles.</summary>
    internal async Task DeferredPushesAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<NotificationsDbContext>();
        var now = clock.GetUtcNow();
        var due = await db.DeferredPushes.Where(d => d.DueAt <= now).OrderBy(d => d.DueAt).Take(500).ToListAsync(ct);
        if (due.Count == 0)
        {
            return;
        }

        var service = scope.ServiceProvider.GetRequiredService<NotificationService>();
        var push = scope.ServiceProvider.GetRequiredService<PushService>();
        foreach (var d in due)
        {
            var n = await db.Notifications.AsNoTracking().FirstOrDefaultAsync(x => x.Id == d.NotificationId, ct);
            var subscriptions = await db.Subscriptions.AsNoTracking().Where(s => s.UserId == d.RecipientId).ToListAsync(ct);
            if (n is not null && subscriptions.Count > 0
                && (await service.DtosAsync(d.RecipientId, [n], ct)) is [{ Unavailable: false }])
            {
                await push.SendAsync(n, subscriptions, ct);
            }

            await db.DeferredPushes.Where(x => x.NotificationId == d.NotificationId).ExecuteDeleteAsync(ct);
        }
    }

    private async Task CleanupAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<NotificationsDbContext>();
        var now = clock.GetUtcNow();
        var expired = now - NotificationRules.Retention;
        var deleted = await db.Notifications.Where(n => n.UpdatedAt < expired).ExecuteDeleteAsync(ct);
        await db.DeferredPushes.Where(d => d.DueAt < now.AddDays(-2)).ExecuteDeleteAsync(ct);
        var oldJobs = now.AddDays(-7);
        await db.Jobs.Where(j => (j.Status == JobStatus.Termine || j.Status == JobStatus.Echec) && j.UpdatedAt < oldJobs).ExecuteDeleteAsync(ct);
        if (deleted > 0)
        {
            LogCleanup(deleted);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "File des notifications : erreur, nouvel essai dans 5 s.")]
    private partial void LogLoopFailed(Exception ex);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Événement de notification {JobId} en échec (essai {Attempt}).")]
    private partial void LogJobFailed(Exception ex, Guid jobId, int attempt);

    [LoggerMessage(Level = LogLevel.Information, Message = "{Count} notifications de plus de 90 jours supprimées.")]
    private partial void LogCleanup(int count);
}
