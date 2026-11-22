using FsmHub.Modules.Notifications.Api;
using FsmHub.Modules.Notifications.Application;
using FsmHub.Modules.Notifications.Contracts;
using FsmHub.Modules.Notifications.Infrastructure;
using FsmHub.SharedKernel.Abstractions;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FsmHub.Modules.Notifications;

/// <summary>Module Notifications : centre de notifications, regroupement, temps réel (SignalR), Web Push, réglages.</summary>
public static class NotificationsModule
{
    public static IServiceCollection AddNotificationsModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<NotificationsDbContext>((sp, o) => NotificationsDbContext.Configure(o,
            sp.GetRequiredService<IConfiguration>().GetConnectionString("Postgres")
            ?? throw new InvalidOperationException("ConnectionStrings:Postgres manquant.")));
        services.AddScoped<INotificationsDb>(sp => sp.GetRequiredService<NotificationsDbContext>());
        services.Configure<NotificationOptions>(configuration.GetSection(NotificationOptions.Section));
        services.Configure<PushOptions>(configuration.GetSection(PushOptions.Section));
        services.AddHttpClient(WebPushSender.HttpClientName, c => c.Timeout = TimeSpan.FromSeconds(10));
        services.AddSingleton<JobSignal>();
        services.AddScoped<INotifier, Notifier>();
        services.AddScoped<AudienceResolver>();
        services.AddScoped<Dispatcher>();
        services.AddScoped<PushService>();
        services.AddScoped<NotificationService>();
        services.AddSingleton<IPushSender, WebPushSender>();
        services.AddSingleton<HubConnections>();
        services.AddSingleton<IRealtimeSessions>(sp => sp.GetRequiredService<HubConnections>());
        services.AddSingleton<IRealtimeNotifier, RealtimeNotifier>();
        services.AddSingleton<NotificationWorker>();
        services.AddHostedService(sp => sp.GetRequiredService<NotificationWorker>());
        return services;
    }

    public static IEndpointRouteBuilder MapNotificationsModule(this IEndpointRouteBuilder app) => app.MapNotificationsEndpoints();

    public static Task MigrateNotificationsDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default) =>
        services.GetRequiredService<NotificationsDbContext>().Database.MigrateAsync(cancellationToken);
}
