using System.Text.Json;
using FsmHub.Modules.Timetable.Application;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace FsmHub.Modules.Timetable.Infrastructure;

/// <summary>
/// Occupation des salles d'une journée en cache Redis : clé <c>rooms:{version}:{date}</c>, 24 h. Une nouvelle
/// version d'emploi du temps utilise de nouvelles clés. Redis en panne : calcul en base (fail-open).
/// </summary>
internal sealed partial class RedisRoomDayCache(IConnectionMultiplexer redis, ILogger<RedisRoomDayCache> logger) : IRoomDayCache
{
    private static readonly TimeSpan Ttl = TimeSpan.FromHours(24);

    private static string Key(Guid versionId, DateOnly date) => $"rooms:{versionId:N}:{date:yyyy-MM-dd}";

    public async Task<Dictionary<string, int[]>?> GetAsync(Guid versionId, DateOnly date)
    {
        try
        {
            var value = await redis.GetDatabase().StringGetAsync(Key(versionId, date));
            return value.HasValue ? JsonSerializer.Deserialize<Dictionary<string, int[]>>(value.ToString()) : null;
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException or JsonException)
        {
            LogUnavailable(ex);
            return null;
        }
    }

    public async Task SetAsync(Guid versionId, DateOnly date, Dictionary<string, int[]> occupancy)
    {
        try
        {
            await redis.GetDatabase().StringSetAsync(Key(versionId, date), JsonSerializer.Serialize(occupancy), Ttl);
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException)
        {
            LogUnavailable(ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Cache Redis des salles indisponible : calcul en base.")]
    private partial void LogUnavailable(Exception ex);
}
