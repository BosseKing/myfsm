using System.Net;
using System.Threading.Channels;
using FsmHub.Modules.Traffic.Application;
using FsmHub.Modules.Traffic.Domain;
using MaxMind.GeoIP2;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace FsmHub.Modules.Traffic.Infrastructure;

/// <summary>Schéma traffic : journal des requêtes (90 jours) et bannissements manuels.</summary>
internal sealed class TrafficDbContext(DbContextOptions<TrafficDbContext> options) : DbContext(options)
{
    public const string Schema = "traffic";

    public DbSet<TrafficRequest> Requests => Set<TrafficRequest>();
    public DbSet<IpBan> Bans => Set<IpBan>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.Entity<TrafficRequest>(b =>
        {
            b.ToTable("requests");
            b.HasKey(r => r.Id);
            b.Property(r => r.Id).ValueGeneratedNever();
            b.Property(r => r.Ip).HasMaxLength(45);
            b.Property(r => r.Country).HasMaxLength(8);
            b.Property(r => r.Method).HasMaxLength(10);
            b.Property(r => r.Path).HasMaxLength(300);
            b.Property(r => r.UserAgent).HasMaxLength(400);
            b.Property(r => r.BotName).HasMaxLength(80);
            b.Property(r => r.ClientKind).HasConversion<string>().HasMaxLength(20);
            b.Property(r => r.Decision).HasConversion<string>().HasMaxLength(20);
            b.HasIndex(r => r.At);
            b.HasIndex(r => new { r.Ip, r.At });
            b.HasIndex(r => new { r.Decision, r.At });
        });
        modelBuilder.Entity<IpBan>(b =>
        {
            b.ToTable("ip_bans");
            b.HasKey(x => x.Ip);
            b.Property(x => x.Ip).HasMaxLength(45);
            b.Property(x => x.Reason).HasMaxLength(300);
        });
    }

    internal static void Configure(DbContextOptionsBuilder builder, string connectionString) =>
        builder
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", Schema))
            .UseSnakeCaseNamingConvention();
}

/// <summary>Utilisé uniquement par « dotnet ef » pour générer les migrations.</summary>
internal sealed class TrafficDbContextDesignFactory : IDesignTimeDbContextFactory<TrafficDbContext>
{
    public TrafficDbContext CreateDbContext(string[] args)
    {
        var builder = new DbContextOptionsBuilder<TrafficDbContext>();
        TrafficDbContext.Configure(builder, Environment.GetEnvironmentVariable("ConnectionStrings__Postgres")
            ?? "Host=localhost;Database=fsmhub;Username=fsmhub;Password=design-time-only");
        return new TrafficDbContext(builder.Options);
    }
}

/// <summary>Compteurs à fenêtre fixe et bannissements automatiques dans Redis (partagés entre instances).</summary>
internal sealed class RedisTrafficCounters(IConnectionMultiplexer redis) : ITrafficCounters
{
    private const string Prefix = "traffic:";
    private IDatabase Db => redis.GetDatabase();

    public async Task<long> IncrementAsync(string key, TimeSpan window, CancellationToken ct)
    {
        var k = Prefix + key;
        var value = await Db.StringIncrementAsync(k);
        if (value == 1) await Db.KeyExpireAsync(k, window);
        return value;
    }

    public async Task<bool> IsBannedAsync(string ip, CancellationToken ct) => await Db.KeyExistsAsync(Prefix + "ban:" + ip);

    public Task BanAsync(string ip, TimeSpan duration, string reason, CancellationToken ct) => Db.StringSetAsync(Prefix + "ban:" + ip, reason, duration);

    public Task UnbanAsync(string ip, CancellationToken ct) =>
        Task.WhenAll(Db.KeyDeleteAsync(Prefix + "ban:" + ip), Db.KeyDeleteAsync(Prefix + "strikes:" + ip), Db.KeyDeleteAsync(Prefix + "blocked:" + ip));

    public async Task<IReadOnlyList<AutomaticBan>> ListBansAsync(CancellationToken ct)
    {
        var bans = new List<AutomaticBan>();
        foreach (var endpoint in redis.GetEndPoints())
        {
            await foreach (var key in redis.GetServer(endpoint).KeysAsync(pattern: Prefix + "ban:*", pageSize: 500))
            {
                var reason = await Db.StringGetAsync(key);
                var ttl = await Db.KeyTimeToLiveAsync(key);
                bans.Add(new(key.ToString()[(Prefix.Length + 4)..], reason.ToString(), ttl is { } t ? DateTimeOffset.UtcNow + t : null));
            }
        }

        return bans;
    }
}

/// <summary>Bannissements manuels : relus depuis la base toutes les 30 s (ou aussitôt après une modification).</summary>
internal sealed partial class ManualBans(IServiceScopeFactory scopes, TimeProvider clock, ILogger<ManualBans> logger) : BackgroundService, IManualBans
{
    private volatile IReadOnlyDictionary<string, DateTimeOffset?> _bans = new Dictionary<string, DateTimeOffset?>();
    private readonly SemaphoreSlim _refresh = new(0);

    public bool IsBanned(string ip) => _bans.TryGetValue(ip, out var until) && (until is null || until > clock.GetUtcNow());

    public void Invalidate() => _refresh.Release();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<TrafficDbContext>();
                _bans = await db.Bans.AsNoTracking().ToDictionaryAsync(b => b.Ip, b => b.ExpiresAt, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogRefreshFailed(logger, ex);
            }

            try
            {
                await _refresh.WaitAsync(TimeSpan.FromSeconds(30), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Lecture des IP bannies impossible.")]
    private static partial void LogRefreshFailed(ILogger logger, Exception exception);
}

/// <summary>
/// Vérification d'un robot de moteur de recherche (méthode officielle de Google) : le nom inverse de l'adresse doit être
/// dans un domaine du moteur, et ce nom doit pointer vers la même adresse. Résultat gardé 24 h (6 h si négatif).
/// </summary>
internal sealed class DnsSearchBotVerifier(IMemoryCache cache) : ISearchBotVerifier
{
    public async Task<bool> VerifyAsync(IPAddress ip, SearchEngine engine, CancellationToken ct)
    {
        var key = $"searchbot:{engine.Name}:{ip}";
        if (cache.TryGetValue(key, out bool known)) return known;
        var ok = await CheckAsync(ip, engine, ct);
        cache.Set(key, ok, ok ? TimeSpan.FromHours(24) : TimeSpan.FromHours(6));
        return ok;
    }

    private static async Task<bool> CheckAsync(IPAddress ip, SearchEngine engine, CancellationToken ct)
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(3));
            var host = (await Dns.GetHostEntryAsync(ip.ToString(), timeout.Token)).HostName.TrimEnd('.').ToLowerInvariant();
            if (!engine.Domains.Any(d => host == d || host.EndsWith("." + d, StringComparison.Ordinal))) return false;
            var addresses = await Dns.GetHostAddressesAsync(host, timeout.Token);
            return addresses.Any(a => TrafficGuard.Normalize(a).Equals(TrafficGuard.Normalize(ip)));
        }
        catch (Exception ex) when (ex is System.Net.Sockets.SocketException or OperationCanceledException or ArgumentException)
        {
            return false;
        }
    }
}

/// <summary>Pays d'une adresse avec une base locale au format MaxMind (DB-IP Lite ou GeoLite2) ; aucune requête en ligne.</summary>
internal sealed partial class GeoIpCountryLookup : ICountryLookup, IDisposable
{
    private readonly DatabaseReader? _reader;

    public GeoIpCountryLookup(IOptions<TrafficOptions> options, ILogger<GeoIpCountryLookup> logger)
    {
        var path = options.Value.GeoIpDatabase;
        if (string.IsNullOrWhiteSpace(path)) return;
        if (!File.Exists(path))
        {
            LogMissing(logger, path);
            return;
        }

        _reader = new DatabaseReader(path, MaxMind.Db.FileAccessMode.Memory);
    }

    public bool Available => _reader is not null;

    public string? Country(IPAddress ip)
    {
        ip = TrafficGuard.Normalize(ip);
        if (IPAddress.IsLoopback(ip) || IsPrivate(ip)) return "LOCAL";
        if (_reader is null) return null;
        try
        {
            return _reader.TryCountry(ip, out var r) ? r?.Country.IsoCode : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    public static bool IsPrivate(IPAddress ip)
    {
        if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6) return ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || ip.IsIPv6UniqueLocal;
        var b = ip.GetAddressBytes();
        return b[0] == 10 || (b[0] == 172 && b[1] is >= 16 and <= 31) || (b[0] == 192 && b[1] == 168) || (b[0] == 169 && b[1] == 254) || (b[0] == 100 && b[1] is >= 64 and <= 127);
    }

    public void Dispose() => _reader?.Dispose();

    [LoggerMessage(Level = LogLevel.Warning, Message = "Base IP → pays introuvable ({Path}) : le pays des visites restera inconnu.")]
    private static partial void LogMissing(ILogger logger, string path);
}

/// <summary>File d'écriture du journal : la requête n'attend jamais la base (au pire, les plus anciennes entrées sont perdues).</summary>
internal sealed class TrafficLogQueue
{
    private readonly Channel<TrafficRequest> _channel = Channel.CreateBounded<TrafficRequest>(new BoundedChannelOptions(20_000)
    {
        FullMode = BoundedChannelFullMode.DropOldest,
        SingleReader = true,
    });

    public void Enqueue(TrafficRequest request) => _channel.Writer.TryWrite(request);

    public ChannelReader<TrafficRequest> Reader => _channel.Reader;
}

/// <summary>Écrit le journal par lots (500 lignes ou toutes les 2 s) et efface chaque nuit ce qui dépasse la durée de conservation.</summary>
internal sealed partial class TrafficLogWriter(
    TrafficLogQueue queue,
    IServiceScopeFactory scopes,
    IOptions<TrafficOptions> options,
    TimeProvider clock,
    ILogger<TrafficLogWriter> logger) : BackgroundService
{
    private DateTimeOffset _nextPurge = DateTimeOffset.MinValue;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var batch = new List<TrafficRequest>(500);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var wait = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                wait.CancelAfter(TimeSpan.FromSeconds(2));
                while (batch.Count < 500 && await queue.Reader.WaitToReadAsync(wait.Token))
                {
                    while (batch.Count < 500 && queue.Reader.TryRead(out var item)) batch.Add(item);
                }
            }
            catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested)
            {
                // Délai de 2 s écoulé : on écrit ce qu'on a.
            }
            catch (OperationCanceledException)
            {
                break;
            }

            await FlushAsync(batch, stoppingToken);
            await PurgeIfDueAsync(stoppingToken);
        }

        // Arrêt du serveur : dernières lignes.
        while (queue.Reader.TryRead(out var item)) batch.Add(item);
        await FlushAsync(batch, CancellationToken.None);
    }

    private async Task FlushAsync(List<TrafficRequest> batch, CancellationToken ct)
    {
        if (batch.Count == 0) return;
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<TrafficDbContext>();
            db.Requests.AddRange(batch);
            await db.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogWriteFailed(logger, ex, batch.Count);
        }
        finally
        {
            batch.Clear();
        }
    }

    private async Task PurgeIfDueAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        if (now < _nextPurge) return;
        _nextPurge = now.AddHours(6);
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<TrafficDbContext>();
            var limit = now.AddDays(-Math.Max(1, options.Value.RetentionDays));
            var deleted = await db.Requests.Where(r => r.At < limit).ExecuteDeleteAsync(ct);
            await db.Bans.Where(b => b.ExpiresAt != null && b.ExpiresAt < now).ExecuteDeleteAsync(ct);
            if (deleted > 0) LogPurged(logger, deleted);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogPurgeFailed(logger, ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Journal du trafic : {Count} lignes non écrites.")]
    private static partial void LogWriteFailed(ILogger logger, Exception exception, int count);

    [LoggerMessage(Level = LogLevel.Information, Message = "Journal du trafic : {Count} lignes anciennes effacées.")]
    private static partial void LogPurged(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Effacement du journal du trafic impossible.")]
    private static partial void LogPurgeFailed(ILogger logger, Exception exception);
}
