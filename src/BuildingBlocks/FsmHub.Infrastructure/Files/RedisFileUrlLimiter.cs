using FsmHub.SharedKernel.Files;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace FsmHub.Infrastructure.Files;

/// <summary>
/// Anti-aspiration : compteur Redis par compte et par heure (au plus 100 URL d'aperçu / téléchargement).
/// Le compte qui atteint la limite est journalisé une fois par heure. Redis en panne : on laisse passer (fail-open).
/// </summary>
public sealed partial class RedisFileUrlLimiter(IConnectionMultiplexer redis, TimeProvider clock, ILogger<RedisFileUrlLimiter> logger)
    : IFileUrlLimiter
{
    public async Task<bool> TryAcquireAsync(Guid userId)
    {
        try
        {
            var hour = clock.GetUtcNow().ToString("yyyyMMddHH");
            var key = $"files:urls:{userId:N}:{hour}";
            var database = redis.GetDatabase();
            var count = await database.StringIncrementAsync(key);
            if (count == 1)
            {
                await database.KeyExpireAsync(key, TimeSpan.FromHours(1));
            }

            if (count == FileLimits.HourlyFileUrls + 1)
            {
                LogLimitReached(userId, FileLimits.HourlyFileUrls);
            }

            return count <= FileLimits.HourlyFileUrls;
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
