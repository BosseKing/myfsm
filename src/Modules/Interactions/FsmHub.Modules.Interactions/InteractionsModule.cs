using FsmHub.Modules.Interactions.Api;
using FsmHub.Modules.Interactions.Application;
using FsmHub.Modules.Interactions.Contracts;
using FsmHub.Modules.Interactions.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FsmHub.Modules.Interactions;

/// <summary>Module Interactions : commentaires, signalements, masquage au 3e signalement et trace de modération, communs à tous les modules.</summary>
public static class InteractionsModule
{
    public static IServiceCollection AddInteractionsModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<InteractionsDbContext>((sp, o) => InteractionsDbContext.Configure(o,
            sp.GetRequiredService<IConfiguration>().GetConnectionString("Postgres")
            ?? throw new InvalidOperationException("ConnectionStrings:Postgres manquant.")));
        services.AddScoped<IInteractionsDb>(sp => sp.GetRequiredService<InteractionsDbContext>());
        services.AddScoped<InteractionService>();
        services.AddScoped<IInteractions>(sp => sp.GetRequiredService<InteractionService>());
        return services;
    }

    public static IEndpointRouteBuilder MapInteractionsModule(this IEndpointRouteBuilder app) => app.MapInteractionsEndpoints();

    /// <summary>À appliquer AVANT les modules : leurs migrations recopient leurs commentaires et signalements ici.</summary>
    public static Task MigrateInteractionsDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default) =>
        services.GetRequiredService<InteractionsDbContext>().Database.MigrateAsync(cancellationToken);
}
