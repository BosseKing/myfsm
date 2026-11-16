using System.Net;
using FsmHub.IntegrationTests.Infrastructure;
using FsmHub.Modules.Identity.Application;
using Microsoft.Extensions.Logging;

namespace FsmHub.IntegrationTests;

/// <summary>Redis injoignable : l'application reste utilisable (fail-open) et logge des avertissements.</summary>
[Collection(RedisDownCollection.Name)]
public sealed class RedisDownTests(RedisDownApiFactory factory)
{
    private readonly ApiDriver _api = new(factory);

    [Fact]
    public async Task Authentication_keeps_working_and_warnings_are_logged()
    {
        var student = await _api.RegisterAsync(factory.GroupIds["LEEA1TD1TP1"]);

        // Échec de connexion : compteur anti force brute ignoré, réponse normale.
        var wrong = await _api.SendAsync(HttpMethod.Post, "/api/auth/login", new LoginRequest(student.Email, "mauvais-mdp"));
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);

        var session = await _api.LoginAsync(student.Email, student.Password);

        // Vérification de révocation (Redis) en fail-open : l'access token est accepté.
        await _api.GetMeAsync(session);

        // Envoi de code : délai anti-spam en fail-open.
        var send = await _api.SendAsync(HttpMethod.Post, "/api/verification/university-email",
            new StartUniversityVerificationRequest(ApiDriver.UniqueUniversityEmail()), session.AccessToken);
        Assert.Equal(HttpStatusCode.Accepted, send.StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await _api.RefreshAsync(session)).StatusCode);

        // Logout : la session est révoquée en base, le refresh est donc refusé même sans Redis.
        var logout = await _api.SendAsync(HttpMethod.Post, "/api/auth/logout", refreshCookie: session.RefreshCookie);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _api.RefreshAsync(session)).StatusCode);

        var warnings = factory.Logs.Entries.Where(l => l.Level == LogLevel.Warning && l.Message.Contains("Redis indisponible")).ToList();
        Assert.Contains(warnings, w => w.Message.Contains("vérification de révocation"));
        Assert.Contains(warnings, w => w.Message.Contains("comptage d'un échec de connexion"));
        Assert.Contains(warnings, w => w.Message.Contains("délai anti-spam des codes"));
    }

    [Fact]
    public async Task Health_check_reports_redis_as_unhealthy()
    {
        var response = await _api.SendAsync(HttpMethod.Get, "/health");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }
}
