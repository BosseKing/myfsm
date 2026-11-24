using System.Security.Claims;
using FsmHub.Modules.Interactions.Application;
using FsmHub.Modules.Interactions.Contracts;
using FsmHub.SharedKernel.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace FsmHub.Modules.Interactions.Api;

/// <summary>Commentaires, signalements et modération des commentaires, pour tous les modules (droits décidés par chacun).</summary>
internal static class InteractionsEndpoints
{
    public static IEndpointRouteBuilder MapInteractionsEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/interactions")
            .WithTags("Interactions")
            .RequireAuthorization(AuthPolicies.VerifiedUser)
            .AddEndpointFilter(async (context, next) =>
            {
                try
                {
                    return await next(context);
                }
                catch (InteractionException ex)
                {
                    return TypedResults.Problem(title: ex.Code, detail: ex.Message, statusCode: ex.Status,
                        extensions: new Dictionary<string, object?> { ["code"] = ex.Code });
                }
            })
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        g.MapPost("/threads", async (ClaimsPrincipal u, InteractionService s, ThreadsRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.ThreadsAsync(UserId(u), r.Contents, ct)))
            .WithName("GetInteractionThreads")
            .WithSummary("Fils de commentaires de plusieurs contenus (50 au plus) ; les contenus inaccessibles sont absents de la réponse.");

        g.MapPost("/comments", async (ClaimsPrincipal u, InteractionService s, NewCommentRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.CommentAsync(UserId(u), r, ct)))
            .WithName("AddInteractionComment")
            .WithSummary("Commentaire ou réponse (un seul niveau). 30 par heure et par module ; 403 posting_suspended ; 429 comment_rate_limited.")
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        g.MapDelete("/comments/{id:guid}", async (ClaimsPrincipal u, InteractionService s, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await s.DeleteAsync(UserId(u), id, ct)))
            .WithName("DeleteInteractionComment");

        g.MapPost("/comments/{id:guid}/reports", async (ClaimsPrincipal u, InteractionService s, Guid id, InteractionReportRequest r, CancellationToken ct) =>
            {
                await s.ReportCommentAsync(UserId(u), id, r, ct);
                return TypedResults.NoContent();
            })
            .WithName("ReportInteractionComment")
            .WithSummary("Un signalement actif par compte ; masqué au 3e.");

        g.MapPost("/comments/{id:guid}/moderation/{decision}", async (ClaimsPrincipal u, InteractionService s, Guid id, string decision, CommentDecisionRequest r, CancellationToken ct) =>
            {
                await s.ModerateCommentAsync(UserId(u), id, decision, r, ct);
                return TypedResults.NoContent();
            })
            .WithName("ModerateInteractionComment")
            .WithSummary("decision : remove (motif), restore (commentaire masqué), dismiss (signalements rejetés). Modérateurs du contenu seulement.");

        g.MapGet("/comments/queue", async (ClaimsPrincipal u, InteractionService s, string? module, string? scope, CancellationToken ct) =>
                TypedResults.Ok(await s.QueueAsync(UserId(u), module, ct, scope)))
            .WithName("GetInteractionCommentQueue")
            .WithSummary("Commentaires masqués ou signalés que je peux modérer (scope : club, groupe… selon le module).");

        g.MapPost("/reports", async (ClaimsPrincipal u, InteractionService s, InteractionContentReport r, CancellationToken ct) =>
            {
                await s.ReportContentAsync(UserId(u), r, ct);
                return TypedResults.NoContent();
            })
            .WithName("ReportInteractionContent")
            .WithSummary("Signaler un contenu (publication, ressource, annonce, profil…). Masqué au 3e si le module le demande.");

        return app;
    }

    private static Guid UserId(ClaimsPrincipal user) => Guid.Parse(user.FindFirst(AppClaims.UserId)!.Value);
}
