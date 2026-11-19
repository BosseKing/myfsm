using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using FsmHub.Modules.Groups.Contracts;
using FsmHub.Modules.Timetable.Domain;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FsmHub.Modules.Timetable.Application;

/// <summary>
/// Emploi du temps par classe : import pendant la synchro EduPage (avec garde-fou), lecture de la semaine
/// d'une classe (avec cache), et réglages admin (alternance A/B, application forcée d'un import bloqué).
/// </summary>
internal sealed partial class ClassTimetableService(
    IClassTimetableStore store,
    IClassTimetableCache cache,
    IGroupLookup groups,
    ITimetableCatchUp catchUp,
    IOptions<EduPageOptions> options,
    TimeProvider clock,
    ILogger<ClassTimetableService> logger) : IClassTimetableImporter
{
    private static readonly JsonSerializerOptions HashJson = new() { WriteIndented = false };

    // ---------- Import (synchro nocturne ou manuelle) ----------

    public async Task<TimetableImportOutcome> ImportAsync(EduPageTimetableInfo source, EduPageTimetableData data, CancellationToken cancellationToken)
    {
        var built = ClassTimetableBuilder.Build(data, source.DateFrom);
        var hash = Hash(built);
        var now = clock.GetUtcNow();

        var current = await store.GetCurrentAsync(cancellationToken);
        if (current?.ContentHash == hash)
        {
            await store.TouchAsync(current.Id, now, cancellationToken);
            return new TimetableImportOutcome(true, true, current.SessionCount, current.PreviousSessionCount, null);
        }

        var rejected = await store.GetRejectedAsync(cancellationToken);
        if (rejected?.ContentHash == hash)
        {
            await store.TouchAsync(rejected.Id, now, cancellationToken);
            return new TimetableImportOutcome(false, true, rejected.SessionCount, rejected.PreviousSessionCount, rejected.RejectionReason);
        }

        var decision = TimetableImportGuard.Evaluate(built.Sessions.Count, current?.SessionCount);
        var replaced = await store.SaveAsync(
            new NewTimetableVersion(
                source,
                data.Year ?? source.Year,
                built,
                hash,
                decision.Accepted,
                decision.Reason,
                current?.SessionCount,
                WeekParity.FirstTeachingMonday(built.ValidFrom ?? source.DateFrom),
                // Une nouvelle synchro du même emploi du temps garde le réglage de l'admin.
                current is not null && current.EdupageNumber == source.Number && current.ParityInverted,
                now),
            cancellationToken);

        if (replaced is { } old)
        {
            await cache.InvalidateAsync(old);
        }

        if (decision.Accepted)
        {
            LogApplied(built.Sessions.Count, source.Number, current?.SessionCount);
        }
        else
        {
            LogRejected(built.Sessions.Count, current?.SessionCount, decision.Reason);
        }

        return new TimetableImportOutcome(decision.Accepted, false, built.Sessions.Count, current?.SessionCount, decision.Reason);
    }

    // ---------- Lecture : emploi du temps de ma classe ----------

    public async Task<MyTimetableResponse> GetMyTimetableAsync(bool isStudent, Guid? groupId, DateOnly? week, CancellationToken cancellationToken)
    {
        if (!isStudent)
        {
            return Empty(MyTimetableStatus.NotApplicable);
        }

        var group = groupId is { } id ? await groups.FindAsync(id, cancellationToken) : null;
        if (group is null)
        {
            return Empty(MyTimetableStatus.NoGroup);
        }

        var groupDto = new TimetableGroupDto(group.Id, group.FullName);
        var current = await store.GetCurrentAsync(cancellationToken);
        if (current is null)
        {
            // Jamais de « reviens demain » : la récupération sur EduPage part tout de suite.
            catchUp.Request();
            var auto = catchUp.Snapshot();
            return Empty(MyTimetableStatus.NotSynced) with
            {
                Group = groupDto,
                // Premier essai (pas encore d'échec) ou essai en cours : « récupération en cours… ».
                SyncInProgress = catchUp.Enabled && (catchUp.IsSyncing || (auto.State == AutoFetchState.Idle)),
                AutoFetchStopped = auto.State == AutoFetchState.Stopped,
            };
        }

        var today = Today();
        var monday = WeekParity.MondayOf(week ?? today);
        var weekDto = new TimetableWeekDto(monday, WeekParity.Of(monday, current.WeekAnchor, current.ParityInverted), today);
        var info = new TimetableInfoDto(
            current.Label,
            current.ValidFrom,
            current.ValidTo,
            current.FetchedAt,
            current.ValidFrom is { } from ? WeekParity.FirstTeachingMonday(from) : current.WeekAnchor,
            current.ValidTo is { } to ? WeekParity.MondayOf(to) : null);
        var periods = current.Periods.Select(p => new TimetablePeriodDto(p.Number, Time(p.Start), Time(p.End))).ToList();

        var dates = Enumerable.Range(0, 6).Select(monday.AddDays).ToList();
        bool InPeriod(DateOnly date) => (current.ValidFrom is null || date >= current.ValidFrom) && (current.ValidTo is null || date <= current.ValidTo);
        if (!dates.Any(InPeriod))
        {
            return new MyTimetableResponse(MyTimetableStatus.OutOfPeriod, groupDto, info, weekDto, periods, []);
        }

        var sessions = await GetClassSessionsAsync(current.Id, group.EdupageId, cancellationToken);
        if (sessions.Count == 0)
        {
            return new MyTimetableResponse(MyTimetableStatus.NoSessions, groupDto, info, weekDto, periods, []);
        }

        var closures = await store.GetClosuresAsync(dates[0], dates[^1], cancellationToken);
        var days = dates.Select((date, i) =>
        {
            var closure = closures.FirstOrDefault(c => c.Covers(date))?.Label;
            var inPeriod = InPeriod(date) && closure is null;
            var ofDay = inPeriod
                ? sessions.Where(s => s.Day == i + 1 && s.Weeks.Includes(weekDto.Parity))
                    .OrderBy(s => s.Start).ThenBy(s => s.Subject, StringComparer.Ordinal)
                    .Select(ToDto).ToList()
                : [];
            return new TimetableDayDto(date, i + 1, inPeriod, ofDay, closure);
        }).ToList();

        return new MyTimetableResponse(MyTimetableStatus.Available, groupDto, info, weekDto, periods, days);
    }

    private async Task<IReadOnlyList<ClassSessionView>> GetClassSessionsAsync(Guid versionId, string classId, CancellationToken cancellationToken)
    {
        var cached = await cache.GetAsync(versionId, classId);
        if (cached is not null)
        {
            return cached;
        }

        var sessions = await store.GetClassSessionsAsync(versionId, classId, cancellationToken);
        await cache.SetAsync(versionId, classId, sessions);
        return sessions;
    }

    // ---------- Admin ----------

    public async Task<TimetableAdminStatusResponse> GetAdminStatusAsync(CancellationToken cancellationToken)
    {
        var today = Today();
        var current = await store.GetCurrentAsync(cancellationToken);
        var rejected = await store.GetRejectedAsync(cancellationToken);
        var auto = catchUp.Snapshot();
        return new TimetableAdminStatusResponse(
            current is null ? null : ToDto(current, today),
            rejected is null ? null : ToDto(rejected, today),
            new TimetableAutoFetchDto(catchUp.Enabled, auto.State, catchUp.IsSyncing, auto.ConsecutiveFailures, auto.FailingSince,
                auto.LastAttemptAt, auto.NextAttemptAt, auto.StoppedAt, auto.LastError));
    }

    /// <returns>false s'il n'y a aucun emploi du temps en vigueur.</returns>
    public Task<bool> SetParityInvertedAsync(bool inverted, CancellationToken cancellationToken) =>
        store.SetParityInvertedAsync(inverted, cancellationToken);

    /// <returns>false si l'import bloqué est introuvable (déjà appliqué ou remplacé).</returns>
    public async Task<bool> ForceApplyAsync(Guid versionId, CancellationToken cancellationToken)
    {
        var replaced = await store.ApplyRejectedAsync(versionId, clock.GetUtcNow(), cancellationToken);
        if (replaced is null)
        {
            return false;
        }

        if (replaced.Value != Guid.Empty)
        {
            await cache.InvalidateAsync(replaced.Value);
        }

        LogForced(versionId);
        return true;
    }

    // ---------- Utilitaires ----------

    private DateOnly Today() =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), options.Value.Sync.ResolveTimeZone()).DateTime);

    private static MyTimetableResponse Empty(MyTimetableStatus status) => new(status, null, null, null, [], []);

    private static string Time(TimeOnly time) => time.ToString("HH:mm", CultureInfo.InvariantCulture);

    private static TimetableSessionDto ToDto(ClassSessionView s) =>
        new(s.Id, Time(s.Start), Time(s.End), s.StartPeriod, s.EndPeriod, s.Subject, s.Kind, s.Teachers, s.Rooms,
            s.Subgroup, s.SharedWithClasses, s.Weeks);

    private static TimetableVersionDto ToDto(TimetableVersionInfo v, DateOnly today) =>
        new(v.Id, v.EdupageNumber, v.Label, v.ValidFrom, v.ValidTo, v.FetchedAt, v.AppliedAt, v.ForcedByAdmin,
            v.SessionCount, v.ClassCount, v.PreviousSessionCount, v.RejectionReason, v.WeekAnchor, v.ParityInverted,
            WeekParity.Of(today, v.WeekAnchor, v.ParityInverted));

    internal static string Hash(BuiltTimetable timetable) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(timetable, HashJson)));

    [LoggerMessage(Level = LogLevel.Information, Message = "Emploi du temps {Number} appliqué : {Sessions} séances (avant : {Previous}).")]
    private partial void LogApplied(int sessions, string number, int? previous);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Emploi du temps bloqué par le garde-fou : {Sessions} séances (avant : {Previous}). {Reason}")]
    private partial void LogRejected(int sessions, int? previous, string? reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Import d'emploi du temps {VersionId} appliqué de force par un admin.")]
    private partial void LogForced(Guid versionId);
}
