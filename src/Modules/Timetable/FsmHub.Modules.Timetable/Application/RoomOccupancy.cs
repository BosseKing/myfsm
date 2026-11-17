using FsmHub.Modules.Timetable.Domain;

namespace FsmHub.Modules.Timetable.Application;

/// <summary>
/// Feature flag de l'occupation des salles. DÉSACTIVÉ par défaut, en attente de l'accord de la
/// faculté (EduPage ne rend pas la vue par salle publique : rights.classrooms = false).
/// Désactivé : aucune donnée de salle n'est stockée et les endpoints /api/rooms/* répondent 404.
/// </summary>
public sealed class RoomOccupancyOptions
{
    public const string Section = "Timetable:RoomOccupancy";

    public bool Enabled { get; set; }
}

/// <summary>Instantanés d'occupation des salles (un par synchronisation).</summary>
internal interface IRoomOccupancyStore
{
    Task SaveAsync(RoomOccupancySnapshot snapshot, CancellationToken cancellationToken);

    Task<RoomOccupancySnapshot?> GetLatestAsync(CancellationToken cancellationToken);
}

// ---------- Réponses HTTP ----------

public sealed record RoomsResponse(
    DateTimeOffset DataFetchedAt,
    string TimetableNumber,
    int? EdupageYear,
    IReadOnlyList<RoomInfo> Rooms,
    IReadOnlyList<PeriodInfo> Periods,
    IReadOnlyList<DayInfo> Days,
    IReadOnlyList<WeekInfo> Weeks);

/// <param name="Day">Jour (0 = lundi).</param>
/// <param name="DayName">Nom du jour.</param>
/// <param name="Period">Période (1 = première).</param>
/// <param name="Start">Début de la période.</param>
/// <param name="End">Fin de la période.</param>
/// <param name="Week">Semaine demandée (0 = A, 1 = B) ; null = libre les deux semaines.</param>
/// <param name="DataFetchedAt">Date de la donnée EduPage utilisée.</param>
/// <param name="Rooms">Salles libres.</param>
public sealed record FreeRoomsResponse(
    int Day,
    string DayName,
    int Period,
    TimeOnly Start,
    TimeOnly End,
    int? Week,
    DateTimeOffset DataFetchedAt,
    IReadOnlyList<RoomInfo> Rooms);
