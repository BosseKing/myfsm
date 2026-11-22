using FsmHub.SharedKernel.Abstractions;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace FsmHub.Infrastructure.Files;

/// <summary>Compteur Redis par compte et par heure (clé « quota:{bucket}:{compte}:{heure} »), fail-open.</summary>
public sealed partial class RedisHourlyQuota(IConnectionMultiplexer redis, TimeProvider clock, ILogger<RedisHourlyQuota> logger) : IHourlyQuota
{
    public async Task<bool> TryAcquireAsync(string bucket, Guid userId, int limit)
    {
        try
        {
            var key = $"quota:{bucket}:{userId:N}:{clock.GetUtcNow():yyyyMMddHH}";
            var database = redis.GetDatabase();
            var count = await database.StringIncrementAsync(key);
            if (count == 1)
            {
                await database.KeyExpireAsync(key, TimeSpan.FromHours(1));
            }

            if (count == limit + 1)
            {
                LogLimitReached(bucket, userId, limit);
            }

            return count <= limit;
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException)
        {
            LogRedisDown(ex, bucket);
            return true;
        }
    }

    public async Task<long> CurrentAsync(string bucket, Guid userId)
    {
        try
        {
            var value = await redis.GetDatabase().StringGetAsync($"quota:{bucket}:{userId:N}:{clock.GetUtcNow():yyyyMMddHH}");
            return value.TryParse(out long count) ? count : 0;
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException)
        {
            LogRedisDown(ex, bucket);
            return 0;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Limite « {Bucket} » atteinte par le compte {UserId} ({Limit} par heure).")]
    private partial void LogLimitReached(string bucket, Guid userId, int limit);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Compteur « {Bucket} » indisponible (Redis) : action acceptée.")]
    private partial void LogRedisDown(Exception ex, string bucket);
}
