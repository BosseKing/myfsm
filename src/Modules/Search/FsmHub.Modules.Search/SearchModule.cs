using FsmHub.Modules.Search.Api;
using FsmHub.Modules.Search.Application;
using FsmHub.Modules.Search.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FsmHub.Modules.Search;

/// <summary>Module Search : recherche globale assemblée à partir des modules (chacun applique ses droits).</summary>
public static class SearchModule
{
    public static IServiceCollection AddSearchModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<SearchDbContext>((sp, o) => SearchDbContext.Configure(o,
            sp.GetRequiredService<IConfiguration>().GetConnectionString("Postgres")
            ?? throw new InvalidOperationException("ConnectionStrings:Postgres manquant.")));
        services.AddScoped<ISearchDb>(sp => sp.GetRequiredService<SearchDbContext>());
        services.AddScoped<SearchService>();
        return services;
    }

    public static IEndpointRouteBuilder MapSearchModule(this IEndpointRouteBuilder app) => app.MapSearchEndpoints();

    public static Task MigrateSearchDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default) =>
        services.GetRequiredService<SearchDbContext>().Database.MigrateAsync(cancellationToken);
}
