using FsmHub.Modules.Network.Api;
using FsmHub.Modules.Network.Application;
using FsmHub.Modules.Network.Contracts;
using FsmHub.Modules.Network.Infrastructure;
using FsmHub.SharedKernel.Search;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FsmHub.Modules.Network;

/// <summary>Module Network : profils publics, connexions, blocages, publications personnelles, modération du réseau.</summary>
public static class NetworkModule
{
    public static IServiceCollection AddNetworkModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<NetworkDbContext>((sp, o) => NetworkDbContext.Configure(o,
            sp.GetRequiredService<IConfiguration>().GetConnectionString("Postgres")
            ?? throw new InvalidOperationException("ConnectionStrings:Postgres manquant.")));
        services.AddScoped<INetworkDb>(sp => sp.GetRequiredService<NetworkDbContext>());
        services.AddScoped<People>();
        services.AddScoped<FsmHub.SharedKernel.Abstractions.IStorageUsage, NetworkStorageUsage>();
        services.AddSingleton<NetworkStorageBackfill>();
        services.AddHostedService(sp => sp.GetRequiredService<NetworkStorageBackfill>());
        services.AddScoped<NetworkNotifications>();
        services.AddScoped<FsmHub.Modules.Notifications.Contracts.INotificationSourceProvider, NetworkNotificationSources>();
        services.AddScoped<RelationService>();
        services.AddScoped<ProfileService>();
        services.AddScoped<NetworkPostService>();
        services.AddScoped<NetworkModerationService>();
        services.AddScoped<FsmHub.Modules.Interactions.Contracts.IInteractionModule, NetworkInteractions>();
        services.AddSingleton<MediaTokens>();
        services.AddScoped<IBlockList, BlockList>();
        services.AddScoped<IProfileDirectory, ProfileDirectory>();
        services.AddScoped<IPostingSuspension, PostingSuspension>();
        services.AddScoped<INetworkFeed, NetworkFeed>();
        services.AddScoped<ISearchProvider, PeopleSearchProvider>();
        services.AddScoped<ISearchProvider, NetworkPostSearchProvider>();
        return services;
    }

    public static IEndpointRouteBuilder MapNetworkModule(this IEndpointRouteBuilder app) => app.MapNetworkEndpoints();

    public static Task MigrateNetworkDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default) =>
        services.GetRequiredService<NetworkDbContext>().Database.MigrateAsync(cancellationToken);
}
