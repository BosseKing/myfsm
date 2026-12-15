using System.Net;
using FsmHub.Modules.Traffic.Domain;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FsmHub.Modules.Traffic.Application;

/// <summary>Réglages (section « Traffic »).</summary>
public sealed class TrafficOptions
{
    public const string Section = "Traffic";

    /// <summary>Protection active (blocage des robots, limites, bannissements). Le journal suit <see cref="LogEnabled"/>.</summary>
    public bool Enabled { get; set; } = true;

    public bool LogEnabled { get; set; } = true;

    /// <summary>Requêtes par minute sans compte, par adresse IP (assez haut pour une salle derrière une même IP).</summary>
    public int AnonymousPerMinute { get; set; } = 300;

    /// <summary>Requêtes par minute pour un compte connecté.</summary>
    public int AuthenticatedPerMinute { get; set; } = 600;

    /// <summary>Dépassements de limite en 10 min avant bannissement automatique de l'IP.</summary>
    public int StrikesBeforeBan { get; set; } = 5;

    /// <summary>
    /// Requêtes de robots bloqués en 10 min avant bannissement automatique de l'IP ; 0 = jamais (par défaut) : le robot
    /// est déjà refusé à chaque requête, et bannir l'adresse priverait tous ceux qui la partagent (Wi-Fi de la faculté).
    /// </summary>
    public int BlockedBeforeBan { get; set; }

    public int BanMinutes { get; set; } = 60;

    /// <summary>Moteurs de recherche admis (après vérification DNS) : Google seulement par défaut.</summary>
    public string[] AllowedSearchEngines { get; set; } = ["Google"];

    /// <summary>Réseaux de confiance (CIDR), jamais limités ni bannis : par exemple le réseau de la faculté.</summary>
    public string[] TrustedNetworks { get; set; } = [];

    /// <summary>Base « IP → pays » au format MaxMind (.mmdb) : DB-IP Lite ou GeoLite2.</summary>
    public string? GeoIpDatabase { get; set; }

    public int RetentionDays { get; set; } = 90;
}

/// <summary>
/// Une requête à juger : adresse, User-Agent, compte connecté. PageCheck : contrôle d'une page du site par nginx (la coquille
/// de l'application, sans données) : robots et bannissements manuels seulement, ni limite de débit ni bannissement automatique.
/// </summary>
public sealed record TrafficContext(IPAddress Ip, string? UserAgent, Guid? UserId, bool PageCheck = false);

/// <summary>Verdict : décision, qui est le client, et attente conseillée (limite dépassée).</summary>
public sealed record TrafficVerdict(TrafficDecision Decision, ClientIdentity Client, TimeSpan? RetryAfter = null)
{
    public bool Allowed => Decision == TrafficDecision.Autorisee;
}

/// <summary>Compteurs et bannissements automatiques partagés (Redis).</summary>
public interface ITrafficCounters
{
    /// <summary>Incrémente un compteur à fenêtre fixe et renvoie sa valeur.</summary>
    Task<long> IncrementAsync(string key, TimeSpan window, CancellationToken ct);

    Task<bool> IsBannedAsync(string ip, CancellationToken ct);
    Task BanAsync(string ip, TimeSpan duration, string reason, CancellationToken ct);
    Task UnbanAsync(string ip, CancellationToken ct);
    Task<IReadOnlyList<AutomaticBan>> ListBansAsync(CancellationToken ct);
}

public sealed record AutomaticBan(string Ip, string Reason, DateTimeOffset? ExpiresAt);

/// <summary>Bannissements manuels (base de données), gardés en mémoire.</summary>
public interface IManualBans
{
    bool IsBanned(string ip);
    void Invalidate();
}

/// <summary>Vérifie qu'une adresse appartient bien au moteur annoncé (DNS inverse puis direct).</summary>
public interface ISearchBotVerifier
{
    Task<bool> VerifyAsync(IPAddress ip, SearchEngine engine, CancellationToken ct);
}

/// <summary>Pays d'une adresse IP (base locale, aucun service en ligne).</summary>
public interface ICountryLookup
{
    /// <summary>Une base IP → pays est chargée.</summary>
    bool Available { get; }

    string? Country(IPAddress ip);
}

/// <summary>
/// Décide pour chaque requête : IP bannie, robot d'IA, aspirateur, faux Google, limite de débit. En cas de panne de Redis,
/// on laisse passer (le site reste disponible) : le blocage des robots par User-Agent continue de fonctionner.
/// </summary>
public sealed partial class TrafficGuard(
    IOptions<TrafficOptions> options,
    ITrafficCounters counters,
    IManualBans manualBans,
    ISearchBotVerifier verifier,
    ILogger<TrafficGuard> logger)
{
    private static readonly TimeSpan Minute = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan StrikeWindow = TimeSpan.FromMinutes(10);
    private readonly TrafficOptions _o = options.Value;
    private readonly IReadOnlyList<IPNetwork> _trusted = ParseNetworks(options.Value.TrustedNetworks);

    public bool IsTrusted(IPAddress ip) => IPAddress.IsLoopback(ip) || _trusted.Any(n => n.Contains(Normalize(ip)));

    public async Task<TrafficVerdict> EvaluateAsync(TrafficContext request, CancellationToken ct)
    {
        var client = BotClassifier.Classify(request.UserAgent);
        if (!_o.Enabled || IsTrusted(request.Ip)) return new(TrafficDecision.Autorisee, client);
        var ip = Normalize(request.Ip).ToString();

        // 1. IP bannie : à la main (en mémoire) pour tous ; automatiquement (Redis) pour les requêtes API sans compte
        //    seulement, pour qu'un ban sur une IP partagée ne coupe pas les étudiants connectés.
        var anonymousApi = request.UserId is null && !request.PageCheck;
        if (manualBans.IsBanned(ip) || (anonymousApi && await SafeAsync(() => counters.IsBannedAsync(ip, ct), false)))
            return new(TrafficDecision.IpBannie, client);

        // 2. Robots : décidé sans Redis, donc toujours appliqué.
        var blocked = client.Kind switch
        {
            ClientKind.RobotIa => TrafficDecision.IaBloquee,
            ClientKind.Aspirateur or ClientKind.Robot or ClientKind.Vide => TrafficDecision.RobotBloque,
            ClientKind.MoteurRecherche => await JudgeSearchEngineAsync(request.Ip, client.Engine!, ct),
            _ => (TrafficDecision?)null,
        };
        if (blocked is { } decision)
        {
            if (_o.BlockedBeforeBan > 0) await SafeAsync(async () =>
            {
                if (await counters.IncrementAsync($"blocked:{ip}", StrikeWindow, ct) >= _o.BlockedBeforeBan)
                {
                    await counters.BanAsync(ip, TimeSpan.FromMinutes(_o.BanMinutes), $"Robot bloqué à répétition ({client.Name ?? client.Kind.ToString()})", ct);
                    LogAutoBan(logger, ip, client.Name ?? client.Kind.ToString());
                }

                return true;
            }, false);
            return new(decision, client);
        }

        // 3. Limite de débit : par compte s'il est connecté (plusieurs étudiants derrière une même IP), sinon par IP.
        //    Pages du site : rien de plus (nginx limite déjà le débit par IP, et la page ne contient aucune donnée).
        if (request.PageCheck) return new(TrafficDecision.Autorisee, client);
        var (key, limit) = request.UserId is { } user ? ($"rate:u:{user:N}", _o.AuthenticatedPerMinute) : ($"rate:ip:{ip}", _o.AnonymousPerMinute);
        var limited = await SafeAsync(async () =>
        {
            if (await counters.IncrementAsync(key, Minute, ct) <= limit) return false;
            if (request.UserId is null && await counters.IncrementAsync($"strikes:{ip}", StrikeWindow, ct) >= _o.StrikesBeforeBan)
            {
                await counters.BanAsync(ip, TimeSpan.FromMinutes(_o.BanMinutes), "Trop de requêtes (limite dépassée à répétition)", ct);
                LogAutoBan(logger, ip, "limite de débit");
            }

            return true;
        }, false);
        if (limited) return new(TrafficDecision.LimiteDepassee, client, Minute);

        return new(TrafficDecision.Autorisee, client);
    }

    /// <summary>Redis indisponible : on n'empêche pas le site de fonctionner (valeur par défaut, avertissement).</summary>
    private async Task<T> SafeAsync<T>(Func<Task<T>> action, T fallback)
    {
        try
        {
            return await action();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogCountersUnavailable(logger, ex);
            return fallback;
        }
    }

    private async Task<TrafficDecision?> JudgeSearchEngineAsync(IPAddress ip, SearchEngine engine, CancellationToken ct)
    {
        // Moteur non admis : bloqué sans vérification. Moteur admis : seulement depuis ses propres adresses.
        if (!_o.AllowedSearchEngines.Contains(engine.Name, StringComparer.OrdinalIgnoreCase)) return TrafficDecision.RobotBloque;
        var verified = engine.Domains.Length > 0 && await verifier.VerifyAsync(ip, engine, ct);
        return verified ? null : TrafficDecision.UsurpationBloquee;
    }

    /// <summary>IPv4 transportée en IPv6 (« ::ffff:1.2.3.4 ») ramenée à l'IPv4.</summary>
    public static IPAddress Normalize(IPAddress ip) => ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip;

    private static IReadOnlyList<IPNetwork> ParseNetworks(string[] networks) =>
        [.. networks.Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => IPNetwork.Parse(n.Trim()))];

    [LoggerMessage(Level = LogLevel.Warning, Message = "IP {Ip} bannie automatiquement ({Reason}).")]
    private static partial void LogAutoBan(ILogger logger, string ip, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Compteurs de trafic indisponibles (Redis) : requête autorisée.")]
    private static partial void LogCountersUnavailable(ILogger logger, Exception exception);
}
