using FsmHub.Modules.Announcements.Api;
using FsmHub.Modules.Announcements.Application;
using FsmHub.Modules.Announcements.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FsmHub.Modules.Announcements;

/// <summary>Module Annonces : annonces ciblées, commentaires, modération et fil d'actualité.</summary>
public static class AnnouncementsModule
{
    public static IServiceCollection AddAnnouncementsModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<AnnouncementsDbContext>((sp, o) => AnnouncementsDbContext.Configure(o,
            sp.GetRequiredService<IConfiguration>().GetConnectionString("Postgres")
            ?? throw new InvalidOperationException("ConnectionStrings:Postgres manquant.")));
        services.AddScoped<IAnnouncementsDb>(sp => sp.GetRequiredService<AnnouncementsDbContext>());
        services.AddScoped<AnnouncementService>();
        services.AddScoped<FsmHub.Modules.Interactions.Contracts.IInteractionModule, AnnouncementInteractions>();
        services.AddScoped<FeedService>();
        services.AddScoped<AnnouncementNotifications>();
        services.AddScoped<FsmHub.Modules.Notifications.Contracts.INotificationSourceProvider, AnnouncementNotificationSources>();
        services.AddScoped<FsmHub.SharedKernel.Search.ISearchProvider, AnnouncementSearchProvider>();
        services.AddHostedService<PendingAttachmentCleanupService>();
        services.AddScoped<FsmHub.SharedKernel.Abstractions.IStorageUsage, AnnouncementStorageUsage>();
        return services;
    }

    public static IEndpointRouteBuilder MapAnnouncementsModule(this IEndpointRouteBuilder app) => app.MapAnnouncementsEndpoints();

    public static Task MigrateAnnouncementsDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default) =>
        services.GetRequiredService<AnnouncementsDbContext>().Database.MigrateAsync(cancellationToken);
}
