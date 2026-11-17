using System.Security.Claims;
using FsmHub.Modules.Timetable.Application;
using FsmHub.SharedKernel.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;

namespace FsmHub.Modules.Timetable.Api;

/// <summary>Emploi du temps par classe. L'occupation des salles reste à part (RoomsEndpoints, feature flag).</summary>
internal static class ClassTimetableEndpoints
{
    public static IEndpointRouteBuilder MapClassTimetableEndpoints(this IEndpointRouteBuilder app)
    {
        // Accessible aux comptes non vérifiés : c'est l'accès limité prévu.
        app.MapGet("/api/timetable/me", GetMine)
            .WithTags("Timetable")
            .RequireAuthorization(AuthPolicies.Authenticated)
            .WithName("GetMyTimetable")
            .WithSummary("Emploi du temps de ma classe pour une semaine (week = une date de la semaine, défaut : aujourd'hui). "
                + "status : available, not_synced, no_group, not_applicable (enseignant, admin), out_of_period, no_sessions.");

        var admin = app.MapGroup("/api/admin/timetable")
            .WithTags("Timetable")
            .RequireAuthorization(AuthPolicies.Admin);

        admin.MapGet("/status", GetStatus)
            .WithName("GetTimetableStatus")
            .WithSummary("Emploi du temps en vigueur et dernier import bloqué par le garde-fou (séances avant / après).");

        admin.MapPost("/week-parity", SetWeekParity)
            .WithName("SetTimetableWeekParity")
            .WithSummary("Inverse (ou non) l'alternance des semaines A / B de l'emploi du temps en vigueur.");

        admin.MapPost("/versions/{versionId:guid}/apply", ForceApply)
            .WithName("ForceApplyTimetable")
            .WithSummary("Applique de force un import bloqué par le garde-fou.");

        return app;
    }

    private static async Task<Ok<MyTimetableResponse>> GetMine(
        ClaimsPrincipal user, ClassTimetableService service, DateOnly? week, CancellationToken ct)
    {
        var isStudent = user.IsInRole(AppRoles.Etudiant) || user.IsInRole(AppRoles.Delegue);
        Guid? groupId = Guid.TryParse(user.FindFirst(AppClaims.GroupId)?.Value, out var id) ? id : null;
        return TypedResults.Ok(await service.GetMyTimetableAsync(isStudent, groupId, week, ct));
    }

    private static async Task<Ok<TimetableAdminStatusResponse>> GetStatus(ClassTimetableService service, CancellationToken ct) =>
        TypedResults.Ok(await service.GetAdminStatusAsync(ct));

    private static async Task<Results<Ok<TimetableAdminStatusResponse>, ProblemHttpResult>> SetWeekParity(
        SetWeekParityRequest request, ClassTimetableService service, CancellationToken ct)
    {
        if (!await service.SetParityInvertedAsync(request.Inverted, ct))
        {
            return Problem(StatusCodes.Status404NotFound, "timetable_not_synced", "Aucun emploi du temps en vigueur.");
        }

        return TypedResults.Ok(await service.GetAdminStatusAsync(ct));
    }

    private static async Task<Results<Ok<TimetableAdminStatusResponse>, ProblemHttpResult>> ForceApply(
        Guid versionId, ClassTimetableService service, CancellationToken ct)
    {
        if (!await service.ForceApplyAsync(versionId, ct))
        {
            return Problem(StatusCodes.Status404NotFound, "timetable_import_not_found",
                "Cet import n'est plus en attente (déjà appliqué ou remplacé par une synchro plus récente).");
        }

        return TypedResults.Ok(await service.GetAdminStatusAsync(ct));
    }

    private static ProblemHttpResult Problem(int status, string code, string detail) =>
        TypedResults.Problem(title: code, detail: detail, statusCode: status, extensions: new Dictionary<string, object?> { ["code"] = code });
}
