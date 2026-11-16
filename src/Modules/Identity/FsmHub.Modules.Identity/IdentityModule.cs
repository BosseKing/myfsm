using FluentValidation;
using FsmHub.Modules.Identity.Api;
using FsmHub.Modules.Identity.Application;
using FsmHub.Modules.Identity.Application.Abstractions;
using FsmHub.Modules.Identity.Contracts;
using FsmHub.Modules.Identity.Infrastructure;
using FsmHub.Modules.Identity.Infrastructure.Persistence;
using FsmHub.Modules.Identity.Infrastructure.Redis;
using FsmHub.Modules.Identity.Infrastructure.Security;
using FsmHub.SharedKernel.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace FsmHub.Modules.Identity;

public static class IdentityModule
{
    public static IServiceCollection AddIdentityModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<IdentityDbContext>((sp, o) => IdentityDbContext.Configure(o,
            sp.GetRequiredService<IConfiguration>().GetConnectionString("Postgres")
            ?? throw new InvalidOperationException("ConnectionStrings:Postgres manquant.")));
        services.AddScoped<IIdentityDbContext>(sp => sp.GetRequiredService<IdentityDbContext>());

        AddValidatedOptions<AuthOptions>(services, AuthOptions.Section);
        AddValidatedOptions<JwtOptions>(services, JwtOptions.Section);
        AddValidatedOptions<SecurityOptions>(services, SecurityOptions.Section);
        AddValidatedOptions<LoginThrottleOptions>(services, LoginThrottleOptions.Section);
        AddValidatedOptions<FrontendOptions>(services, FrontendOptions.Section);
        services.AddOptions<BootstrapAdminOptions>().BindConfiguration(BootstrapAdminOptions.Section);

        // Infrastructure
        services.AddSingleton<IPasswordHasher, PasswordHasherAdapter>();
        services.AddSingleton<ISecretHasher, SecretHasher>();
        services.AddSingleton<IAccessTokenIssuer, JwtAccessTokenIssuer>();
        services.AddSingleton<ILoginThrottle, RedisLoginThrottle>();
        services.AddSingleton<ICodeSendLimiter, RedisCodeSendLimiter>();
        services.AddSingleton<IRevokedSessionStore, RedisRevokedSessionStore>();
        services.AddSingleton<IIdentityEmails, IdentityEmails>();
        services.AddScoped<IUserDirectory, UserDirectory>();
        services.AddScoped<FsmHub.Modules.Groups.Contracts.IGroupMembershipHandler, GroupMembershipHandler>();

        // Application
        services.AddScoped<SessionService>();
        services.AddScoped<AuthService>();
        services.AddScoped<UniversityVerificationService>();
        services.AddScoped<PasswordResetService>();
        services.AddScoped<InvitationService>();
        services.AddScoped<AdminUserService>();
        services.AddScoped<DelegateService>();
        services.AddScoped<GroupSelectionService>();
        services.AddScoped<BootstrapAdminSeeder>();
        services.AddScoped<AuthResponseFactory>();
        services.AddValidatorsFromAssemblyContaining<RegisterRequestValidator>(includeInternalTypes: true);

        AddJwtAuthentication(services);
        AddAuthorizationPolicies(services);
        return services;
    }

    public static IEndpointRouteBuilder MapIdentityModule(this IEndpointRouteBuilder app)
    {
        app.MapAuthEndpoints();
        app.MapAccountEndpoints();
        app.MapManagementEndpoints();
        return app;
    }

    public static Task MigrateIdentityDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default) =>
        services.GetRequiredService<IdentityDbContext>().Database.MigrateAsync(cancellationToken);

    public static Task SeedBootstrapAdminAsync(this IServiceProvider services, CancellationToken cancellationToken = default) =>
        services.GetRequiredService<BootstrapAdminSeeder>().SeedAsync(cancellationToken);

    private static void AddValidatedOptions<T>(IServiceCollection services, string section) where T : class =>
        services.AddOptions<T>().BindConfiguration(section).ValidateDataAnnotations().ValidateOnStart();

    private static void AddJwtAuthentication(IServiceCollection services)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();

        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwtOptions) =>
            {
                var jwt = jwtOptions.Value;
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = jwt.Audience,
                    IssuerSigningKey = jwt.GetSecurityKey(),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = AppClaims.Name,
                    RoleClaimType = AppClaims.Role,
                };
                bearer.Events = new JwtBearerEvents
                {
                    // SignalR : le navigateur passe le token en query string sur /hubs/*.
                    OnMessageReceived = ctx =>
                    {
                        var token = ctx.Request.Query["access_token"].ToString();
                        if (!string.IsNullOrEmpty(token) && ctx.HttpContext.Request.Path.StartsWithSegments("/hubs"))
                        {
                            ctx.Token = token;
                        }

                        return Task.CompletedTask;
                    },

                    // Refuse un access token dont la session a été révoquée (logout, suspension, reset).
                    OnTokenValidated = async ctx =>
                    {
                        if (!Guid.TryParse(ctx.Principal?.FindFirst(AppClaims.SessionId)?.Value, out var sessionId))
                        {
                            ctx.Fail("Claim sid manquant.");
                            return;
                        }

                        // Fail-open : si Redis est indisponible, le store logge un avertissement et
                        // répond « non révoquée » (le token expire de toute façon en 15 min).
                        var store = ctx.HttpContext.RequestServices.GetRequiredService<IRevokedSessionStore>();
                        if (await store.IsRevokedAsync(sessionId))
                        {
                            ctx.Fail("Session révoquée.");
                        }
                    },
                };
            });
    }

    private static void AddAuthorizationPolicies(IServiceCollection services)
    {
        // Toutes les policies (sauf AllowIncompleteAccount) refusent un compte incomplet :
        // classe à rechoisir (nouvelle année universitaire) ou mot de passe à changer (admin initial).
        static AuthorizationPolicyBuilder Base() => new AuthorizationPolicyBuilder(JwtBearerDefaults.AuthenticationScheme)
            .RequireAuthenticatedUser()
            .RequireAssertion(ctx => AccountPolicies.IsComplete(ctx.User));

        var authenticated = Base().Build();

        services.AddAuthorizationBuilder()
            .SetDefaultPolicy(authenticated)
            .SetFallbackPolicy(authenticated) // sécurisé par défaut : tout endpoint non annoté exige une connexion
            .AddPolicy(AuthPolicies.Authenticated, authenticated)
            .AddPolicy(AuthPolicies.AllowIncompleteAccount, p => p
                .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
                .RequireAuthenticatedUser())
            .AddPolicy(AuthPolicies.VerifiedUser, Base().RequireClaim(AppClaims.Verified, "true").Build())
            .AddPolicy(AuthPolicies.Delegate, Base().RequireClaim(AppClaims.Verified, "true").RequireRole(AppRoles.Delegue).Build())
            .AddPolicy(AuthPolicies.TeacherOrAdmin, Base().RequireRole(AppRoles.Enseignant, AppRoles.Admin).Build())
            .AddPolicy(AuthPolicies.Admin, Base().RequireRole(AppRoles.Admin).Build());
    }
}
