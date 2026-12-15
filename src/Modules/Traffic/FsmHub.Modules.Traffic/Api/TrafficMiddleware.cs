using System.Diagnostics;
using System.Net;
using FsmHub.Modules.Traffic.Application;
using FsmHub.Modules.Traffic.Domain;
using FsmHub.Modules.Traffic.Infrastructure;
using FsmHub.SharedKernel.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace FsmHub.Modules.Traffic.Api;

/// <summary>
/// Chaque requête : verdict (IP bannie, robot d'IA, aspirateur, faux Google, limite de débit), puis journal (IP, pays,
/// chemin, statut, navigateur). « /api/traffic/check » est appelé par nginx pour chaque page du site (auth_request) :
/// la page demandée est dans X-Original-URI.
/// </summary>
internal sealed class TrafficMiddleware(
    RequestDelegate next,
    TrafficGuard guard,
    TrafficLogQueue log,
    ICountryLookup countries,
    IOptions<TrafficOptions> options,
    TimeProvider clock)
{
    public const string CheckPath = "/api/traffic/check";
    private const string RobotsTag = "noindex, nofollow, noarchive, noai, noimageai";

    public async Task InvokeAsync(HttpContext http)
    {
        var path = http.Request.Path.Value ?? "/";
        if (path is "/health" || path.StartsWith("/swagger", StringComparison.Ordinal) || path.StartsWith("/openapi", StringComparison.Ordinal))
        {
            await next(http);
            return;
        }

        var started = Stopwatch.GetTimestamp();
        var check = path == CheckPath;
        var ip = TrafficGuard.Normalize(http.Connection.RemoteIpAddress ?? IPAddress.None);
        var userAgent = http.Request.Headers.UserAgent.ToString();
        var userId = Guid.TryParse(http.User.FindFirst(AppClaims.UserId)?.Value, out var id) ? id : (Guid?)null;
        var verdict = await guard.EvaluateAsync(new TrafficContext(ip, userAgent, userId, PageCheck: check), http.RequestAborted);

        http.Response.Headers["X-Robots-Tag"] = RobotsTag;
        var status = StatusCodes.Status500InternalServerError;
        try
        {
            if (!verdict.Allowed)
            {
                // nginx (auth_request) ne comprend que 2xx, 401 et 403 : une limite dépassée y devient 403.
                status = verdict.Decision == TrafficDecision.LimiteDepassee && !check ? StatusCodes.Status429TooManyRequests : StatusCodes.Status403Forbidden;
                if (verdict.RetryAfter is { } retry) http.Response.Headers.RetryAfter = ((int)retry.TotalSeconds).ToString();
                await Reject(http, verdict, status);
            }
            else if (check)
            {
                status = StatusCodes.Status204NoContent;
                http.Response.StatusCode = status;
            }
            else
            {
                await next(http);
                status = http.Response.StatusCode;
            }
        }
        finally
        {
            // Trafic interne de la machine (vérification de santé du conteneur) : pas dans le journal.
            if (options.Value.LogEnabled && !IPAddress.IsLoopback(ip))
            {
                var (method, loggedPath) = check
                    ? (http.Request.Headers["X-Original-Method"].ToString() is { Length: > 0 } m ? m : "GET", http.Request.Headers["X-Original-URI"].ToString())
                    : (http.Request.Method, path);
                log.Enqueue(new TrafficRequest
                {
                    Id = Guid.CreateVersion7(),
                    At = clock.GetUtcNow(),
                    Ip = ip.ToString(),
                    Country = countries.Country(ip),
                    Method = Truncate(method, 10),
                    Path = Truncate(StripQuery(loggedPath.Length > 0 ? loggedPath : "/"), 300),
                    Status = status,
                    DurationMs = (int)Stopwatch.GetElapsedTime(started).TotalMilliseconds,
                    UserAgent = userAgent.Length == 0 ? null : Truncate(userAgent, 400),
                    ClientKind = verdict.Client.Kind,
                    BotName = verdict.Client.Name is { } name ? Truncate(name, 80) : null,
                    Decision = verdict.Decision,
                    UserId = userId,
                });
            }
        }
    }

    private static Task Reject(HttpContext http, TrafficVerdict verdict, int status)
    {
        var (code, detail) = verdict.Decision switch
        {
            TrafficDecision.IpBannie => ("ip_banned", "Accès temporairement bloqué pour cette adresse."),
            TrafficDecision.LimiteDepassee => ("rate_limited", "Trop de requêtes. Réessayez dans quelques instants."),
            TrafficDecision.IaBloquee => ("ai_bot_blocked", "Les robots d'intelligence artificielle ne sont pas autorisés sur myFsm."),
            _ => ("bot_blocked", "Accès réservé aux navigateurs et à l'application myFsm."),
        };
        return TypedResults.Problem(title: code, detail: detail, statusCode: status, extensions: new Dictionary<string, object?> { ["code"] = code })
            .ExecuteAsync(http);
    }

    private static string StripQuery(string path) => path.IndexOf('?') is var i and >= 0 ? path[..i] : path;

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];
}
