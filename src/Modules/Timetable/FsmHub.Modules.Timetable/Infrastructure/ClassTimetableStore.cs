using FsmHub.Modules.Timetable.Application;
using FsmHub.Modules.Timetable.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace FsmHub.Modules.Timetable.Infrastructure;

/// <summary>
/// Versions d'emploi du temps en base : une en vigueur, une archivée, au plus un import bloqué.
/// La version en vigueur (métadonnées et créneaux) est gardée une minute en mémoire.
/// </summary>
internal sealed class ClassTimetableStore(TimetableDbContext db, IMemoryCache memory) : IClassTimetableStore
{
    private const string CurrentKey = "timetable:current-version";

    public async Task<TimetableVersionInfo?> GetCurrentAsync(CancellationToken cancellationToken) =>
        await memory.GetOrCreateAsync(CurrentKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(1);
            return await FindAsync(TimetableVersionStatus.Current, cancellationToken);
        });

    public Task<TimetableVersionInfo?> GetRejectedAsync(CancellationToken cancellationToken) =>
        FindAsync(TimetableVersionStatus.Rejected, cancellationToken);

    private async Task<TimetableVersionInfo?> FindAsync(TimetableVersionStatus status, CancellationToken cancellationToken)
    {
        var record = await db.Versions.AsNoTracking().Include(v => v.Periods)
            .Where(v => v.Status == status)
            .OrderByDescending(v => v.FetchedAt)
            .FirstOrDefaultAsync(cancellationToken);
        return record is null ? null : ToInfo(record);
    }

    public async Task<Guid?> SaveAsync(NewTimetableVersion version, CancellationToken cancellationToken)
    {
        var versionId = Guid.CreateVersion7(version.FetchedAt);
        var built = version.Timetable;

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // Un seul import bloqué à la fois : le nouveau (bloqué ou appliqué) remplace le précédent.
        await db.Versions.Where(v => v.Status == TimetableVersionStatus.Rejected).ExecuteDeleteAsync(cancellationToken);

        Guid? replaced = null;
        if (version.Accepted)
        {
            replaced = await ArchiveCurrentAsync(cancellationToken);
        }

        db.Versions.Add(new TimetableVersionRecord
        {
            Id = versionId,
            EdupageNumber = version.Source.Number,
            Label = version.Source.Text,
            EdupageYear = version.EdupageYear,
            ValidFrom = built.ValidFrom,
            ValidTo = built.ValidTo,
            WeekAnchor = version.WeekAnchor,
            ParityInverted = version.ParityInverted,
            Status = version.Accepted ? TimetableVersionStatus.Current : TimetableVersionStatus.Rejected,
            FetchedAt = version.FetchedAt,
            AppliedAt = version.Accepted ? version.FetchedAt : null,
            SessionCount = built.Sessions.Count,
            ClassCount = built.Sessions.SelectMany(s => s.Classes).Select(c => c.ClassEdupageId).Distinct().Count(),
            PreviousSessionCount = version.PreviousSessionCount,
            RejectionReason = version.RejectionReason,
            ContentHash = version.ContentHash,
            Periods = built.Periods.Select(p => new TimetablePeriodRecord { VersionId = versionId, Number = p.Number, StartTime = p.Start, EndTime = p.End }).ToList(),
        });

        foreach (var session in built.Sessions)
        {
            var sessionId = Guid.CreateVersion7(version.FetchedAt);
            db.Sessions.Add(new TimetableSessionRecord
            {
                Id = sessionId,
                VersionId = versionId,
                EdupageCardId = session.EdupageCardId,
                EdupageLessonId = session.EdupageLessonId,
                Day = session.Day,
                StartPeriod = session.StartPeriod,
                EndPeriod = session.EndPeriod,
                StartTime = session.Start,
                EndTime = session.End,
                Weeks = session.Weeks,
                Subject = session.Subject,
                Kind = session.Kind,
                Teachers = [.. session.Teachers],
                Rooms = [.. session.Rooms],
                Classes = session.Classes.Select(c => new TimetableSessionClassRecord
                {
                    SessionId = sessionId,
                    VersionId = versionId,
                    ClassEdupageId = c.ClassEdupageId,
                    Subgroup = c.Subgroup,
                }).ToList(),
            });
        }

        await db.SaveChangesAsync(cancellationToken);
        await PruneArchivesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        db.ChangeTracker.Clear();

        memory.Remove(CurrentKey);
        return replaced;
    }

    public async Task TouchAsync(Guid versionId, DateTimeOffset fetchedAt, CancellationToken cancellationToken)
    {
        await db.Versions.Where(v => v.Id == versionId)
            .ExecuteUpdateAsync(u => u.SetProperty(v => v.FetchedAt, fetchedAt), cancellationToken);
        memory.Remove(CurrentKey);
    }

    public async Task<Guid?> ApplyRejectedAsync(Guid versionId, DateTimeOffset appliedAt, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var exists = await db.Versions.AnyAsync(v => v.Id == versionId && v.Status == TimetableVersionStatus.Rejected, cancellationToken);
        if (!exists)
        {
            return null;
        }

        var replaced = await ArchiveCurrentAsync(cancellationToken);
        await db.Versions.Where(v => v.Id == versionId).ExecuteUpdateAsync(u => u
            .SetProperty(v => v.Status, TimetableVersionStatus.Current)
            .SetProperty(v => v.AppliedAt, appliedAt)
            .SetProperty(v => v.ForcedByAdmin, true), cancellationToken);
        await PruneArchivesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        memory.Remove(CurrentKey);
        return replaced ?? Guid.Empty;
    }

    public async Task<bool> SetParityInvertedAsync(bool inverted, CancellationToken cancellationToken)
    {
        var updated = await db.Versions.Where(v => v.Status == TimetableVersionStatus.Current)
            .ExecuteUpdateAsync(u => u.SetProperty(v => v.ParityInverted, inverted), cancellationToken);
        memory.Remove(CurrentKey);
        return updated > 0;
    }

    public async Task<IReadOnlyList<Closure>> GetClosuresAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken) =>
        (await db.Closures.AsNoTracking().Where(c => c.StartDate <= to && c.EndDate >= from).ToListAsync(cancellationToken))
            .Select(c => new Closure(c.Id, c.Label, c.StartDate, c.EndDate)).ToList();

    public async Task<IReadOnlyList<ClassSessionView>> GetClassSessionsAsync(Guid versionId, string classEdupageId, CancellationToken cancellationToken) =>
        await db.SessionClasses.AsNoTracking()
            .Where(c => c.VersionId == versionId && c.ClassEdupageId == classEdupageId)
            .OrderBy(c => c.Session.Day).ThenBy(c => c.Session.StartTime)
            .Select(c => new ClassSessionView(
                c.Session.Id.ToString(),
                c.Session.Day,
                c.Session.StartPeriod,
                c.Session.EndPeriod,
                c.Session.StartTime,
                c.Session.EndTime,
                c.Session.Weeks,
                c.Session.Subject,
                c.Session.Kind,
                c.Session.Teachers,
                c.Session.Rooms,
                c.Subgroup,
                c.Session.Classes.Count))
            .ToListAsync(cancellationToken);

    /// <summary>La version en vigueur devient l'archive. Retourne son identifiant (null s'il n'y en avait pas).</summary>
    private async Task<Guid?> ArchiveCurrentAsync(CancellationToken cancellationToken)
    {
        var currentId = await db.Versions.Where(v => v.Status == TimetableVersionStatus.Current)
            .Select(v => (Guid?)v.Id).FirstOrDefaultAsync(cancellationToken);
        if (currentId is not null)
        {
            await db.Versions.Where(v => v.Id == currentId)
                .ExecuteUpdateAsync(u => u.SetProperty(v => v.Status, TimetableVersionStatus.Archived), cancellationToken);
        }

        return currentId;
    }

    /// <summary>Ne garde qu'une archive (la plus récente) ; les séances suivent par suppression en cascade.</summary>
    private async Task PruneArchivesAsync(CancellationToken cancellationToken)
    {
        var obsolete = await db.Versions.Where(v => v.Status == TimetableVersionStatus.Archived)
            .OrderByDescending(v => v.AppliedAt).Skip(1).Select(v => v.Id).ToListAsync(cancellationToken);
        if (obsolete.Count > 0)
        {
            await db.Versions.Where(v => obsolete.Contains(v.Id)).ExecuteDeleteAsync(cancellationToken);
        }
    }

    private static TimetableVersionInfo ToInfo(TimetableVersionRecord v) =>
        new(v.Id, v.EdupageNumber, v.Label, v.ValidFrom, v.ValidTo, v.WeekAnchor, v.ParityInverted, v.FetchedAt, v.AppliedAt,
            v.ForcedByAdmin, v.SessionCount, v.ClassCount, v.PreviousSessionCount, v.RejectionReason, v.ContentHash,
            v.Periods.OrderBy(p => p.Number).Select(p => new TimetablePeriod(p.Number, p.StartTime, p.EndTime)).ToList());
}
