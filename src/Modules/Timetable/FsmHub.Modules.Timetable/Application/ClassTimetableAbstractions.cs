using FsmHub.Modules.Timetable.Domain;

namespace FsmHub.Modules.Timetable.Application;

/// <summary>Version d'emploi du temps enregistrée (en vigueur, ou bloquée par le garde-fou).</summary>
internal sealed record TimetableVersionInfo(
    Guid Id,
    string EdupageNumber,
    string Label,
    DateOnly? ValidFrom,
    DateOnly? ValidTo,
    DateOnly WeekAnchor,
    bool ParityInverted,
    DateTimeOffset FetchedAt,
    DateTimeOffset? AppliedAt,
    bool ForcedByAdmin,
    int SessionCount,
    int ClassCount,
    int? PreviousSessionCount,
    string? RejectionReason,
    string ContentHash,
    IReadOnlyList<TimetablePeriod> Periods);

/// <summary>Nouvel import à enregistrer : appliqué tout de suite si <paramref name="Accepted"/>, sinon bloqué.</summary>
internal sealed record NewTimetableVersion(
    EduPageTimetableInfo Source,
    int? EdupageYear,
    BuiltTimetable Timetable,
    string ContentHash,
    bool Accepted,
    string? RejectionReason,
    int? PreviousSessionCount,
    DateOnly WeekAnchor,
    bool ParityInverted,
    DateTimeOffset FetchedAt);

/// <summary>Séance vue depuis une classe : sous-groupe de cette classe et nombre de classes qui la partagent.</summary>
internal sealed record ClassSessionView(
    string Id,
    int Day,
    int StartPeriod,
    int EndPeriod,
    TimeOnly Start,
    TimeOnly End,
    WeekPattern Weeks,
    string Subject,
    string? Kind,
    IReadOnlyList<string> Teachers,
    IReadOnlyList<string> Rooms,
    string? Subgroup,
    int SharedWithClasses);

/// <summary>Import de l'emploi du temps pendant la synchro EduPage (mêmes données, aucune requête en plus).</summary>
internal interface IClassTimetableImporter
{
    Task<TimetableImportOutcome> ImportAsync(EduPageTimetableInfo source, EduPageTimetableData data, CancellationToken cancellationToken);
}

/// <summary>Récupération immédiate de l'emploi du temps quand il n'y en a encore aucun.</summary>
internal interface ITimetableCatchUp
{
    /// <summary>Option EduPage:Sync:FetchWhenMissing.</summary>
    bool Enabled { get; }

    /// <summary>Un essai de récupération est en cours.</summary>
    bool IsSyncing { get; }

    AutoFetchSnapshot Snapshot();

    /// <summary>
    /// Visite d'un étudiant sans emploi du temps en base : essai immédiat, sauf si un essai a eu lieu il y a
    /// moins de 5 minutes ou si les essais automatiques sont arrêtés (24 h d'échecs). Ne bloque pas.
    /// </summary>
    void Request();
}

internal interface IClassTimetableStore
{
    Task<TimetableVersionInfo?> GetCurrentAsync(CancellationToken cancellationToken);

    /// <summary>Dernier import bloqué par le garde-fou (supprimé dès qu'une version est appliquée).</summary>
    Task<TimetableVersionInfo?> GetRejectedAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Enregistre l'import. Accepté : devient la version en vigueur, l'ancienne est archivée, les imports bloqués
    /// sont supprimés. Bloqué : remplace l'éventuel import bloqué précédent. Retourne l'identifiant de l'ancienne
    /// version en vigueur si elle a été remplacée.
    /// </summary>
    Task<Guid?> SaveAsync(NewTimetableVersion version, CancellationToken cancellationToken);

    /// <summary>Synchro identique à une version existante : seule la date de récupération change.</summary>
    Task TouchAsync(Guid versionId, DateTimeOffset fetchedAt, CancellationToken cancellationToken);

    /// <summary>Force l'application d'un import bloqué. Null si introuvable ; sinon l'ancienne version en vigueur (ou Guid.Empty).</summary>
    Task<Guid?> ApplyRejectedAsync(Guid versionId, DateTimeOffset appliedAt, CancellationToken cancellationToken);

    Task<bool> SetParityInvertedAsync(bool inverted, CancellationToken cancellationToken);

    Task<IReadOnlyList<ClassSessionView>> GetClassSessionsAsync(Guid versionId, string classEdupageId, CancellationToken cancellationToken);

    /// <summary>Jours sans cours (saisis par l'admin) qui touchent la période donnée.</summary>
    Task<IReadOnlyList<Closure>> GetClosuresAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken);
}

/// <summary>Cache (Redis) des séances d'une classe pour une version ; en panne, l'appli lit directement la base.</summary>
internal interface IClassTimetableCache
{
    Task<IReadOnlyList<ClassSessionView>?> GetAsync(Guid versionId, string classEdupageId);

    Task SetAsync(Guid versionId, string classEdupageId, IReadOnlyList<ClassSessionView> sessions);

    /// <summary>Supprime toutes les entrées d'une version (appelé quand elle est remplacée).</summary>
    Task InvalidateAsync(Guid versionId);
}
