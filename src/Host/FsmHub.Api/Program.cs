using System.Net;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using FsmHub.Api.HealthChecks;
using FsmHub.Api.OpenApi;
using FsmHub.Infrastructure;
using FsmHub.Infrastructure.Security;
using FsmHub.Modules.Announcements;
using FsmHub.Modules.Communities;
using FsmHub.Modules.Network;
using FsmHub.Modules.Search;
using FsmHub.Modules.Notifications;
using FsmHub.Modules.Classroom;
using FsmHub.Modules.Interactions;
using FsmHub.Modules.Groups;
using FsmHub.Modules.Identity;
using FsmHub.Modules.Resources;
using FsmHub.Modules.Timetable;
using FsmHub.Modules.Traffic;
using FsmHub.SharedKernel.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.HttpOverrides;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

// ---------- Modules ----------
builder.Services.AddFsmHubInfrastructure(config);
builder.Services.AddGroupsModule(config);
builder.Services.AddIdentityModule(config);
builder.Services.AddTimetableModule(config);
builder.Services.AddResourcesModule(config);
builder.Services.AddAnnouncementsModule(config);
builder.Services.AddCommunitiesModule(config);
builder.Services.AddNetworkModule(config);
builder.Services.AddSearchModule(config);
builder.Services.AddNotificationsModule(config);
builder.Services.AddClassroomModule(config);
builder.Services.AddInteractionsModule(config);
builder.Services.AddTrafficModule(config);

builder.Services.AddAuthentication()
    .AddScheme<AuthenticationSchemeOptions, ApiKeyAuthenticationHandler>(ApiKeyAuthenticationHandler.SchemeName, null);

// ---------- HTTP ----------
builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
    // Nombres JSON stricts : refuse "12" pour 12, et l'OpenAPI décrit les entiers comme "integer"
    // (et non "integer | string"), ce qui donne des types propres au client TypeScript généré.
    o.SerializerOptions.NumberHandling = JsonNumberHandling.Strict;
});
builder.Services.AddProblemDetails();
builder.Services.AddFsmHubOpenApi();

// SignalR : prévu pour le temps réel (annonces, salles). Aucun hub pour l'instant ;
// les hubs seront mappés sous /hubs/* (le JWT y est accepté en query string).
builder.Services.AddSignalR();

// CORS : le frontend (ex : https://fsmhub.tn) appelle l'API (https://api.fsmhub.tn) avec cookies.
var allowedOrigins = config.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(o => o.AddDefaultPolicy(policy => policy
    .WithOrigins(allowedOrigins)
    .AllowAnyHeader()
    .AllowAnyMethod()
    .AllowCredentials()));

// Rate limiting des routes d'authentification, par IP (complète le blocage Redis par e-mail / IP).
builder.Services.AddRateLimiter(o =>
{
    var permitLimit = config.GetValue("RateLimiting:Auth:PermitLimit", 60);
    var window = TimeSpan.FromSeconds(config.GetValue("RateLimiting:Auth:WindowSeconds", 60));

    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy(RateLimitPolicies.Auth, http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = permitLimit, Window = window, QueueLimit = 0 }));
    // Recherche globale : par compte (anti-aspiration), 60 par minute.
    var searchLimit = config.GetValue("RateLimiting:Search:PermitLimit", 60);
    o.AddPolicy(RateLimitPolicies.Search, http => RateLimitPartition.GetFixedWindowLimiter(
        http.User.FindFirst(AppClaims.UserId)?.Value ?? http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = searchLimit, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    o.OnRejected = async (ctx, ct) =>
    {
        if (ctx.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            ctx.HttpContext.Response.Headers.RetryAfter = ((int)retryAfter.TotalSeconds).ToString();
        }

        await TypedResults.Problem(
                title: "rate_limited",
                detail: "Trop de requêtes. Réessayez dans quelques instants.",
                statusCode: StatusCodes.Status429TooManyRequests,
                extensions: new Dictionary<string, object?> { ["code"] = "rate_limited" })
            .ExecuteAsync(ctx.HttpContext);
    };
});

// Derrière un reverse proxy (Caddy / Nginx / Traefik) : IP réelle du client pour le blocage par IP.
if (config.GetValue("ForwardedHeaders:Enabled", false))
{
    builder.Services.Configure<ForwardedHeadersOptions>(o =>
    {
        o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        o.KnownIPNetworks.Clear();
        o.KnownProxies.Clear();
        foreach (var proxy in config.GetSection("ForwardedHeaders:KnownProxies").Get<string[]>() ?? [])
        {
            o.KnownProxies.Add(IPAddress.Parse(proxy));
        }

        // Réseaux des proxys (ex. réseau Docker de nginx, 172.16.0.0/12) : leur X-Forwarded-For donne l'IP réelle du visiteur.
        foreach (var network in config.GetSection("ForwardedHeaders:KnownNetworks").Get<string[]>() ?? [])
        {
            o.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
        }

        // Nombre de proxys de confiance devant l'API (nginx seul : 1 ; Caddy puis nginx : 2).
        o.ForwardLimit = config.GetValue("ForwardedHeaders:ForwardLimit", 1);
    });
}

builder.Services.AddHealthChecks()
    .AddCheck<PostgresHealthCheck>("postgres")
    .AddCheck<RedisHealthCheck>("redis");

var app = builder.Build();

// ---------- Base de données ----------
if (config.GetValue("Database:MigrateOnStartup", false))
{
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.MigrateGroupsDatabaseAsync();   // en premier : users.group_id → groups.student_groups
    await scope.ServiceProvider.MigrateIdentityDatabaseAsync();
    await scope.ServiceProvider.MigrateInteractionsDatabaseAsync();
    await scope.ServiceProvider.MigrateTimetableDatabaseAsync();
    await scope.ServiceProvider.MigrateResourcesDatabaseAsync();
    await scope.ServiceProvider.MigrateAnnouncementsDatabaseAsync();
    await scope.ServiceProvider.MigrateCommunitiesDatabaseAsync();
    await scope.ServiceProvider.MigrateNetworkDatabaseAsync();
    await scope.ServiceProvider.MigrateSearchDatabaseAsync();
    await scope.ServiceProvider.MigrateNotificationsDatabaseAsync();
    await scope.ServiceProvider.MigrateClassroomDatabaseAsync();
    await scope.ServiceProvider.MigrateTrafficDatabaseAsync();
}

await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.SeedBootstrapAdminAsync();
}

// ---------- Pipeline ----------
if (config.GetValue("ForwardedHeaders:Enabled", false))
{
    app.UseForwardedHeaders();
}

app.UseExceptionHandler();
app.UseStatusCodePages();

if (config.GetValue("OpenApi:Enabled", app.Environment.IsDevelopment()))
{
    app.MapOpenApi().AllowAnonymous();
    app.UseSwaggerUI(o =>
    {
        o.SwaggerEndpoint("/openapi/v1.json", "myFsm API v1");
        o.RoutePrefix = "swagger";
        o.DocumentTitle = "myFsm API";
    });
}

app.UseCors();
app.UseAuthentication();
// Robots, limites de débit, IP bannies, journal des visites : après l'authentification (limite par compte connecté).
app.UseTrafficProtection();
app.UseAuthorization();
app.UseRateLimiter();

app.MapGroupsModule();
app.MapIdentityModule();
app.MapTimetableModule();
app.MapResourcesModule();
app.MapAnnouncementsModule();
app.MapCommunitiesModule();
app.MapNetworkModule();
app.MapSearchModule();
app.MapNotificationsModule();
app.MapClassroomModule();
app.MapInteractionsModule();
app.MapTrafficModule();
app.MapHealthChecks("/health").AllowAnonymous();

// Réglages publics de l'interface, lus aussi par les pages publiques (aucun secret).
// Logo de la faculté : désactivé par défaut (Branding__FsmEnabled=true seulement avec l'accord de la faculté).
// Liens des applications mobiles : vides tant que l'appli n'est pas publiée (Apps__AndroidUrl, Apps__IosUrl).
app.MapGet("/api/app/config", (IConfiguration config) => TypedResults.Ok(new AppConfig(
        config.GetValue("Branding:FsmEnabled", false),
        AppConfig.HttpsOrNull(config["Apps:AndroidUrl"]),
        AppConfig.HttpsOrNull(config["Apps:IosUrl"]))))
    .AllowAnonymous()
    .WithTags("App")
    .WithName("GetAppConfig")
    .WithSummary("Réglages publics de l'interface (logo de la faculté, liens des applications mobiles).");

app.Run();

/// <summary>Exposé pour WebApplicationFactory (tests d'intégration).</summary>
public partial class Program;

/// <summary>Réglages publics de l'interface.</summary>
/// <param name="FsmBranding">Logo de la Faculté des Sciences de Monastir affiché (accord de la faculté obtenu).</param>
/// <param name="AndroidAppUrl">Page de l'appli sur Google Play (null tant qu'elle n'est pas publiée).</param>
/// <param name="IosAppUrl">Page de l'appli sur l'App Store (null tant qu'elle n'est pas publiée).</param>
public sealed record AppConfig(bool FsmBranding, string? AndroidAppUrl, string? IosAppUrl)
{
    /// <summary>Seules les adresses https absolues sont publiées (une valeur mal saisie n'affiche rien).</summary>
    public static string? HttpsOrNull(string? url) =>
        Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps ? uri.AbsoluteUri : null;
}
