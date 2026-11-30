using System.Net;
using FsmHub.Modules.Traffic.Application;
using FsmHub.Modules.Traffic.Domain;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace FsmHub.UnitTests.Traffic;

public sealed class BotClassifierTests
{
    [Theory]
    [InlineData("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0 Safari/537.36", ClientKind.Navigateur)]
    [InlineData("Mozilla/5.0 (iPhone; CPU iPhone OS 18_1 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.1 Mobile/15E148 Safari/604.1", ClientKind.Navigateur)]
    [InlineData("myFsm-mobile/1.0 (Android)", ClientKind.Application)]
    [InlineData("Dart/3.12 (dart:io)", ClientKind.Application)]
    [InlineData("Mozilla/5.0 AppleWebKit/537.36 (KHTML, like Gecko; compatible; GPTBot/1.2; +https://openai.com/gptbot)", ClientKind.RobotIa)]
    [InlineData("Mozilla/5.0 AppleWebKit/537.36 (KHTML, like Gecko; compatible; ClaudeBot/1.0; +claudebot@anthropic.com)", ClientKind.RobotIa)]
    [InlineData("CCBot/2.0 (https://commoncrawl.org/faq/)", ClientKind.RobotIa)]
    [InlineData("Mozilla/5.0 (compatible; PerplexityBot/1.0; +https://perplexity.ai/perplexitybot)", ClientKind.RobotIa)]
    [InlineData("Mozilla/5.0 (Linux; Android 5.0) AppleWebKit/537.36 (KHTML, like Gecko) Mobile Safari/537.36 (compatible; Bytespider; spider-feedback@bytedance.com)", ClientKind.RobotIa)]
    [InlineData("Mozilla/5.0 (compatible; GoogleOther)", ClientKind.RobotIa)]
    [InlineData("Mozilla/5.0 (compatible; Googlebot/2.1; +http://www.google.com/bot.html)", ClientKind.MoteurRecherche)]
    [InlineData("Mozilla/5.0 (compatible; bingbot/2.0; +http://www.bing.com/bingbot.htm)", ClientKind.MoteurRecherche)]
    [InlineData("curl/8.5.0", ClientKind.Aspirateur)]
    [InlineData("python-requests/2.32.3", ClientKind.Aspirateur)]
    [InlineData("Scrapy/2.11 (+https://scrapy.org)", ClientKind.RobotIa)]
    [InlineData("Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/537.36 (KHTML, like Gecko) HeadlessChrome/131.0 Safari/537.36", ClientKind.Aspirateur)]
    [InlineData("Mozilla/5.0 (compatible; AhrefsBot/7.0; +http://ahrefs.com/robot/)", ClientKind.Robot)]
    [InlineData("SomeCustomClient/1.0", ClientKind.Robot)]
    [InlineData("", ClientKind.Vide)]
    [InlineData(null, ClientKind.Vide)]
    public void Classifies_user_agents(string? userAgent, ClientKind expected) =>
        Assert.Equal(expected, BotClassifier.Classify(userAgent).Kind);

    [Fact]
    public void Names_the_ai_bot_and_the_search_engine()
    {
        Assert.Equal("GPTBot", BotClassifier.Classify("Mozilla/5.0 (compatible; GPTBot/1.2)").Name);
        var google = BotClassifier.Classify("Mozilla/5.0 (compatible; Googlebot/2.1; +http://www.google.com/bot.html)");
        Assert.Equal("Google", google.Name);
        Assert.Contains("googlebot.com", google.Engine!.Domains);
    }
}

public sealed class TrafficGuardTests
{
    private const string Chrome = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0 Safari/537.36";
    private const string Googlebot = "Mozilla/5.0 (compatible; Googlebot/2.1; +http://www.google.com/bot.html)";
    private static readonly IPAddress Visitor = IPAddress.Parse("41.226.11.20");

    private sealed class FakeCounters : ITrafficCounters
    {
        public Dictionary<string, long> Values { get; } = [];
        public Dictionary<string, string> Bans { get; } = [];
        public bool Fail { get; set; }

        public Task<long> IncrementAsync(string key, TimeSpan window, CancellationToken ct)
        {
            if (Fail) throw new InvalidOperationException("Redis indisponible");
            Values[key] = Values.GetValueOrDefault(key) + 1;
            return Task.FromResult(Values[key]);
        }

        public Task<bool> IsBannedAsync(string ip, CancellationToken ct) => Fail ? throw new InvalidOperationException() : Task.FromResult(Bans.ContainsKey(ip));

        public Task BanAsync(string ip, TimeSpan duration, string reason, CancellationToken ct)
        {
            Bans[ip] = reason;
            return Task.CompletedTask;
        }

        public Task UnbanAsync(string ip, CancellationToken ct) => Task.FromResult(Bans.Remove(ip));

        public Task<IReadOnlyList<AutomaticBan>> ListBansAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<AutomaticBan>>([.. Bans.Select(b => new AutomaticBan(b.Key, b.Value, null))]);
    }

    private sealed class FakeManualBans(params string[] ips) : IManualBans
    {
        public bool IsBanned(string ip) => ips.Contains(ip);
        public void Invalidate() { }
    }

    private sealed class FakeVerifier(bool result) : ISearchBotVerifier
    {
        public int Calls { get; private set; }

        public Task<bool> VerifyAsync(IPAddress ip, SearchEngine engine, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult(result);
        }
    }

    private static TrafficGuard Guard(FakeCounters counters, TrafficOptions? options = null, IManualBans? bans = null, ISearchBotVerifier? verifier = null) =>
        new(Options.Create(options ?? new TrafficOptions()), counters, bans ?? new FakeManualBans(), verifier ?? new FakeVerifier(false), NullLogger<TrafficGuard>.Instance);

    private static Task<TrafficVerdict> Check(TrafficGuard guard, string? ua, Guid? user = null, IPAddress? ip = null) =>
        guard.EvaluateAsync(new TrafficContext(ip ?? Visitor, ua, user), CancellationToken.None);

    [Fact]
    public async Task Browser_passes()
    {
        var verdict = await Check(Guard(new FakeCounters()), Chrome);
        Assert.Equal(TrafficDecision.Autorisee, verdict.Decision);
    }

    [Fact]
    public async Task Ai_bots_and_scrapers_are_blocked()
    {
        var guard = Guard(new FakeCounters());
        Assert.Equal(TrafficDecision.IaBloquee, (await Check(guard, "Mozilla/5.0 (compatible; GPTBot/1.2)")).Decision);
        Assert.Equal(TrafficDecision.RobotBloque, (await Check(guard, "python-requests/2.32")).Decision);
        Assert.Equal(TrafficDecision.RobotBloque, (await Check(guard, null)).Decision);
    }

    [Fact]
    public async Task Googlebot_passes_only_from_google_addresses()
    {
        var verified = new FakeVerifier(true);
        Assert.Equal(TrafficDecision.Autorisee, (await Check(Guard(new FakeCounters(), verifier: verified), Googlebot)).Decision);
        Assert.Equal(1, verified.Calls);

        var fake = new FakeVerifier(false);
        Assert.Equal(TrafficDecision.UsurpationBloquee, (await Check(Guard(new FakeCounters(), verifier: fake), Googlebot)).Decision);
    }

    [Fact]
    public async Task Other_search_engines_are_blocked_without_dns_lookup()
    {
        var verifier = new FakeVerifier(true);
        var verdict = await Check(Guard(new FakeCounters(), verifier: verifier), "Mozilla/5.0 (compatible; bingbot/2.0)");
        Assert.Equal(TrafficDecision.RobotBloque, verdict.Decision);
        Assert.Equal(0, verifier.Calls);
    }

    [Fact]
    public async Task Anonymous_rate_limit_then_automatic_ban()
    {
        var counters = new FakeCounters();
        var guard = Guard(counters, new TrafficOptions { AnonymousPerMinute = 3, StrikesBeforeBan = 2, BanMinutes = 60 });
        for (var i = 0; i < 3; i++) Assert.Equal(TrafficDecision.Autorisee, (await Check(guard, Chrome)).Decision);

        var limited = await Check(guard, Chrome);
        Assert.Equal(TrafficDecision.LimiteDepassee, limited.Decision);
        Assert.Equal(TimeSpan.FromMinutes(1), limited.RetryAfter);

        Assert.Equal(TrafficDecision.LimiteDepassee, (await Check(guard, Chrome)).Decision); // 2e dépassement : bannie
        Assert.True(counters.Bans.ContainsKey(Visitor.ToString()));
        Assert.Equal(TrafficDecision.IpBannie, (await Check(guard, Chrome)).Decision);
    }

    [Fact]
    public async Task Signed_in_users_are_limited_per_account_and_never_banned()
    {
        var counters = new FakeCounters();
        var guard = Guard(counters, new TrafficOptions { AnonymousPerMinute = 1, AuthenticatedPerMinute = 2, StrikesBeforeBan = 1 });
        var user = Guid.NewGuid();
        Assert.Equal(TrafficDecision.Autorisee, (await Check(guard, Chrome, user)).Decision);
        Assert.Equal(TrafficDecision.Autorisee, (await Check(guard, Chrome, user)).Decision);
        Assert.Equal(TrafficDecision.LimiteDepassee, (await Check(guard, Chrome, user)).Decision);
        Assert.Empty(counters.Bans);

        // Un autre étudiant derrière la même IP (Wi-Fi de la faculté) n'est pas touché.
        Assert.Equal(TrafficDecision.Autorisee, (await Check(guard, Chrome, Guid.NewGuid())).Decision);
    }

    [Fact]
    public async Task Blocked_bots_do_not_ban_a_shared_address_by_default()
    {
        var counters = new FakeCounters();
        var guard = Guard(counters);
        for (var i = 0; i < 100; i++) Assert.Equal(TrafficDecision.RobotBloque, (await Check(guard, "curl/8.5.0")).Decision);
        Assert.Empty(counters.Bans);
        Assert.Equal(TrafficDecision.Autorisee, (await Check(guard, Chrome)).Decision);
    }

    [Fact]
    public async Task Automatic_ban_spares_signed_in_users_and_site_pages()
    {
        var counters = new FakeCounters();
        var guard = Guard(counters, new TrafficOptions { AnonymousPerMinute = 1, StrikesBeforeBan = 1 });
        await Check(guard, Chrome);
        await Check(guard, Chrome);
        Assert.True(counters.Bans.ContainsKey(Visitor.ToString()));

        Assert.Equal(TrafficDecision.IpBannie, (await Check(guard, Chrome)).Decision);
        Assert.Equal(TrafficDecision.Autorisee, (await Check(guard, Chrome, Guid.NewGuid())).Decision);
        var page = await guard.EvaluateAsync(new TrafficContext(Visitor, Chrome, null, PageCheck: true), CancellationToken.None);
        Assert.Equal(TrafficDecision.Autorisee, page.Decision);
        var bot = await guard.EvaluateAsync(new TrafficContext(Visitor, "GPTBot/1.2", null, PageCheck: true), CancellationToken.None);
        Assert.Equal(TrafficDecision.IaBloquee, bot.Decision);
    }

    [Fact]
    public async Task Repeated_blocked_bot_requests_ban_the_address_when_enabled()
    {
        var counters = new FakeCounters();
        var guard = Guard(counters, new TrafficOptions { BlockedBeforeBan = 3 });
        for (var i = 0; i < 3; i++) await Check(guard, "curl/8.5.0");
        Assert.Equal(TrafficDecision.IpBannie, (await Check(guard, Chrome)).Decision);
    }

    [Fact]
    public async Task Manual_ban_blocks_even_a_browser()
    {
        var verdict = await Check(Guard(new FakeCounters(), bans: new FakeManualBans(Visitor.ToString())), Chrome);
        Assert.Equal(TrafficDecision.IpBannie, verdict.Decision);
    }

    [Fact]
    public async Task Trusted_network_and_loopback_are_never_limited()
    {
        var counters = new FakeCounters();
        var guard = Guard(counters, new TrafficOptions { AnonymousPerMinute = 0, TrustedNetworks = ["196.203.0.0/16"] });
        Assert.Equal(TrafficDecision.Autorisee, (await Check(guard, Chrome, ip: IPAddress.Parse("196.203.4.5"))).Decision);
        Assert.Equal(TrafficDecision.Autorisee, (await Check(guard, Chrome, ip: IPAddress.Loopback)).Decision);
        Assert.Empty(counters.Values);
    }

    [Fact]
    public async Task Redis_failure_keeps_the_site_available_but_still_blocks_declared_bots()
    {
        var guard = Guard(new FakeCounters { Fail = true });
        Assert.Equal(TrafficDecision.Autorisee, (await Check(guard, Chrome)).Decision);
        Assert.Equal(TrafficDecision.IaBloquee, (await Check(guard, "Mozilla/5.0 (compatible; GPTBot/1.2)")).Decision);
    }

    [Fact]
    public void Ipv4_mapped_addresses_are_normalized() =>
        Assert.Equal("41.226.11.20", TrafficGuard.Normalize(IPAddress.Parse("::ffff:41.226.11.20")).ToString());
}
