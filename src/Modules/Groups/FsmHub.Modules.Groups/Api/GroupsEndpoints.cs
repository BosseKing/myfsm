using System.Security.Claims;
using FsmHub.Infrastructure.Validation;
using FsmHub.Modules.Groups.Application;
using FsmHub.Modules.Groups.Contracts;
using FsmHub.SharedKernel.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;

namespace FsmHub.Modules.Groups.Api;

internal static class GroupsEndpoints
{
    public static IEndpointRouteBuilder MapGroupsEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").WithTags("Groups");

        api.MapGet("/groups/tree", async Task<Ok<GroupTreeResponse>> (GroupTreeService service, CancellationToken ct) =>
                TypedResults.Ok(await service.GetTreeAsync(ct)))
            .AllowAnonymous()
            .WithName("GetGroupTree")
            .WithSummary("Classes actives en cascade filière → niveau → TD → TP.");

        api.MapPost("/admin/groups/sync", SyncGroups)
            .RequireAuthorization(AuthPolicies.GroupSync)
            .WithValidation<GroupSyncRequest>()
            .WithName("SyncGroups")
            .WithSummary("Importe manuellement la liste complète des classes (admin ou clé d'API X-Api-Key). 409 si le garde-fou bloque.")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        api.MapGet("/admin/groups/sync-status", async Task<Ok<GroupSyncStatusResponse>> (GroupImporter importer, CancellationToken ct) =>
                TypedResults.Ok(await importer.GetStatusAsync(ct)))
            .RequireAuthorization(AuthPolicies.Admin)
            .WithName("GetGroupSyncStatus")
            .WithSummary("Date et résultat de la dernière synchronisation des classes (et de la dernière réussie).");

        api.MapGet("/admin/groups/sync-runs", async Task<Ok<IReadOnlyList<GroupImportResult>>> (GroupImporter importer, int? limit, CancellationToken ct) =>
                TypedResults.Ok(await importer.GetRecentRunsAsync(limit ?? 20, ct)))
            .RequireAuthorization(AuthPolicies.Admin)
            .WithName("ListGroupSyncRuns")
            .WithSummary("Historique des synchronisations des classes (les plus récentes d'abord).");

        return app;
    }

    private static async Task<Results<Ok<GroupImportResult>, ProblemHttpResult>> SyncGroups(
        GroupSyncRequest request, IGroupImporter importer, ClaimsPrincipal user, CancellationToken ct)
    {
        var trigger = user.HasClaim(AppClaims.Role, AppRoles.Admin) ? GroupSyncTrigger.Admin : GroupSyncTrigger.ApiKey;
        var command = new GroupImportCommand(
            request.Groups.Select(g => new GroupImportItem(g.EdupageId, g.Name, g.DisplayName)).ToList(),
            GroupSyncSource.Api,
            trigger,
            request.EdupageYear);

        var result = await importer.ImportAsync(command, ct);
        return result.Succeeded ? TypedResults.Ok(result) : result.ToGuardProblem();
    }

    internal static ProblemHttpResult ToGuardProblem(this GroupImportResult result) =>
        TypedResults.Problem(
            title: "sync_guard_triggered",
            detail: result.Error,
            statusCode: StatusCodes.Status409Conflict,
            extensions: new Dictionary<string, object?> { ["code"] = "sync_guard_triggered", ["runId"] = result.RunId });
}
