using System.Security.Claims;
using FsmHub.Modules.Search.Application;
using FsmHub.SharedKernel.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace FsmHub.Modules.Search.Api;

/// <summary>
/// Recherche globale. Le texte est envoyé dans le corps (POST) : il n'apparaît ni dans l'adresse, ni dans les
/// journaux d'ASP.NET ou de nginx. Comptes connectés seulement ; 60 recherches par minute et par compte.
/// </summary>
internal static class SearchEndpoints
{
    public static IEndpointRouteBuilder MapSearchEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/search").WithTags("Search")
            .RequireAuthorization(AuthPolicies.Authenticated)
            .RequireRateLimiting(RateLimitPolicies.Search)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        g.MapPost("/suggest", async (ClaimsPrincipal u, SearchService s, SuggestRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.SuggestAsync(UserId(u), r.Q, ct)))
            .WithName("SearchSuggest")
            .WithSummary("Suggestions pendant la frappe : 3 résultats par type, selon les droits de chaque module.");
        g.MapPost("/", async (ClaimsPrincipal u, SearchService s, SearchQueryRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.SearchAsync(UserId(u), r, ct)))
            .WithName("Search")
            .WithSummary("Page de résultats : « Tout » (5 par type) ou un type (20 par page), avec les nombres par type en première page.");

        app.MapGet("/api/admin/search/people-limits", async (SearchService s, CancellationToken ct) => TypedResults.Ok(await s.PeopleLimitsAsync(ct)))
            .WithTags("Search").RequireAuthorization(AuthPolicies.Admin)
            .WithName("SearchPeopleLimits")
            .WithSummary("Comptes ayant atteint le plafond horaire de recherches de personnes (30 derniers jours, sans les termes).");
        return app;
    }

    private static Guid UserId(ClaimsPrincipal user) => Guid.Parse(user.FindFirst(AppClaims.UserId)!.Value);
}
