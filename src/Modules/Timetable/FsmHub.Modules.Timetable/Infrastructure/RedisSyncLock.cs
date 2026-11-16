using FsmHub.Modules.Timetable.Application;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace FsmHub.Modules.Timetable.Infrastructure;

/// <summary>Verrou Redis (SET NX + bail). Fail-open : si Redis est indisponible, la synchronisation a lieu quand même.</summary>
internal sealed partial class RedisSyncLock(IConnectionMultiplexer redis, ILogger<RedisSyncLock> logger) : ISyncLock
{
    public async Task<IAsyncDisposable?> TryAcquireAsync(string name, TimeSpan lease)
    {
        var key = (RedisKey)$"lock:{name}";
        var token = (RedisValue)Guid.NewGuid().ToString("N");
        try
        {
            var db = redis.GetDatabase();
            return await db.LockTakeAsync(key, token, lease) ? new Handle(db, key, token) : null;
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException)
        {
            LogUnavailable(ex, name);
            return new NoopHandle();
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Redis indisponible : verrou « {Name} » ignoré (fail-open).")]
    private partial void LogUnavailable(Exception ex, string name);

    private sealed class Handle(IDatabase db, RedisKey key, RedisValue token) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            try
            {
                await db.LockReleaseAsync(key, token);
            }
            catch (Exception ex) when (ex is RedisException or TimeoutException)
            {
                // Le bail expirera de lui-même.
            }
        }
    }

    private sealed class NoopHandle : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
