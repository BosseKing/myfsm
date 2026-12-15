using System.Net;
using System.Net.Http.Json;
using FsmHub.IntegrationTests.Infrastructure;
using FsmHub.Modules.Traffic.Api;
using FsmHub.Modules.Traffic.Domain;
using FsmHub.Modules.Traffic.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FsmHub.IntegrationTests;

/// <summary>Robots d'IA et aspirateurs bloqués, faux Google refusé, limites de débit, bannissements, journal (IP, pays).</summary>
[Collection(TrafficCollection.Name)]
public sealed class TrafficTests(TrafficApiFactory factory)
{
    private const string Chrome = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0 Safari/537.36";
    private readonly ApiDriver _api = new(factory);

    private static string NewIp() => $"41.{Random.Shared.Next(1, 250)}.{Random.Shared.Next(1, 250)}.{Random.Shared.Next(1, 250)}";

    private async Task<HttpResponseMessage> GetAsync(string url, string ip, string? userAgent, string? accessToken = null, Dictionary<string, string>? headers = null)
    {
        using var client = factory.CreateApiClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add(TestClientIpStartupFilter.Header, ip);
        if (userAgent is not null) request.Headers.TryAddWithoutValidation("User-Agent", userAgent);
        if (accessToken is not null) request.Headers.Authorization = new("Bearer", accessToken);
        foreach (var (k, v) in headers ?? []) request.Headers.Add(k, v);
        return await client.SendAsync(request);
    }

    private async Task<List<TrafficRequest>> LoggedAsync(string ip)
    {
        // Le journal est écrit par lots (toutes les 2 s au plus).
        for (var i = 0; i < 30; i++)
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var rows = await scope.ServiceProvider.GetRequiredService<TrafficDbContext>().Requests.Where(r => r.Ip == ip).OrderBy(r => r.At).ToListAsync();
            if (rows.Count > 0) return rows;
            await Task.Delay(250);
        }

        return [];
    }

    [Fact]
    public async Task Browser_passes_and_the_visit_is_logged_without_query_string()
    {
        var ip = NewIp();
        var response = await GetAsync("/api/app/config?secret=jeton", ip, Chrome);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("noai", response.Headers.GetValues("X-Robots-Tag").Single());

        var row = Assert.Single(await LoggedAsync(ip));
        Assert.Equal("/api/app/config", row.Path);
        Assert.Equal(200, row.Status);
        Assert.Equal(ClientKind.Navigateur, row.ClientKind);
        Assert.Equal(TrafficDecision.Autorisee, row.Decision);
    }

    [Theory]
    [InlineData("Mozilla/5.0 AppleWebKit/537.36 (KHTML, like Gecko; compatible; GPTBot/1.2; +https://openai.com/gptbot)", "ai_bot_blocked")]
    [InlineData("Mozilla/5.0 (compatible; ClaudeBot/1.0; +claudebot@anthropic.com)", "ai_bot_blocked")]
    [InlineData("CCBot/2.0 (https://commoncrawl.org/faq/)", "ai_bot_blocked")]
    [InlineData("python-requests/2.32.3", "bot_blocked")]
    [InlineData("curl/8.5.0", "bot_blocked")]
    [InlineData(null, "bot_blocked")]
    public async Task Ai_bots_and_scrapers_are_refused(string? userAgent, string code)
    {
        var response = await GetAsync("/api/app/config", NewIp(), userAgent);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains(code, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Fake_googlebot_from_another_address_is_refused_and_logged_as_spoofing()
    {
        var ip = NewIp(); // une adresse qui n'appartient pas à Google : la vérification DNS échoue
        var response = await GetAsync("/api/app/config", ip, "Mozilla/5.0 (compatible; Googlebot/2.1; +http://www.google.com/bot.html)");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(TrafficDecision.UsurpationBloquee, Assert.Single(await LoggedAsync(ip)).Decision);
    }

    [Fact]
    public async Task Anonymous_flood_is_rate_limited_then_the_address_is_banned_until_an_admin_lifts_it()
    {
        var ip = NewIp();
        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 9; i++) statuses.Add((await GetAsync("/api/app/config", ip, Chrome)).StatusCode);

        Assert.All(statuses.Take(5), s => Assert.Equal(HttpStatusCode.OK, s));
        Assert.Contains(HttpStatusCode.TooManyRequests, statuses);
        // 3 dépassements : bannie (403), même avec un navigateur.
        Assert.Equal(HttpStatusCode.Forbidden, statuses[^1]);

        var admin = await _api.LoginAdminAsync();
        var bans = await (await _api.SendAsync(HttpMethod.Get, "/api/admin/traffic/bans", accessToken: admin.AccessToken)).Content.ReadFromJsonAsync<List<IpBanDto>>(Json.Options);
        Assert.Contains(bans!, b => b.Ip == ip && !b.Manual);

        Assert.Equal(HttpStatusCode.NoContent, (await _api.SendAsync(HttpMethod.Delete, $"/api/admin/traffic/bans/{ip}", accessToken: admin.AccessToken)).StatusCode);
        await Task.Delay(1100); // la fenêtre par minute est encore pleine : on vérifie seulement que la levée du bannissement est prise
        Assert.NotEqual(HttpStatusCode.Forbidden, (await GetAsync("/api/app/config", ip, Chrome)).StatusCode);
    }

    [Fact]
    public async Task Signed_in_users_are_limited_per_account_not_per_shared_address()
    {
        var ip = NewIp();
        var admin = await _api.LoginAdminAsync();
        for (var i = 0; i < 8; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await GetAsync("/api/auth/me", ip, Chrome, admin.AccessToken)).StatusCode);
        }
    }

    [Fact]
    public async Task Manual_ban_by_an_admin_blocks_the_address_and_is_listed()
    {
        var ip = NewIp();
        var admin = await _api.LoginAdminAsync();
        var ban = await _api.SendAsync(HttpMethod.Post, "/api/admin/traffic/bans", new BanIpRequest(ip, "Aspiration du site", 2), admin.AccessToken);
        Assert.Equal(HttpStatusCode.OK, ban.StatusCode);

        HttpStatusCode status = HttpStatusCode.OK;
        for (var i = 0; i < 20 && status != HttpStatusCode.Forbidden; i++)
        {
            status = (await GetAsync("/api/app/config", ip, Chrome)).StatusCode;
            if (status != HttpStatusCode.Forbidden) await Task.Delay(100);
        }

        Assert.Equal(HttpStatusCode.Forbidden, status);
        Assert.Equal(HttpStatusCode.BadRequest, (await _api.SendAsync(HttpMethod.Post, "/api/admin/traffic/bans", new BanIpRequest("pas-une-ip", "x", null), admin.AccessToken)).StatusCode);
    }

    [Fact]
    public async Task Page_check_for_nginx_logs_the_page_and_answers_403_to_robots()
    {
        var ip = NewIp();
        var ok = await GetAsync("/api/traffic/check", ip, Chrome, headers: new() { ["X-Original-URI"] = "/connexion?retour=/cours", ["X-Original-Method"] = "GET" });
        Assert.Equal(HttpStatusCode.NoContent, ok.StatusCode);
        Assert.Equal("/connexion", Assert.Single(await LoggedAsync(ip)).Path);

        var bot = await GetAsync("/api/traffic/check", NewIp(), "Mozilla/5.0 (compatible; PerplexityBot/1.0)", headers: new() { ["X-Original-URI"] = "/" });
        Assert.Equal(HttpStatusCode.Forbidden, bot.StatusCode);
    }

    [Fact]
    public async Task Summary_and_journal_are_for_admins_only()
    {
        var ip = NewIp();
        await GetAsync("/api/app/config", ip, Chrome);
        await GetAsync("/api/app/config", ip, "Mozilla/5.0 (compatible; GPTBot/1.2)");
        await LoggedAsync(ip);
        await Task.Delay(300);

        Assert.Equal(HttpStatusCode.Unauthorized, (await _api.SendAsync(HttpMethod.Get, "/api/admin/traffic/summary")).StatusCode);

        var admin = await _api.LoginAdminAsync();
        var response = await _api.SendAsync(HttpMethod.Get, "/api/admin/traffic/summary?hours=1", accessToken: admin.AccessToken);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        var summary = await response.Content.ReadFromJsonAsync<TrafficSummary>(Json.Options);
        Assert.True(summary!.Requests >= 2);
        Assert.True(summary.Blocked >= 1);
        Assert.Contains(summary.Bots, b => b.Name == "GPTBot" && b.Kind == ClientKind.RobotIa);
        Assert.Equal(90, summary.RetentionDays);

        var page = await (await _api.SendAsync(HttpMethod.Get, $"/api/admin/traffic/requests?ip={ip}", accessToken: admin.AccessToken)).Content.ReadFromJsonAsync<TrafficRequestPage>(Json.Options);
        Assert.Equal(2, page!.Items.Count);
        Assert.Contains(page.Items, r => r.Decision == TrafficDecision.IaBloquee);
    }
}
