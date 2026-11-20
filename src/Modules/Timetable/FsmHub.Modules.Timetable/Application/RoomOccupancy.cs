using FsmHub.Modules.Timetable.Domain;

namespace FsmHub.Modules.Timetable.Application;

/// <summary>
/// Feature flag des salles libres. DÉSACTIVÉ par défaut (production) : activé par l'administrateur une fois
/// l'accord de la faculté obtenu. Désactivé : les endpoints /api/rooms/* et /api/admin/rooms/* répondent 404.
/// </summary>
public sealed class RoomOccupancyOptions
{
    public const string Section = "Timetable:RoomOccupancy";

    public bool Enabled { get; set; }
}

/// <summary>Erreur métier des salles (Problem Details avec un code stable).</summary>
internal sealed class RoomException(int status, string code, string message) : Exception(message)
{
    public int Status { get; } = status;
    public string Code { get; } = code;
}

// ======================= Réponses =======================

/// <summary>Salle : valeurs de l'admin si elles existent, sinon celles déduites du nom EduPage.</summary>
public sealed record RoomDto(string Key, string Name, string? Building, RoomType Type, int? Floor, int? Capacity);

public sealed record RoomPeriodDto(int Number, string Start, string End);

/// <summary>
/// FreeUntil : « HH:mm » : début du prochain cours dans la salle ; null : libre jusqu'à la fin de la journée.<br/>
/// ReportCount : Signalements « en fait occupée » actifs pour ce créneau (3 : la salle est retirée de la liste).
/// </summary>
public sealed record FreeRoomDto(RoomDto Room, string? FreeUntil, int ReportCount, bool ReportedByMe, bool IsFavorite);

/// <summary>
/// Free : Libre maintenant (selon l'emploi du temps et les signalements).<br/>
/// Until : « HH:mm » : libre jusqu'à (null : fin de journée) ou occupée jusqu'à.<br/>
/// Subject : Cours en cours dans la salle, si elle est occupée.
/// </summary>
public sealed record FavoriteRoomDto(RoomDto Room, bool Free, string? Until, string? Subject);

/// <summary>
/// Salles libres en ce moment (heure de la faculté, Africa/Tunis).<br/>
/// Period : Créneau de référence : en cours, ou le prochain après une courte pause (null hors des cours).<br/>
/// SyncedAt : Dernière récupération de l'emploi du temps officiel.<br/>
/// CanReport : Compte vérifié et créneau en cours : « En fait occupée » est possible.
/// </summary>
public sealed record RoomsNowResponse(
    RoomDayStatus Status, DateOnly Date, string Time, RoomPeriodDto? Period, string? ClosureLabel, DateTimeOffset? SyncedAt,
    IReadOnlyList<FavoriteRoomDto> Favorites, IReadOnlyList<FreeRoomDto> Rooms, bool CanReport);

/// <summary>Salles libres pendant tous les créneaux demandés.</summary>
public sealed record RoomsSearchResponse(
    RoomDayStatus Status, DateOnly Date, IReadOnlyList<RoomPeriodDto> Periods, string? ClosureLabel, DateTimeOffset? SyncedAt,
    IReadOnlyList<FreeRoomDto> Rooms);

/// <summary>Rooms : catalogue des salles visibles, triées par nom (recherche « Trouver une salle »).</summary>
public sealed record RoomFiltersResponse(
    IReadOnlyList<string> Buildings, IReadOnlyList<RoomType> Types, IReadOnlyList<RoomPeriodDto> Periods,
    DateOnly? ValidFrom, DateOnly? ValidTo, DateOnly Today, DateTimeOffset? SyncedAt, IReadOnlyList<RoomDto> Rooms);

/// <summary>Séance dans une salle (Classes : noms des classes qui la suivent).</summary>
public sealed record RoomSessionDto(
    string Start, string End, int StartPeriod, int EndPeriod, string Subject, string? Kind,
    IReadOnlyList<string> Teachers, IReadOnlyList<string> Classes, WeekPattern Weeks);

public sealed record RoomDayDto(DateOnly Date, int DayOfWeek, bool InPeriod, string? Closure, IReadOnlyList<RoomSessionDto> Sessions);

/// <summary>État de la salle maintenant (pour « En fait occupée »).</summary>
public sealed record RoomNowDto(RoomDayStatus Status, RoomPeriodDto? Period, bool FreeNow, int ReportCount, bool ReportedByMe, bool CanReport);

/// <summary>Détail d'une salle : occupation de la semaine (même présentation que l'emploi du temps).</summary>
public sealed record RoomDetailResponse(
    RoomDto Room, bool IsFavorite, DateTimeOffset? SyncedAt, DateOnly Monday, WeekLetter Parity, DateOnly Today,
    IReadOnlyList<RoomPeriodDto> Periods, IReadOnlyList<RoomDayDto> Days, RoomNowDto Now);

// ======================= Administration =======================

/// <summary>Fiche complète : valeurs déduites (Auto…) et corrections de l'admin (null : valeur déduite).</summary>
public sealed record AdminRoomDto(
    string Key, string Name, string? EdupageId, string? AutoBuilding, RoomType AutoType, int? AutoFloor,
    string? Building, RoomType? Type, int? Floor, int? Capacity, bool Hidden,
    DateTimeOffset? AdminUpdatedAt, string? AdminUpdatedBy, int SessionsPerWeek, DateTimeOffset LastSeenAt);

/// <param name="Building">Null : bâtiment déduit du nom.</param>
/// <param name="Type">Null : type déduit du nom.</param>
/// <param name="Floor">Null : étage déduit du nom.</param>
/// <param name="Capacity">Nombre de places (null : inconnu).</param>
/// <param name="Hidden">Pas une salle de cours : masquée des listes.</param>
public sealed record UpdateRoomRequest(string? Building, RoomType? Type, int? Floor, int? Capacity, bool Hidden);

public sealed record ClosureDto(Guid Id, string Label, DateOnly StartDate, DateOnly EndDate, string CreatedBy, DateTimeOffset CreatedAt);

/// <param name="Label">Ex. : « Vacances d'hiver », « Semaine d'examens ».</param>
/// <param name="StartDate">Premier jour sans cours.</param>
/// <param name="EndDate">Dernier jour sans cours (inclus).</param>
public sealed record ClosureRequest(string Label, DateOnly StartDate, DateOnly EndDate);

/// <summary>Occupation d'une journée, mise en cache (Redis) par version d'emploi du temps et par date.</summary>
internal interface IRoomDayCache
{
    Task<Dictionary<string, int[]>?> GetAsync(Guid versionId, DateOnly date);

    Task SetAsync(Guid versionId, DateOnly date, Dictionary<string, int[]> occupancy);
}

/// <summary>Mise à jour du catalogue des salles pendant la synchro EduPage (implémenté par RoomService).</summary>
internal interface IRoomCatalog
{
    /// <param name="rooms">KeyName : nom utilisé par les séances (nom court EduPage) ; DisplayName : nom affiché.</param>
    /// <param name="complete">Liste complète (synchro) : les fiches disparues sans correction ni favori sont retirées.</param>
    /// <param name="ct">Annulation.</param>
    Task<int> SyncCatalogAsync(IEnumerable<(string? EdupageId, string KeyName, string DisplayName)> rooms, bool complete, CancellationToken ct);
}
