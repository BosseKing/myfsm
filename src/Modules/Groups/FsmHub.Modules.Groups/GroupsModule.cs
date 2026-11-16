using FluentValidation;
using FsmHub.Infrastructure.Security;
using FsmHub.Modules.Groups.Api;
using FsmHub.Modules.Groups.Application;
using FsmHub.Modules.Groups.Contracts;
using FsmHub.Modules.Groups.Infrastructure;
using FsmHub.SharedKernel.Security;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FsmHub.Modules.Groups;

public static class GroupsModule
{
    public static IServiceCollection AddGroupsModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<GroupsDbContext>((sp, o) => GroupsDbContext.Configure(o,
            sp.GetRequiredService<IConfiguration>().GetConnectionString("Postgres")
            ?? throw new InvalidOperationException("ConnectionStrings:Postgres manquant.")));
        services.AddScoped<IGroupsDbContext>(sp => sp.GetRequiredService<GroupsDbContext>());
        services.AddOptions<GroupsOptions>().BindConfiguration(GroupsOptions.Section);
        services.AddScoped<IGroupLookup, GroupLookup>();
        services.AddScoped<GroupImporter>();
        services.AddScoped<IGroupImporter>(sp => sp.GetRequiredService<GroupImporter>());
        services.AddScoped<GroupTreeService>();
        services.AddValidatorsFromAssemblyContaining<GroupSyncRequestValidator>(includeInternalTypes: true);

        services.AddAuthorizationBuilder()
            .AddPolicy(AuthPolicies.GroupSync, policy => policy
                .AddAuthenticationSchemes("Bearer", ApiKeyAuthenticationHandler.SchemeName)
                .RequireAuthenticatedUser()
                .RequireAssertion(ctx =>
                    ctx.User.HasClaim(AppClaims.ApiKey, "GroupSync")
                    || (ctx.User.HasClaim(AppClaims.Role, AppRoles.Admin) && AccountPolicies.IsComplete(ctx.User))));

        return services;
    }

    public static IEndpointRouteBuilder MapGroupsModule(this IEndpointRouteBuilder app) => app.MapGroupsEndpoints();

    public static Task MigrateGroupsDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        var db = services.GetRequiredService<GroupsDbContext>();
        return db.Database.MigrateAsync(cancellationToken);
    }

    /// <summary>Pour les health checks.</summary>
    public static Task<bool> CanConnectGroupsDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default) =>
        services.GetRequiredService<GroupsDbContext>().Database.CanConnectAsync(cancellationToken);
}
