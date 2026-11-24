using FsmHub.Modules.Communities.Api;
using FsmHub.Modules.Communities.Application;
using FsmHub.Modules.Communities.Contracts;
using FsmHub.Modules.Communities.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FsmHub.Modules.Communities;

/// <summary>Module Communities : clubs (validés), groupes (libres), publications, vidéos, événements, modération.</summary>
public static class CommunitiesModule
{
    public static IServiceCollection AddCommunitiesModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<CommunitiesDbContext>((sp, o) => CommunitiesDbContext.Configure(o,
            sp.GetRequiredService<IConfiguration>().GetConnectionString("Postgres")
            ?? throw new InvalidOperationException("ConnectionStrings:Postgres manquant.")));
        services.AddScoped<ICommunitiesDb>(sp => sp.GetRequiredService<CommunitiesDbContext>());
        services.AddScoped<CommunityService>();
        services.AddScoped<FsmHub.SharedKernel.Abstractions.IStorageUsage, CommunityStorageUsage>();
        services.AddScoped<PostService>();
        services.AddScoped<FsmHub.Modules.Interactions.Contracts.IInteractionModule, CommunityInteractions>();
        services.AddScoped<ICommunityFeed, CommunityFeed>();
        services.AddScoped<IClubDirectory, ClubDirectory>();
        services.AddScoped<CommunityNotifications>();
        services.AddScoped<FsmHub.Modules.Notifications.Contracts.ICommunityAudience, CommunityAudience>();
        services.AddScoped<FsmHub.Modules.Notifications.Contracts.INotificationSourceProvider, CommunityNotificationSources>();
        services.AddScoped<FsmHub.SharedKernel.Search.ISearchProvider, CommunitySearchProvider>();
        services.TryAddSingleton<IVideoTranscoder, FfmpegTranscoder>();
        services.AddSingleton<VideoQueueSignal>();
        services.AddHostedService<VideoProcessingService>();
        services.AddHostedService<CommunityMaintenanceService>();
        services.AddSingleton<CommunityStorageBackfill>();
        services.AddHostedService(sp => sp.GetRequiredService<CommunityStorageBackfill>());
        return services;
    }

    public static IEndpointRouteBuilder MapCommunitiesModule(this IEndpointRouteBuilder app) => app.MapCommunitiesEndpoints();

    public static Task MigrateCommunitiesDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default) =>
        services.GetRequiredService<CommunitiesDbContext>().Database.MigrateAsync(cancellationToken);
}
