using FsmHub.Modules.Resources.Application;
using FsmHub.Modules.Resources.Domain;
using FsmHub.SharedKernel.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace FsmHub.Modules.Resources.Infrastructure;

/// <summary>
/// Anti-aspiration : compteur Redis par compte et par heure (au plus 100 URL d'aperçu / téléchargement).
/// Le compte qui atteint la limite est journalisé une fois par heure. Redis en panne : on laisse passer (fail-open).
/// </summary>
internal sealed partial class RedisFileUrlLimiter(IConnectionMultiplexer redis, TimeProvider clock, ILogger<RedisFileUrlLimiter> logger)
    : IFileUrlLimiter
{
    public async Task<bool> TryAcquireAsync(Guid userId)
    {
        try
        {
            var hour = clock.GetUtcNow().ToString("yyyyMMddHH");
            var key = $"resources:file-urls:{userId:N}:{hour}";
            var database = redis.GetDatabase();
            var count = await database.StringIncrementAsync(key);
            if (count == 1)
            {
                await database.KeyExpireAsync(key, TimeSpan.FromHours(1));
            }

            if (count == ResourceLimits.HourlyFileUrls + 1)
            {
                LogLimitReached(userId, ResourceLimits.HourlyFileUrls);
            }

            return count <= ResourceLimits.HourlyFileUrls;
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException)
        {
            LogRedisDown(ex);
            return true;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Anti-aspiration : le compte {UserId} a atteint {Limit} demandes de fichiers en une heure.")]
    private partial void LogLimitReached(Guid userId, int limit);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Limiteur de téléchargements indisponible (Redis) : demande acceptée.")]
    private partial void LogRedisDown(Exception ex);
}

/// <summary>Fichiers envoyés mais jamais publiés : effacés après 24 h (base et S3), toutes les heures.</summary>
internal sealed partial class PendingFileCleanupService(IServiceScopeFactory scopes, TimeProvider clock, ILogger<PendingFileCleanupService> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1), clock);
        do
        {
            try
            {
                await CleanAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogFailed(ex);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    internal async Task CleanAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ResourcesDbContext>();
        var storage = scope.ServiceProvider.GetRequiredService<IFileStorage>();
        var limit = clock.GetUtcNow() - ResourceLimits.PendingFileLifetime;

        var stale = await db.Files
            .Where(f => !f.Attached && !f.Blocked && f.CreatedAt < limit && !db.Resources.Any(r => r.FileId == f.Id))
            .Take(200).ToListAsync(ct);
        foreach (var file in stale)
        {
            if (!file.BlobDeleted)
            {
                await storage.DeleteAsync(file.StorageKey, ct);
            }

            db.Files.Remove(file);
        }

        if (stale.Count > 0)
        {
            await db.SaveChangesAsync(ct);
            LogCleaned(stale.Count);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "{Count} fichier(s) envoyé(s) mais jamais publié(s) supprimé(s).")]
    private partial void LogCleaned(int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "Nettoyage des fichiers non publiés en échec.")]
    private partial void LogFailed(Exception ex);
}
