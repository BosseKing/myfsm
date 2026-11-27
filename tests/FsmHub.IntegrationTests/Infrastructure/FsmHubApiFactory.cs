using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using FsmHub.Modules.Groups.Application;
using FsmHub.Modules.Identity.Application;
using FsmHub.Modules.Timetable.Application;
using FsmHub.SharedKernel.Abstractions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Testcontainers.PostgreSql;
using Testcontainers.Redis;

namespace FsmHub.IntegrationTests.Infrastructure;

/// <summary>Constat fait au tout premier login de l'admin initial (créé par Bootstrap__*).</summary>
public sealed record BootstrapAdminFirstLogin(
    bool MustChangePassword,
    HttpStatusCode AdminEndpointBeforeChange,
    HttpStatusCode ChangePassword,
    bool MustChangePasswordAfterChange,
    HttpStatusCode AdminEndpointAfterChange,
    HttpStatusCode LoginWithBootstrapPasswordAfterChange);

/// <summary>
/// API complète sur un vrai PostgreSQL (et Redis, sauf <see cref="UseRedis"/> = false), avec
/// Testcontainers. E-mails capturés, EduPage simulé, logs capturés.
/// </summary>
public abstract class ApiFactoryBase : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AdminEmail = "admin@test.local";
    public const string BootstrapAdminPassword = "Admin-test-123";
    public const string GroupSyncKey = "test-group-sync-key";

    /// <summary>Classes importées au démarrage quand <see cref="SeedGroups"/> est vrai.</summary>
    public static readonly string[] SeedGroupNames = ["LEEA1TD1TP1", "LEEA1TD1TP2", "LEEA1TD2TP3", "MPI1TD1TP1"];

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private RedisContainer? _redis;

    protected virtual bool UseRedis => true;
    protected virtual bool SeedGroups => true;

    /// <summary>Paramètres de configuration propres à un environnement de test.</summary>
    protected virtual IReadOnlyDictionary<string, string> ExtraSettings { get; } = new Dictionary<string, string>();

    public FakeEmailSender Emails { get; } = new();
    public FakeEduPageClient EduPage { get; } = new();
    public FakeFileStorage Storage { get; } = new();
    public TestLogSink Logs { get; } = new();

    /// <summary>Service push simulé : messages reçus par abonnement.</summary>
    internal FakePushSender Push { get; } = new();

    /// <summary>Mot de passe admin courant (changé au premier login).</summary>
    public string AdminPassword { get; private set; } = BootstrapAdminPassword;

    public BootstrapAdminFirstLogin? AdminFirstLogin { get; private set; }

    public IReadOnlyDictionary<string, Guid> GroupIds { get; private set; } = new Dictionary<string, Guid>();

    public string PostgresConnectionString => _postgres.GetConnectionString();

    /// <summary>
    /// Garde-fou : les tests ne s'exécutent qu'avec un SMTP local (Mailpit, localhost). Un vrai serveur (Gmail…), venu
    /// par exemple d'une variable d'environnement Smtp__Host, enverrait des e-mails aux adresses fictives des tests.
    /// </summary>
    private void EnsureLocalSmtp()
    {
        var host = (Services.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>()["Smtp:Host"] ?? string.Empty).Trim().ToLowerInvariant();
        if (!IsLocalSmtp(host))
        {
            throw new InvalidOperationException(
                $"Smtp:Host = {host} : les tests refusent de s'exécuter avec un SMTP réel. Seul Mailpit (ou localhost) est autorisé en local ; " +
                "retirez la variable d'environnement Smtp__Host / SMTP_HOST.");
        }
    }

    public static bool IsLocalSmtp(string host) => host is "mailpit" or "localhost" or "127.0.0.1" or "::1" or "host.docker.internal";

    public async ValueTask InitializeAsync()
    {
        if (UseRedis)
        {
            _redis = new RedisBuilder("redis:7-alpine").Build();
            await Task.WhenAll(_postgres.StartAsync(), _redis.StartAsync());
        }
        else
        {
            await _postgres.StartAsync();
        }

        EnsureLocalSmtp();
        await CompleteAdminFirstLoginAsync();

        if (SeedGroups)
        {
            using var client = CreateApiClient();
            using var sync = new HttpRequestMessage(HttpMethod.Post, "/api/admin/groups/sync")
            {
                Content = JsonContent.Create(new GroupSyncRequest(
                    SeedGroupNames.Select((name, i) => new GroupSyncItem($"edu-{i + 1}", name)).ToList())),
            };
            sync.Headers.Add("X-Api-Key", GroupSyncKey);
            (await client.SendAsync(sync)).EnsureSuccessStatusCode();
            await RefreshGroupIdsAsync();
        }
    }

    public async Task RefreshGroupIdsAsync()
    {
        using var client = CreateApiClient();
        var tree = await client.GetFromJsonAsync<GroupTreeResponse>("/api/groups/tree", Json.Options);
        GroupIds = tree!.Programs
            .SelectMany(p => p.Levels).SelectMany(l => l.Tds).SelectMany(t => t.Tps)
            .Select(tp => (tp.FullName, tp.GroupId))
            .Concat(tree.Unclassified.Select(u => (u.FullName, u.GroupId)))
            .ToDictionary(x => x.FullName, x => x.GroupId);
    }

    public HttpClient CreateApiClient() =>
        CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false, AllowAutoRedirect = false });

    /// <summary>L'admin initial doit changer son mot de passe avant tout accès admin.</summary>
    private async Task CompleteAdminFirstLoginAsync()
    {
        var api = new ApiDriver(this);
        var session = await api.LoginAsync(AdminEmail, BootstrapAdminPassword);
        var mustChangeAtFirstLogin = session.User.MustChangePassword;
        var before = await api.SendAsync(HttpMethod.Get, "/api/admin/users", accessToken: session.AccessToken);

        const string newPassword = "Admin-test-456-nouveau";
        var change = await api.SendAsync(HttpMethod.Post, "/api/auth/password/change",
            new ChangePasswordRequest(BootstrapAdminPassword, newPassword, newPassword), session.AccessToken);
        if (change.IsSuccessStatusCode)
        {
            await ApiDriver.UpdateSessionAsync(session, change);
            AdminPassword = newPassword;
        }

        var after = await api.SendAsync(HttpMethod.Get, "/api/admin/users", accessToken: session.AccessToken);
        var oldPassword = await api.SendAsync(HttpMethod.Post, "/api/auth/login", new LoginRequest(AdminEmail, BootstrapAdminPassword));

        AdminFirstLogin = new BootstrapAdminFirstLogin(
            mustChangeAtFirstLogin,
            before.StatusCode,
            change.StatusCode,
            session.User.MustChangePassword,
            after.StatusCode,
            oldPassword.StatusCode);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.UseSetting("ConnectionStrings:Postgres", _postgres.GetConnectionString());
        builder.UseSetting("ConnectionStrings:Redis", _redis?.GetConnectionString() ?? "127.0.0.1:1,connectTimeout=500");
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("Jwt:SigningKey", "integration-tests-signing-key-0123456789abcdef");
        builder.UseSetting("Security:CodeHashKey", "integration-tests-code-hash-key-0123456789abcdef");
        builder.UseSetting("Frontend:BaseUrl", "http://localhost:3000");
        builder.UseSetting("Smtp:Host", "localhost");
        builder.UseSetting("Smtp:FromAddress", "no-reply@test.local");
        builder.UseSetting("ApiKeys:Keys:GroupSync", Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(GroupSyncKey))));
        builder.UseSetting("Bootstrap:AdminEmail", AdminEmail);
        builder.UseSetting("Bootstrap:AdminPassword", BootstrapAdminPassword);
        builder.UseSetting("EduPage:Sync:Enabled", "false");
        builder.UseSetting("Classroom:Enabled", "true"); // désactivé dans RoomOccupancyApiFactory (test du feature flag)
        builder.UseSetting("EduPage:Sync:FetchWhenMissing", "false"); // les tests pilotent eux-mêmes les synchros
        // Tous les clients de test partagent la même « IP » : on neutralise les limites par IP
        // (le blocage par e-mail reste actif et testé).
        builder.UseSetting("RateLimiting:Auth:PermitLimit", "10000");
        builder.UseSetting("LoginThrottle:MaxFailuresPerIp", "10000");
        foreach (var (key, value) in ExtraSettings)
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureLogging(logging => logging.AddProvider(Logs));
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(Emails);
            services.RemoveAll<IEduPageClient>();
            services.AddSingleton<IEduPageClient>(EduPage);
            services.RemoveAll<FsmHub.SharedKernel.Abstractions.IFileStorage>();
            services.AddSingleton<FsmHub.SharedKernel.Abstractions.IFileStorage>(Storage);
            services.RemoveAll<FsmHub.Modules.Communities.Application.IVideoTranscoder>();
            services.AddSingleton<FsmHub.Modules.Communities.Application.IVideoTranscoder>(new FakeVideoTranscoder());
            services.RemoveAll<FsmHub.Modules.Notifications.Application.IPushSender>();
            services.AddSingleton<FsmHub.Modules.Notifications.Application.IPushSender>(Push);
            services.AddSingleton<IStartupFilter, TestClientIpStartupFilter>();
        });
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
        if (_redis is not null)
        {
            await _redis.DisposeAsync();
        }

        GC.SuppressFinalize(this);
    }
}

/// <summary>Environnement standard : 4 classes de test importées.</summary>
public sealed class FsmHubApiFactory : ApiFactoryBase;

/// <summary>Base vide de classes, pour les scénarios de synchronisation EduPage.</summary>
public sealed class EduPageApiFactory : ApiFactoryBase
{
    protected override bool SeedGroups => false;
}

/// <summary>Redis injoignable : vérifie le comportement fail-open.</summary>
public sealed class RedisDownApiFactory : ApiFactoryBase
{
    protected override bool UseRedis => false;
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<FsmHubApiFactory>
{
    public const string Name = "api";
}

[CollectionDefinition(Name)]
public sealed class EduPageCollection : ICollectionFixture<EduPageApiFactory>
{
    public const string Name = "edupage";
}

[CollectionDefinition(Name)]
public sealed class RedisDownCollection : ICollectionFixture<RedisDownApiFactory>
{
    public const string Name = "redis-down";
}

/// <summary>Feature flag « occupation des salles » activé.</summary>
/// <summary>Protection du trafic avec des limites basses (débit, bannissement) pour les tester vite.</summary>
public sealed class TrafficApiFactory : ApiFactoryBase
{
    protected override bool SeedGroups => false;

    protected override IReadOnlyDictionary<string, string> ExtraSettings { get; } = new Dictionary<string, string>
    {
        ["Traffic:AnonymousPerMinute"] = "5",
        ["Traffic:AuthenticatedPerMinute"] = "1000",
        ["Traffic:StrikesBeforeBan"] = "3",
        ["Traffic:BlockedBeforeBan"] = "1000",
    };
}

[CollectionDefinition(Name)]
public sealed class TrafficCollection : ICollectionFixture<TrafficApiFactory>
{
    public const string Name = "traffic";
}

public sealed class RoomOccupancyApiFactory : ApiFactoryBase
{
    protected override bool SeedGroups => false;

    protected override IReadOnlyDictionary<string, string> ExtraSettings { get; } =
        new Dictionary<string, string> { ["Timetable:RoomOccupancy:Enabled"] = "true", ["Classroom:Enabled"] = "false" };
}

[CollectionDefinition(Name)]
public sealed class RoomOccupancyCollection : ICollectionFixture<RoomOccupancyApiFactory>
{
    public const string Name = "room-occupancy";
}

/// <summary>Base neuve avec la récupération automatique activée (comme en production et en local).</summary>
public sealed class CatchUpApiFactory : ApiFactoryBase
{
    protected override bool SeedGroups => false;

    protected override IReadOnlyDictionary<string, string> ExtraSettings { get; } =
        new Dictionary<string, string> { ["EduPage:Sync:FetchWhenMissing"] = "true" };
}

[CollectionDefinition(Name)]
public sealed class CatchUpCollection : ICollectionFixture<CatchUpApiFactory>
{
    public const string Name = "catch-up";
}

/// <summary>Classroom : base à part (synchro EduPage pour le catalogue des matières, sans toucher aux classes des autres tests).</summary>
public sealed class ClassroomApiFactory : ApiFactoryBase
{
    protected override bool SeedGroups => false;
}

[CollectionDefinition(Name)]
public sealed class ClassroomCollection : ICollectionFixture<ClassroomApiFactory>
{
    public const string Name = "classroom";
}
