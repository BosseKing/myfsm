using FsmHub.Modules.Traffic.Api;
using FsmHub.Modules.Traffic.Application;
using FsmHub.Modules.Traffic.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FsmHub.Modules.Traffic;

/// <summary>
/// Module Trafic : blocage des robots d'IA et des aspirateurs, seuls les moteurs de recherche vérifiés (Google) passent,
/// limites de débit et bannissement des IP abusives, journal de chaque requête (IP, pays) conservé 90 jours.
/// </summary>
public static class TrafficModule
{
    public static IServiceCollection AddTrafficModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<TrafficOptions>(configuration.GetSection(TrafficOptions.Section));
        services.AddDbContext<TrafficDbContext>((sp, o) => TrafficDbContext.Configure(o,
            sp.GetRequiredService<IConfiguration>().GetConnectionString("Postgres")
            ?? throw new InvalidOperationException("ConnectionStrings:Postgres manquant.")));
        services.AddMemoryCache();
        services.AddSingleton<ITrafficCounters, RedisTrafficCounters>();
        services.AddSingleton<ManualBans>();
        services.AddSingleton<IManualBans>(sp => sp.GetRequiredService<ManualBans>());
        services.AddHostedService(sp => sp.GetRequiredService<ManualBans>());
        services.AddSingleton<ISearchBotVerifier, DnsSearchBotVerifier>();
        services.AddSingleton<ICountryLookup, GeoIpCountryLookup>();
        services.AddSingleton<TrafficGuard>();
        services.AddSingleton<TrafficLogQueue>();
        services.AddHostedService<TrafficLogWriter>();
        return services;
    }

    /// <summary>À placer après l'authentification (limite par compte connecté) et avant l'autorisation.</summary>
    public static IApplicationBuilder UseTrafficProtection(this IApplicationBuilder app) => app.UseMiddleware<TrafficMiddleware>();

    public static IEndpointRouteBuilder MapTrafficModule(this IEndpointRouteBuilder app) => app.MapTrafficEndpoints();

    public static Task MigrateTrafficDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default) =>
        services.GetRequiredService<TrafficDbContext>().Database.MigrateAsync(cancellationToken);
}
