using System.Net;
using System.Security.Claims;
using FsmHub.Modules.Traffic.Application;
using FsmHub.Modules.Traffic.Domain;
using FsmHub.Modules.Traffic.Infrastructure;
using FsmHub.SharedKernel.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Traffic.Api;

public sealed record TrafficCount(string Key, long Requests);
public sealed record CountryStat(string? Country, long Requests, long Blocked);
public sealed record IpStat(string Ip, string? Country, long Requests, long Blocked, DateTimeOffset LastSeen);
public sealed record BotStat(string Name, ClientKind Kind, long Requests);
public sealed record HourStat(DateTimeOffset Hour, long Requests, long Blocked);

/// <summary>Vue d'ensemble du trafic sur une période (24 h par défaut).</summary>
public sealed record TrafficSummary(
    int Hours,
    long Requests,
    long UniqueIps,
    long Blocked,
    long RateLimited,
    long Banned,
    IReadOnlyList<TrafficCount> ByDecision,
    IReadOnlyList<CountryStat> Countries,
    IReadOnlyList<IpStat> TopIps,
    IReadOnlyList<BotStat> Bots,
    IReadOnlyList<HourStat> PerHour,
    bool GeoIpAvailable,
    int RetentionDays);

public sealed record TrafficRequestDto(
    Guid Id, DateTimeOffset At, string Ip, string? Country, string Method, string Path, int Status, int DurationMs,
    string? UserAgent, ClientKind ClientKind, string? BotName, TrafficDecision Decision, Guid? UserId);

public sealed record TrafficRequestPage(IReadOnlyList<TrafficRequestDto> Items, DateTimeOffset? NextBefore);

/// <summary>Une IP bannie : à la main (base) ou automatiquement (robot ou limite à répétition).</summary>
public sealed record IpBanDto(string Ip, string Reason, DateTimeOffset? ExpiresAt, bool Manual, DateTimeOffset? CreatedAt);

/// <summary>Bannir une IP : motif, durée en heures (vide = jusqu'à levée).</summary>
public sealed record BanIpRequest(string Ip, string Reason, int? Hours);

internal static class TrafficEndpoints
{
    public static IEndpointRouteBuilder MapTrafficEndpoints(this IEndpointRouteBuilder app)
    {
        // Appelé par nginx avant chaque page du site ; le verdict est rendu par le middleware.
        app.MapGet(TrafficMiddleware.CheckPath, () => TypedResults.NoContent()).AllowAnonymous().ExcludeFromDescription();

        var admin = app.MapGroup("/api/admin/traffic").WithTags("Traffic").RequireAuthorization(AuthPolicies.Admin);

        admin.MapGet("/summary", async (TrafficDbContext db, ICountryLookup countries, Microsoft.Extensions.Options.IOptions<TrafficOptions> options, TimeProvider clock, int? hours, CancellationToken ct) =>
            {
                var h = Math.Clamp(hours ?? 24, 1, 24 * 90);
                var since = clock.GetUtcNow().AddHours(-h);
                var q = db.Requests.AsNoTracking().Where(r => r.At >= since);
                var total = await q.LongCountAsync(ct);
                var uniqueIps = await q.Select(r => r.Ip).Distinct().LongCountAsync(ct);
                var byDecision = await q.GroupBy(r => r.Decision).Select(g => new { g.Key, Count = g.LongCount() }).ToListAsync(ct);
                // Regroupements traduits en SQL : tri sur les agrégats, mise en forme ensuite.
                var countries_ = (await q.GroupBy(r => r.Country)
                    .Select(g => new { g.Key, Requests = g.LongCount(), Blocked = g.LongCount(r => r.Decision != TrafficDecision.Autorisee) })
                    .OrderByDescending(x => x.Requests).Take(30).ToListAsync(ct))
                    .Select(x => new CountryStat(x.Key, x.Requests, x.Blocked)).ToList();
                var topIps = (await q.GroupBy(r => new { r.Ip, r.Country })
                    .Select(g => new { g.Key.Ip, g.Key.Country, Requests = g.LongCount(), Blocked = g.LongCount(r => r.Decision != TrafficDecision.Autorisee), Last = g.Max(r => r.At) })
                    .OrderByDescending(x => x.Requests).Take(20).ToListAsync(ct))
                    .Select(x => new IpStat(x.Ip, x.Country, x.Requests, x.Blocked, x.Last)).ToList();
                var bots = (await q.Where(r => r.BotName != null && r.ClientKind != ClientKind.Application)
                    .GroupBy(r => new { r.BotName, r.ClientKind })
                    .Select(g => new { g.Key.BotName, g.Key.ClientKind, Requests = g.LongCount() })
                    .OrderByDescending(x => x.Requests).Take(20).ToListAsync(ct))
                    .Select(x => new BotStat(x.BotName!, x.ClientKind, x.Requests)).ToList();
                var hourly = await q.GroupBy(r => new { r.At.Year, r.At.Month, r.At.Day, r.At.Hour })
                    .Select(g => new { g.Key.Year, g.Key.Month, g.Key.Day, g.Key.Hour, Requests = g.LongCount(), Blocked = g.LongCount(r => r.Decision != TrafficDecision.Autorisee) })
                    .ToListAsync(ct);
                var perHour = hourly
                    .Select(x => new HourStat(new DateTimeOffset(x.Year, x.Month, x.Day, x.Hour, 0, 0, TimeSpan.Zero), x.Requests, x.Blocked))
                    .OrderBy(x => x.Hour).ToList();
                long Count(params TrafficDecision[] d) => byDecision.Where(x => d.Contains(x.Key)).Sum(x => x.Count);
                return TypedResults.Ok(new TrafficSummary(
                    h, total, uniqueIps,
                    Count(TrafficDecision.RobotBloque, TrafficDecision.IaBloquee, TrafficDecision.UsurpationBloquee),
                    Count(TrafficDecision.LimiteDepassee), Count(TrafficDecision.IpBannie),
                    [.. byDecision.Select(x => new TrafficCount(x.Key.ToString(), x.Count)).OrderByDescending(x => x.Requests)],
                    countries_, topIps, bots, perHour,
                    countries.Available, options.Value.RetentionDays));
            })
            .WithName("GetTrafficSummary")
            .WithSummary("Trafic sur les dernières heures (24 par défaut) : décisions, pays, IP, robots, requêtes par heure.");

        admin.MapGet("/requests", async (TrafficDbContext db, string? ip, string? country, TrafficDecision? decision, ClientKind? kind, bool? blocked, DateTimeOffset? before, int? limit, CancellationToken ct) =>
            {
                var q = db.Requests.AsNoTracking();
                if (!string.IsNullOrWhiteSpace(ip)) q = q.Where(r => r.Ip == ip.Trim());
                if (!string.IsNullOrWhiteSpace(country)) q = q.Where(r => r.Country == country.Trim().ToUpperInvariant());
                if (decision is { } d) q = q.Where(r => r.Decision == d);
                if (kind is { } k) q = q.Where(r => r.ClientKind == k);
                if (blocked == true) q = q.Where(r => r.Decision != TrafficDecision.Autorisee);
                if (before is { } b) q = q.Where(r => r.At < b);
                var size = Math.Clamp(limit ?? 100, 1, 500);
                var items = await q.OrderByDescending(r => r.At).Take(size)
                    .Select(r => new TrafficRequestDto(r.Id, r.At, r.Ip, r.Country, r.Method, r.Path, r.Status, r.DurationMs, r.UserAgent, r.ClientKind, r.BotName, r.Decision, r.UserId))
                    .ToListAsync(ct);
                return TypedResults.Ok(new TrafficRequestPage(items, items.Count == size ? items[^1].At : null));
            })
            .WithName("ListTrafficRequests")
            .WithSummary("Journal des requêtes, du plus récent au plus ancien ; filtres : IP, pays, décision, type de client, bloquées.");

        admin.MapGet("/bans", async (TrafficDbContext db, ITrafficCounters counters, TimeProvider clock, CancellationToken ct) =>
            {
                var now = clock.GetUtcNow();
                var manual = await db.Bans.AsNoTracking().Where(b => b.ExpiresAt == null || b.ExpiresAt > now).ToListAsync(ct);
                IReadOnlyList<AutomaticBan> automatic;
                try
                {
                    automatic = await counters.ListBansAsync(ct);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    automatic = [];
                }

                return TypedResults.Ok<IReadOnlyList<IpBanDto>>([
                    .. manual.Select(b => new IpBanDto(b.Ip, b.Reason, b.ExpiresAt, true, b.CreatedAt)),
                    .. automatic.Where(a => manual.All(m => m.Ip != a.Ip)).Select(a => new IpBanDto(a.Ip, a.Reason, a.ExpiresAt, false, null)),
                ]);
            })
            .WithName("ListIpBans")
            .WithSummary("IP bannies : manuelles (jusqu'à une date ou levée) et automatiques (robots, limite de débit).");

        admin.MapPost("/bans", async Task<Results<Ok<IpBanDto>, ProblemHttpResult>> (BanIpRequest body, TrafficDbContext db, IManualBans bans, TimeProvider clock, ClaimsPrincipal user, CancellationToken ct) =>
            {
                if (!IPAddress.TryParse(body.Ip?.Trim(), out var parsed)) return Invalid("invalid_ip", "Adresse IP invalide.");
                if (string.IsNullOrWhiteSpace(body.Reason) || body.Reason.Length > 300) return Invalid("invalid_reason", "Indiquez un motif (300 caractères au plus).");
                if (body.Hours is <= 0 or > 24 * 365) return Invalid("invalid_duration", "Durée entre 1 heure et 1 an, ou vide pour une durée illimitée.");
                var ip = TrafficGuard.Normalize(parsed).ToString();
                var now = clock.GetUtcNow();
                var ban = await db.Bans.FindAsync([ip], ct);
                if (ban is null)
                {
                    ban = new IpBan { Ip = ip, CreatedAt = now, CreatedBy = Guid.TryParse(user.FindFirst(AppClaims.UserId)?.Value, out var id) ? id : null };
                    db.Bans.Add(ban);
                }

                ban.Reason = body.Reason.Trim();
                ban.ExpiresAt = body.Hours is { } h ? now.AddHours(h) : null;
                await db.SaveChangesAsync(ct);
                bans.Invalidate();
                return TypedResults.Ok(new IpBanDto(ban.Ip, ban.Reason, ban.ExpiresAt, true, ban.CreatedAt));
            })
            .WithName("BanIp")
            .WithSummary("Bannir une IP (motif, durée en heures ; vide = jusqu'à levée).");

        admin.MapDelete("/bans/{ip}", async (string ip, TrafficDbContext db, IManualBans bans, ITrafficCounters counters, CancellationToken ct) =>
            {
                var key = IPAddress.TryParse(ip, out var parsed) ? TrafficGuard.Normalize(parsed).ToString() : ip;
                await db.Bans.Where(b => b.Ip == key).ExecuteDeleteAsync(ct);
                bans.Invalidate();
                try
                {
                    await counters.UnbanAsync(key, ct);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // Redis indisponible : le bannissement automatique expirera seul.
                }

                return TypedResults.NoContent();
            })
            .WithName("UnbanIp")
            .WithSummary("Lever le bannissement d'une IP (manuel et automatique).");

        return app;
    }

    private static ProblemHttpResult Invalid(string code, string detail) =>
        TypedResults.Problem(title: code, detail: detail, statusCode: StatusCodes.Status400BadRequest, extensions: new Dictionary<string, object?> { ["code"] = code });
}
