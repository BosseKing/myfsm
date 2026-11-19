using System.Text.Json.Serialization;
using FsmHub.Modules.Timetable.Domain;

namespace FsmHub.Modules.Timetable.Application;

/// <summary>Ce que l'écran doit afficher.</summary>
public enum MyTimetableStatus
{
    /// <summary>Emploi du temps disponible (des jours peuvent être vides).</summary>
    [JsonStringEnumMemberName("available")] Available,

    /// <summary>Aucun emploi du temps importé depuis EduPage pour l'instant.</summary>
    [JsonStringEnumMemberName("not_synced")] NotSynced,

    /// <summary>Étudiant sans classe (à choisir).</summary>
    [JsonStringEnumMemberName("no_group")] NoGroup,

    /// <summary>Enseignant ou admin : pas d'emploi du temps de classe (emploi du temps enseignant à venir).</summary>
    [JsonStringEnumMemberName("not_applicable")] NotApplicable,

    /// <summary>Semaine demandée hors des dates de validité (examens, vacances).</summary>
    [JsonStringEnumMemberName("out_of_period")] OutOfPeriod,

    /// <summary>La classe n'a aucune séance dans l'emploi du temps EduPage en vigueur.</summary>
    [JsonStringEnumMemberName("no_sessions")] NoSessions,
}

/// <summary>Emploi du temps de la classe de l'utilisateur pour une semaine (lundi → samedi).</summary>
public sealed record MyTimetableResponse(
    MyTimetableStatus Status,
    TimetableGroupDto? Group,
    TimetableInfoDto? Timetable,
    TimetableWeekDto? Week,
    IReadOnlyList<TimetablePeriodDto> Periods,
    IReadOnlyList<TimetableDayDto> Days,
    bool SyncInProgress = false,
    bool AutoFetchStopped = false);

public sealed record TimetableGroupDto(Guid Id, string FullName);

/// <summary>
/// FirstWeek : Lundi de la première semaine valide.<br/>
/// LastWeek : Lundi de la dernière semaine valide (null : fin non publiée).
/// </summary>
public sealed record TimetableInfoDto(
    string Label, DateOnly? ValidFrom, DateOnly? ValidTo, DateTimeOffset SyncedAt, DateOnly FirstWeek, DateOnly? LastWeek);

/// <summary>
/// Monday : Lundi de la semaine affichée.<br/>
/// Today : Date du jour (fuseau de la faculté).
/// </summary>
public sealed record TimetableWeekDto(DateOnly Monday, WeekLetter Parity, DateOnly Today);

/// <summary>
/// Start : Heure de début « HH:mm ».
/// </summary>
public sealed record TimetablePeriodDto(int Number, string Start, string End);

/// <summary>
/// DayOfWeek : 1 = lundi … 6 = samedi.
/// </summary>
/// Closure : libellé du jour sans cours (« Vacances d'hiver »…) ; le jour n'a alors aucune séance.
public sealed record TimetableDayDto(DateOnly Date, int DayOfWeek, bool InPeriod, IReadOnlyList<TimetableSessionDto> Sessions, string? Closure = null);

/// <summary>
/// Kind : CR, TD, TP ou null.<br/>
/// Subgroup : Null : toute la classe ; sinon « Groupe 1 »…<br/>
/// SharedWithClasses : Nombre de classes qui suivent cette séance ensemble (cours commun si &gt; 1).
/// </summary>
public sealed record TimetableSessionDto(
    string Id,
    string Start,
    string End,
    int StartPeriod,
    int EndPeriod,
    string Subject,
    string? Kind,
    IReadOnlyList<string> Teachers,
    IReadOnlyList<string> Rooms,
    string? Subgroup,
    int SharedWithClasses,
    WeekPattern Weeks);

/// <summary>Emploi du temps importé, côté admin (avec les chiffres du garde-fou).</summary>
public sealed record TimetableVersionDto(
    Guid Id,
    string EdupageNumber,
    string Label,
    DateOnly? ValidFrom,
    DateOnly? ValidTo,
    DateTimeOffset FetchedAt,
    DateTimeOffset? AppliedAt,
    bool ForcedByAdmin,
    int SessionCount,
    int ClassCount,
    int? PreviousSessionCount,
    string? RejectionReason,
    DateOnly WeekAnchor,
    bool ParityInverted,
    WeekLetter CurrentWeekParity);

/// <summary>
/// Current : Version affichée aux étudiants.<br/>
/// Rejected : Dernier import bloqué par le garde-fou, s'il est plus récent que la version en vigueur.
/// </summary>
public sealed record TimetableAdminStatusResponse(TimetableVersionDto? Current, TimetableVersionDto? Rejected, TimetableAutoFetchDto AutoFetch);

/// <summary>
/// Récupération automatique quand aucun emploi du temps n'existe. State : Idle (rien à faire), Retrying
/// (échecs, nouveaux essais), Stopped (24 h d'échecs : en attente de la synchro nocturne ou admin).
/// Enabled : option EduPage:Sync:FetchWhenMissing. Syncing : essai en cours.
/// </summary>
public sealed record TimetableAutoFetchDto(
    bool Enabled,
    AutoFetchState State,
    bool Syncing,
    int ConsecutiveFailures,
    DateTimeOffset? FailingSince,
    DateTimeOffset? LastAttemptAt,
    DateTimeOffset? NextAttemptAt,
    DateTimeOffset? StoppedAt,
    string? LastError);

/// <summary>
/// Inverted : true : la semaine de référence devient la semaine B.
/// </summary>
public sealed record SetWeekParityRequest(bool Inverted);

/// <summary>Résultat de l'import de l'emploi du temps pendant la synchro.</summary>
public sealed record TimetableImportOutcome(bool Applied, bool Unchanged, int SessionCount, int? PreviousSessionCount, string? RejectionReason);
