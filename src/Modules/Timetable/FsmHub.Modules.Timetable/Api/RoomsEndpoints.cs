using FsmHub.Modules.Timetable.Application;
using FsmHub.Modules.Timetable.Domain;
using FsmHub.SharedKernel.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace FsmHub.Modules.Timetable.Api;

/// <summary>
/// Salles libres / occupées. Derrière le feature flag Timetable:RoomOccupancy:Enabled (désactivé par défaut) :
/// les routes restent décrites dans OpenAPI (client TypeScript stable) mais répondent 404 feature_disabled.
/// Accessibles aux comptes non vérifiés (consultation des salles autorisée).
/// </summary>
internal static class RoomsEndpoints
{
    public static IEndpointRouteBuilder MapRoomsEndpoints(this IEndpointRouteBuilder app)
    {
        var rooms = app.MapGroup("/api/rooms")
            .WithTags("Rooms")
            .RequireAuthorization(AuthPolicies.Authenticated)
            .AddEndpointFilter(async (context, next) =>
                context.HttpContext.RequestServices.GetRequiredService<IOptionsMonitor<RoomOccupancyOptions>>().CurrentValue.Enabled
                    ? await next(context)
                    : Problem(StatusCodes.Status404NotFound, "feature_disabled", "L'occupation des salles n'est pas encore activée."))
            .ProducesProblem(StatusCodes.Status404NotFound);

        rooms.MapGet("/", ListRooms)
            .WithName("ListRooms")
            .WithSummary("Salles, périodes, jours et semaines de l'emploi du temps en vigueur.");

        rooms.MapGet("/free", FreeRooms)
            .WithName("GetFreeRooms")
            .WithSummary("Salles libres pour un jour (0 = lundi) et une période (1 = première). "
                + "week : 0 = semaine A, 1 = semaine B ; absent = libre les deux semaines.");

        return app;
    }

    private static async Task<Results<Ok<RoomsResponse>, ProblemHttpResult>> ListRooms(IRoomOccupancyStore store, CancellationToken ct)
    {
        var snapshot = await store.GetLatestAsync(ct);
        if (snapshot is null)
        {
            return NoData();
        }

        return TypedResults.Ok(new RoomsResponse(snapshot.FetchedAt, snapshot.TimetableNumber, snapshot.EdupageYear,
            snapshot.Rooms.OrderBy(r => r.Name, StringComparer.Ordinal).ToList(), snapshot.Periods, snapshot.Days, snapshot.Weeks));
    }

    private static async Task<Results<Ok<FreeRoomsResponse>, ProblemHttpResult>> FreeRooms(
        int day, int period, int? week, IRoomOccupancyStore store, CancellationToken ct)
    {
        var snapshot = await store.GetLatestAsync(ct);
        if (snapshot is null)
        {
            return NoData();
        }

        var dayInfo = snapshot.Days.FirstOrDefault(d => d.Index == day);
        var periodInfo = snapshot.Periods.FirstOrDefault(p => p.Number == period);
        if (dayInfo is null || periodInfo is null || (week is { } w && snapshot.Weeks.All(x => x.Index != w)))
        {
            return Problem(StatusCodes.Status400BadRequest, "invalid_slot", "Jour, période ou semaine inconnu(e).");
        }

        return TypedResults.Ok(new FreeRoomsResponse(day, dayInfo.Name, period, periodInfo.Start, periodInfo.End, week,
            snapshot.FetchedAt, RoomAvailability.FreeRooms(snapshot, day, period, week)));
    }

    private static ProblemHttpResult NoData() =>
        Problem(StatusCodes.Status404NotFound, "room_data_unavailable", "Aucune donnée de salles : la synchronisation EduPage n'a pas encore eu lieu.");

    private static ProblemHttpResult Problem(int status, string code, string detail) =>
        TypedResults.Problem(title: code, detail: detail, statusCode: status, extensions: new Dictionary<string, object?> { ["code"] = code });
}
