using FsmHub.Infrastructure.Security;
using FsmHub.SharedKernel.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi;

namespace FsmHub.Api.OpenApi;

/// <summary>
/// Document OpenAPI (natif .NET 10) servi sur /openapi/v1.json. Il sert de source au client
/// TypeScript du frontend : operationId = nom de l'endpoint (WithName), enums en chaînes.
/// </summary>
internal static class OpenApiConfiguration
{
    private const string BearerScheme = "Bearer";
    private const string ApiKeyScheme = "ApiKey";

    public static IServiceCollection AddFsmHubOpenApi(this IServiceCollection services) =>
        services.AddOpenApi("v1", options =>
        {
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info = new OpenApiInfo
                {
                    Title = "FSM Hub API",
                    Version = "v1",
                    Description = "API de la plateforme de la Faculté des Sciences de Monastir. "
                        + "Le refresh token est transmis dans un cookie HttpOnly (envoyer les requêtes /api/auth/* avec credentials).",
                };

                document.Components ??= new OpenApiComponents();
                document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
                document.Components.SecuritySchemes[BearerScheme] = new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer",
                    BearerFormat = "JWT",
                    Description = "Access token JWT (15 min) obtenu via /api/auth/login ou /api/auth/refresh.",
                };
                document.Components.SecuritySchemes[ApiKeyScheme] = new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.ApiKey,
                    In = ParameterLocation.Header,
                    Name = ApiKeyAuthenticationHandler.HeaderName,
                    Description = "Clé d'API de service (synchronisation EduPage).",
                };
                return Task.CompletedTask;
            });

            // Toute opération non anonyme exige le Bearer (la fallback policy protège tout par défaut).
            options.AddOperationTransformer((operation, context, _) =>
            {
                var metadata = context.Description.ActionDescriptor.EndpointMetadata;
                if (metadata.OfType<IAllowAnonymous>().Any())
                {
                    return Task.CompletedTask;
                }

                operation.Security ??= [];
                operation.Security.Add(new OpenApiSecurityRequirement
                {
                    [new OpenApiSecuritySchemeReference(BearerScheme, context.Document)] = [],
                });

                var usesApiKey = metadata.OfType<IAuthorizeData>().Any(a => a.Policy == AuthPolicies.GroupSync);
                if (usesApiKey)
                {
                    operation.Security.Add(new OpenApiSecurityRequirement
                    {
                        [new OpenApiSecuritySchemeReference(ApiKeyScheme, context.Document)] = [],
                    });
                }

                return Task.CompletedTask;
            });
        });
}
