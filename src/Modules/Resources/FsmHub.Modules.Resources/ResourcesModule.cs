using FsmHub.Modules.Resources.Api;
using FsmHub.Modules.Resources.Application;
using FsmHub.Modules.Resources.Contracts;
using FsmHub.Modules.Resources.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FsmHub.Modules.Resources;

/// <summary>Module Ressources : cours, résumés, TD/TP, examens et corrigés partagés par matière, pour les révisions.</summary>
public static class ResourcesModule
{
    public static IServiceCollection AddResourcesModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<ResourcesDbContext>((sp, o) => ResourcesDbContext.Configure(o,
            sp.GetRequiredService<IConfiguration>().GetConnectionString("Postgres")
            ?? throw new InvalidOperationException("ConnectionStrings:Postgres manquant.")));
        services.AddScoped<IResourcesDb>(sp => sp.GetRequiredService<ResourcesDbContext>());
        services.AddScoped<IResourceSearch, ResourceSearch>();
        services.AddScoped<ResourceService>();
        services.AddScoped<FsmHub.Modules.Interactions.Contracts.IInteractionModule, ResourceInteractions>();
        services.AddScoped<IResourceFeed, ResourceFeed>();
        services.AddScoped<IResourceLinks, ResourceLinks>();
        services.AddScoped<FsmHub.SharedKernel.Abstractions.IStorageUsage, ResourceStorageUsage>();
        services.AddScoped<FsmHub.Modules.Notifications.Contracts.INotificationSourceProvider, ResourceNotificationSources>();
        services.AddScoped<FsmHub.SharedKernel.Search.ISearchProvider, ResourceSearchProvider>();
        services.AddHostedService<PendingFileCleanupService>();
        return services;
    }

    public static IEndpointRouteBuilder MapResourcesModule(this IEndpointRouteBuilder app) => app.MapResourcesEndpoints();

    public static Task MigrateResourcesDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default) =>
        services.GetRequiredService<ResourcesDbContext>().Database.MigrateAsync(cancellationToken);
}
