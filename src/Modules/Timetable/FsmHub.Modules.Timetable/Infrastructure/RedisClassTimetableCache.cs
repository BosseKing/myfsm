using System.Text.Json;
using FsmHub.Modules.Timetable.Application;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace FsmHub.Modules.Timetable.Infrastructure;

/// <summary>
/// Séances d'une classe en cache Redis : clé <c>timetable:{version}:class:{classe EduPage}</c>, 24 h.
/// Une nouvelle synchro crée une nouvelle version (nouvelles clés) et supprime celles de l'ancienne.
/// Redis en panne : on lit la base (fail-open), sans erreur pour l'utilisateur.
/// </summary>
internal sealed partial class RedisClassTimetableCache(IConnectionMultiplexer redis, ILogger<RedisClassTimetableCache> logger) : IClassTimetableCache
{
    private static readonly TimeSpan Ttl = TimeSpan.FromHours(24);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static string Key(Guid versionId, string classId) => $"timetable:{versionId:N}:class:{classId}";

    public async Task<IReadOnlyList<ClassSessionView>?> GetAsync(Guid versionId, string classEdupageId)
    {
        try
        {
            var value = await redis.GetDatabase().StringGetAsync(Key(versionId, classEdupageId));
            return value.HasValue ? JsonSerializer.Deserialize<List<ClassSessionView>>(value.ToString(), Json) : null;
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException or JsonException)
        {
            LogUnavailable(ex);
            return null;
        }
    }

    public async Task SetAsync(Guid versionId, string classEdupageId, IReadOnlyList<ClassSessionView> sessions)
    {
        try
        {
            await redis.GetDatabase().StringSetAsync(Key(versionId, classEdupageId), JsonSerializer.Serialize(sessions, Json), Ttl);
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException)
        {
            LogUnavailable(ex);
        }
    }

    public async Task InvalidateAsync(Guid versionId)
    {
        try
        {
            var database = redis.GetDatabase();
            foreach (var server in redis.GetServers().Where(s => s.IsConnected && !s.IsReplica))
            {
                await foreach (var key in server.KeysAsync(database.Database, $"timetable:{versionId:N}:*", pageSize: 500))
                {
                    await database.KeyDeleteAsync(key);
                }
            }
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException)
        {
            LogUnavailable(ex); // les clés expireront d'elles-mêmes (24 h) et ne sont plus lues
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Cache Redis de l'emploi du temps indisponible : lecture en base.")]
    private partial void LogUnavailable(Exception ex);
}
