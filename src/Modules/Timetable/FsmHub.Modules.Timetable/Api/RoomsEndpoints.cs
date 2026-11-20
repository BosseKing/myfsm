using System.Security.Claims;
using FsmHub.Modules.Timetable.Application;
using FsmHub.Modules.Timetable.Domain;
using FsmHub.Modules.Timetable.Infrastructure;
using FsmHub.SharedKernel.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace FsmHub.Modules.Timetable.Api;

/// <summary>
/// Salles libres. Derrière le feature flag Timetable:RoomOccupancy:Enabled (désactivé par défaut) : les routes
/// restent décrites dans OpenAPI mais répondent 404 feature_disabled. Consultation et favoris ouverts aux comptes
/// non vérifiés (accès limité) ; « En fait occupée » réservé aux comptes vérifiés.
/// </summary>
internal static class RoomsEndpoints
{
    public static IEndpointRouteBuilder MapRoomsEndpoints(this IEndpointRouteBuilder app)
    {
        var rooms = app.MapGroup("/api/rooms").WithTags("Rooms").RequireAuthorization(AuthPolicies.Authenticated)
            .AddEndpointFilter(FlagFilter).AddEndpointFilter(ErrorFilter).ProducesProblem(StatusCodes.Status404NotFound);

        rooms.MapGet("/now", async (ClaimsPrincipal u, RoomService s, CancellationToken ct) => TypedResults.Ok(await s.NowAsync(UserId(u), Verified(u), ct)))
            .WithName("GetRoomsNow").WithSummary("Salles libres en ce moment (heure de la faculté), triées par durée de disponibilité, favoris à part.");
        rooms.MapGet("/search", async (ClaimsPrincipal u, RoomService s, DateOnly date, int from, int? to, string? building, RoomType? type, int? minCapacity, CancellationToken ct) =>
                TypedResults.Ok(await s.SearchAsync(UserId(u), date, from, to ?? from, building, type, minCapacity, ct)))
            .WithName("SearchRooms").WithSummary("Salles libres un jour donné pendant tous les créneaux de from à to (inclus).");
        rooms.MapGet("/filters", async (RoomService s, CancellationToken ct) => TypedResults.Ok(await s.FiltersAsync(ct)))
            .WithName("GetRoomFilters").WithSummary("Bâtiments, types, créneaux, dates de validité et catalogue des salles.");
        rooms.MapGet("/{key}", async (ClaimsPrincipal u, RoomService s, string key, DateOnly? week, CancellationToken ct) =>
                TypedResults.Ok(await s.DetailAsync(UserId(u), Verified(u), key, week, ct)))
            .WithName("GetRoom").WithSummary("Salle : occupation de la semaine (week = une date de la semaine) et état actuel.");
        rooms.MapPut("/{key}/favorite", async (ClaimsPrincipal u, RoomService s, string key, CancellationToken ct) =>
            { await s.SetFavoriteAsync(UserId(u), key, true, ct); return TypedResults.NoContent(); })
            .WithName("AddFavoriteRoom").WithSummary("Épingler une salle (20 au plus).");
        rooms.MapDelete("/{key}/favorite", async (ClaimsPrincipal u, RoomService s, string key, CancellationToken ct) =>
            { await s.SetFavoriteAsync(UserId(u), key, false, ct); return TypedResults.NoContent(); })
            .WithName("RemoveFavoriteRoom");
        rooms.MapPost("/{key}/report", async Task<Results<Ok<RoomNowDto>, ProblemHttpResult>> (ClaimsPrincipal u, RoomService s, string key, CancellationToken ct) =>
                Verified(u) ? TypedResults.Ok(await s.ReportAsync(UserId(u), key, ct))
                    : Problem(StatusCodes.Status403Forbidden, "not_verified", "Réservé aux comptes vérifiés."))
            .WithName("ReportRoomBusy").WithSummary("« En fait occupée » pour le créneau en cours (comptes vérifiés ; 10 par jour).");
        rooms.MapDelete("/{key}/report", async (ClaimsPrincipal u, RoomService s, string key, CancellationToken ct) =>
            { await s.CancelReportAsync(UserId(u), key, ct); return TypedResults.NoContent(); })
            .WithName("CancelRoomReport");

        var admin = app.MapGroup("/api/admin/rooms").WithTags("Rooms").RequireAuthorization(AuthPolicies.Admin)
            .AddEndpointFilter(FlagFilter).AddEndpointFilter(ErrorFilter);
        admin.MapGet("/", async (RoomService s, CancellationToken ct) => TypedResults.Ok(await s.AdminListAsync(ct)))
            .WithName("AdminListRooms").WithSummary("Fiches des salles : valeurs déduites et corrections.");
        admin.MapPut("/{key}", async (ClaimsPrincipal u, RoomService s, string key, UpdateRoomRequest r, CancellationToken ct) =>
            { await s.UpdateAsync(key, r, Name(u), ct); return TypedResults.NoContent(); })
            .WithName("AdminUpdateRoom").WithSummary("Corriger bâtiment, type, étage, capacité, masquage (jamais écrasés par la synchro).");
        admin.MapPost("/{key}/reset", async (ClaimsPrincipal u, RoomService s, string key, CancellationToken ct) =>
            { await s.ResetAsync(key, Name(u), ct); return TypedResults.NoContent(); })
            .WithName("AdminResetRoom").WithSummary("Revenir au bâtiment, type et étage déduits du nom.");

        // Jours sans cours : s'appliquent aux salles ET à l'emploi du temps (hors flag).
        var closures = app.MapGroup("/api/admin/timetable/closures").WithTags("Timetable").RequireAuthorization(AuthPolicies.Admin)
            .AddEndpointFilter(ErrorFilter);
        closures.MapGet("/", async (RoomService s, CancellationToken ct) => TypedResults.Ok(await s.ListClosuresAsync(ct)))
            .WithName("ListClosures").WithSummary("Jours ou périodes sans cours (vacances, examens).");
        closures.MapPost("/", async (ClaimsPrincipal u, RoomService s, ClosureRequest r, CancellationToken ct) => TypedResults.Ok(await s.AddClosureAsync(r, Name(u), ct)))
            .WithName("AddClosure").WithSummary("Ajouter une période sans cours (bornes incluses).");
        closures.MapDelete("/{id:guid}", async Task<Results<NoContent, ProblemHttpResult>> (RoomService s, Guid id, CancellationToken ct) =>
                await s.DeleteClosureAsync(id, ct) ? TypedResults.NoContent() : Problem(StatusCodes.Status404NotFound, "closure_not_found", "Période introuvable."))
            .WithName("DeleteClosure");
        return app;
    }

    private static async ValueTask<object?> FlagFilter(EndpointFilterInvocationContext context, EndpointFilterDelegate next) =>
        context.HttpContext.RequestServices.GetRequiredService<IOptionsMonitor<RoomOccupancyOptions>>().CurrentValue.Enabled
            ? await next(context)
            : Problem(StatusCodes.Status404NotFound, "feature_disabled", "Les salles libres ne sont pas encore activées.");

    private static async ValueTask<object?> ErrorFilter(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        try
        {
            return await next(context);
        }
        catch (RoomException ex)
        {
            return Problem(ex.Status, ex.Code, ex.Message);
        }
    }

    private static Guid UserId(ClaimsPrincipal u) => Guid.Parse(u.FindFirst(AppClaims.UserId)!.Value);

    private static bool Verified(ClaimsPrincipal u) =>
        u.FindFirst(AppClaims.Verified)?.Value is "true" or "True" || u.IsInRole(AppRoles.Admin) || u.IsInRole(AppRoles.Enseignant);

    private static string Name(ClaimsPrincipal u) => u.FindFirst(AppClaims.Name)?.Value ?? "Administration";

    private static ProblemHttpResult Problem(int status, string code, string detail) =>
        TypedResults.Problem(title: code, detail: detail, statusCode: status, extensions: new Dictionary<string, object?> { ["code"] = code });
}
