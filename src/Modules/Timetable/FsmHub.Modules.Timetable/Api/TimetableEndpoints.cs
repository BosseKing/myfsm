using FsmHub.Modules.Groups.Contracts;
using FsmHub.Modules.Timetable.Application;
using FsmHub.Modules.Timetable.Infrastructure;
using FsmHub.SharedKernel.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;

namespace FsmHub.Modules.Timetable.Api;

internal static class TimetableEndpoints
{
    public static IEndpointRouteBuilder MapTimetableEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/admin/edupage/sync", SyncNow)
            .WithTags("EduPage")
            .RequireAuthorization(AuthPolicies.Admin)
            .WithName("SyncGroupsFromEduPage")
            .WithSummary("Récupère tout de suite les classes sur EduPage et les synchronise (1 essai). "
                + "409 si le garde-fou bloque ou si une synchronisation est en cours, 502 si EduPage est injoignable.");
        return app;
    }

    private static async Task<Results<Ok<GroupImportResult>, ProblemHttpResult>> SyncNow(
        EduPageClassSyncService service, ISyncLock syncLock, CancellationToken ct)
    {
        await using var handle = await syncLock.TryAcquireAsync(NightlyEduPageSyncService.LockName, TimeSpan.FromMinutes(10));
        if (handle is null)
        {
            return Problem(StatusCodes.Status409Conflict, "sync_in_progress", "Une synchronisation est déjà en cours.", null);
        }

        var result = await service.SyncAsync(GroupSyncTrigger.Admin, maxAttempts: 1, ct);
        if (result.Succeeded)
        {
            return TypedResults.Ok(result);
        }

        return result.GuardTriggered
            ? Problem(StatusCodes.Status409Conflict, "sync_guard_triggered", result.Error, result.RunId)
            : Problem(StatusCodes.Status502BadGateway, "edupage_unavailable", result.Error, result.RunId);
    }

    private static ProblemHttpResult Problem(int status, string code, string? detail, Guid? runId) =>
        TypedResults.Problem(
            title: code,
            detail: detail,
            statusCode: status,
            extensions: new Dictionary<string, object?> { ["code"] = code, ["runId"] = runId });
}
