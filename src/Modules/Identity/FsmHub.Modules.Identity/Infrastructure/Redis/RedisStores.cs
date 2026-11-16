using System.Net;
using FsmHub.Infrastructure.Security;
using FsmHub.Modules.Identity.Application;
using FsmHub.Modules.Identity.Application.Abstractions;
using FsmHub.Modules.Identity.Domain;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace FsmHub.Modules.Identity.Infrastructure.Redis;

/// <summary>
/// Politique commune aux stores Redis d'Identity : FAIL-OPEN. Si Redis est indisponible, l'opération
/// est ignorée (ou répond « pas de limite / pas révoqué ») et un avertissement est loggé, pour que
/// l'application reste utilisable. Les protections durables (sessions révoquées en base, codes hashés
/// avec compteur d'essais en base) ne dépendent pas de Redis.
/// </summary>
internal static partial class RedisFailOpen
{
    public static async Task<T> RunAsync<T>(ILogger logger, string operation, Func<Task<T>> action, T fallback)
    {
        try
        {
            return await action();
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException or ObjectDisposedException)
        {
            LogUnavailable(logger, ex, operation);
            return fallback;
        }
    }

    public static Task RunAsync(ILogger logger, string operation, Func<Task> action) =>
        RunAsync(logger, operation, async () =>
        {
            await action();
            return true;
        }, false);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Redis indisponible ({Operation}) : opération ignorée (fail-open).")]
    private static partial void LogUnavailable(ILogger logger, Exception ex, string operation);
}

/// <summary>
/// Fenêtre fixe démarrée au premier échec : au-delà du seuil, blocage jusqu'à l'expiration de la clé.
/// Clés : auth:fail:email:{sha256(email)} et auth:fail:ip:{ip}.
/// </summary>
internal sealed class RedisLoginThrottle(
    IConnectionMultiplexer redis, IOptions<LoginThrottleOptions> options, ILogger<RedisLoginThrottle> logger) : ILoginThrottle
{
    private IDatabase Db => redis.GetDatabase();
    private LoginThrottleOptions Options => options.Value;
    private TimeSpan Window => TimeSpan.FromMinutes(Options.WindowMinutes);

    public Task<TimeSpan?> GetLockoutAsync(string email, IPAddress? ipAddress) =>
        RedisFailOpen.RunAsync<TimeSpan?>(logger, "lecture du blocage de connexion", async () =>
        {
            var emailLock = await GetLockAsync(EmailKey(email), Options.MaxFailuresPerEmail);
            var ipLock = await GetLockAsync(IpKey(ipAddress), Options.MaxFailuresPerIp);
            return (emailLock, ipLock) switch
            {
                (null, null) => null,
                ({ } e, null) => e,
                (null, { } i) => i,
                ({ } e, { } i) => e > i ? e : i,
            };
        }, fallback: null);

    public Task RegisterFailureAsync(string email, IPAddress? ipAddress) =>
        RedisFailOpen.RunAsync(logger, "comptage d'un échec de connexion", async () =>
        {
            await IncrementAsync(EmailKey(email));
            await IncrementAsync(IpKey(ipAddress));
        });

    public Task ResetAsync(string email) =>
        RedisFailOpen.RunAsync(logger, "remise à zéro des échecs de connexion", () => Db.KeyDeleteAsync(EmailKey(email)));

    private async Task<TimeSpan?> GetLockAsync(RedisKey key, int max)
    {
        var count = await Db.StringGetAsync(key);
        if (!count.HasValue || (long)count < max)
        {
            return null;
        }

        return await Db.KeyTimeToLiveAsync(key) ?? Window;
    }

    private async Task IncrementAsync(RedisKey key)
    {
        await Db.StringIncrementAsync(key);
        await Db.KeyExpireAsync(key, Window, ExpireWhen.HasNoExpiry);
    }

    private static RedisKey EmailKey(string email) => $"auth:fail:email:{SecretHashing.Sha256Hex(email)}";

    private static RedisKey IpKey(IPAddress? ip) => $"auth:fail:ip:{ip?.ToString() ?? "unknown"}";
}

/// <summary>Délai de 60 s entre deux envois + plafond journalier, par utilisateur et par usage.</summary>
internal sealed class RedisCodeSendLimiter(IConnectionMultiplexer redis, ILogger<RedisCodeSendLimiter> logger) : ICodeSendLimiter
{
    private static readonly TimeSpan Day = TimeSpan.FromHours(24);

    public Task<TimeSpan?> TryAcquireAsync(Guid userId, TokenPurpose purpose) =>
        RedisFailOpen.RunAsync<TimeSpan?>(logger, "délai anti-spam des codes", async () =>
        {
            var db = redis.GetDatabase();
            var cooldownKey = (RedisKey)$"code:cooldown:{purpose}:{userId:N}";
            var dailyKey = (RedisKey)$"code:daily:{purpose}:{userId:N}";

            if (!await db.StringSetAsync(cooldownKey, 1, CodeSendLimits.Cooldown, When.NotExists))
            {
                return await db.KeyTimeToLiveAsync(cooldownKey) ?? CodeSendLimits.Cooldown;
            }

            var sent = await db.StringIncrementAsync(dailyKey);
            await db.KeyExpireAsync(dailyKey, Day, ExpireWhen.HasNoExpiry);
            return sent > CodeSendLimits.MaxPerDay ? await db.KeyTimeToLiveAsync(dailyKey) ?? Day : null;
        }, fallback: null);
}

/// <summary>Liste de sessions révoquées, conservée le temps de vie d'un access token.</summary>
internal sealed class RedisRevokedSessionStore(
    IConnectionMultiplexer redis, IOptions<AuthOptions> options, ILogger<RedisRevokedSessionStore> logger) : IRevokedSessionStore
{
    public Task MarkRevokedAsync(IEnumerable<Guid> sessionIds) =>
        RedisFailOpen.RunAsync(logger, "publication des sessions révoquées", async () =>
        {
            var db = redis.GetDatabase();
            var ttl = options.Value.AccessTokenLifetime + TimeSpan.FromMinutes(1);
            foreach (var id in sessionIds)
            {
                await db.StringSetAsync(Key(id), 1, ttl);
            }
        });

    public Task<bool> IsRevokedAsync(Guid sessionId) =>
        RedisFailOpen.RunAsync(logger, "vérification de révocation", () => redis.GetDatabase().KeyExistsAsync(Key(sessionId)), fallback: false);

    private static RedisKey Key(Guid sessionId) => $"auth:revoked-sid:{sessionId:N}";
}
