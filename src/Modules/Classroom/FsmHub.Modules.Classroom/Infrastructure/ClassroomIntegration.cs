using FsmHub.Modules.Classroom.Application;
using FsmHub.Modules.Classroom.Domain;
using FsmHub.Modules.Groups.Contracts;
using FsmHub.Modules.Notifications.Contracts;
using FsmHub.SharedKernel.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Classroom.Infrastructure;

/// <summary>
/// Audiences des notifications, résolues au moment de l'envoi : étudiants inscrits d'un cours ; étudiants qui n'ont
/// encore rien rendu (rappel 24 h avant la date limite, ou avant la date d'une prolongation).
/// </summary>
internal sealed class CourseAudience(ClassroomDbContext db, ClassroomAccess access) : ICourseAudience
{
    public async Task<IReadOnlyList<Guid>> PageAsync(AudienceKind kind, Guid id, Guid? after, int take, CancellationToken cancellationToken = default)
    {
        var ids = kind switch
        {
            AudienceKind.CourseStudents => await StudentsAsync(id, cancellationToken),
            AudienceKind.AssignmentPending => await PendingAsync(id, cancellationToken),
            _ => [],
        };
        return ids.Order().Where(u => after is null || u.CompareTo(after.Value) > 0).Take(take).ToList();
    }

    private async Task<List<Guid>> StudentsAsync(Guid courseId, CancellationToken ct) =>
        await db.Courses.AnyAsync(c => c.Id == courseId && c.Status == CourseStatus.Actif, ct) ? await access.StudentIdsAsync(courseId, ct) : [];

    /// <summary>Id d'un devoir (rappel général, sans les étudiants prolongés) ou d'une prolongation (ses seuls bénéficiaires).</summary>
    private async Task<List<Guid>> PendingAsync(Guid id, CancellationToken ct)
    {
        var extension = await db.Extensions.AsNoTracking().FirstOrDefaultAsync(e => e.Id == id, ct);
        var assignmentId = extension?.AssignmentId ?? id;
        var a = await db.Assignments.AsNoTracking().FirstOrDefaultAsync(x => x.Id == assignmentId && !x.Deleted, ct);
        if (a is null || !await db.Courses.AnyAsync(c => c.Id == a.CourseId && c.Status == CourseStatus.Actif, ct))
        {
            return [];
        }

        var enrolled = (await access.StudentIdsAsync(a.CourseId, ct)).ToHashSet();
        var members = await db.GroupMembers.AsNoTracking().Where(m => m.AssignmentId == a.Id && m.Status == GroupMemberStatus.Membre).ToListAsync(ct);
        var submissions = await db.Submissions.AsNoTracking().Where(s => s.AssignmentId == a.Id && s.CurrentVersionId != null).ToListAsync(ct);
        var submitted = submissions.Where(s => s.UserId is not null).Select(s => s.UserId!.Value)
            .Concat(members.Where(m => submissions.Any(s => s.GroupId == m.GroupId)).Select(m => m.UserId))
            .ToHashSet();

        IEnumerable<Guid> candidates;
        if (extension is not null)
        {
            candidates = extension.UserId is { } u ? [u] : members.Where(m => m.GroupId == extension.GroupId).Select(m => m.UserId);
        }
        else
        {
            var extensions = await db.Extensions.AsNoTracking().Where(e => e.AssignmentId == a.Id).ToListAsync(ct);
            var extended = extensions.Where(e => e.UserId is not null).Select(e => e.UserId!.Value)
                .Concat(members.Where(m => extensions.Any(e => e.GroupId == m.GroupId)).Select(m => m.UserId))
                .ToHashSet();
            candidates = enrolled.Where(u => !extended.Contains(u));
        }

        return candidates.Where(u => enrolled.Contains(u) && !submitted.Contains(u)).Distinct().ToList();
    }
}

/// <summary>Contenu à l'origine d'une notification encore accessible (sinon « Contenu indisponible »).</summary>
internal sealed class ClassroomNotificationSources(ClassroomDbContext db, ClassroomAccess access) : INotificationSourceProvider
{
    public string Module => ClassroomNotifications.Module;

    public async Task<IReadOnlySet<string>> AccessibleAsync(Guid viewerId, IReadOnlyCollection<NotificationSource> sources, CancellationToken cancellationToken = default)
    {
        var caller = await access.CallerAsync(viewerId, string.Empty, cancellationToken);
        var result = new HashSet<string>();
        // Par lots : cours des publications et des devoirs, puis rôles de l'appelant dans tous ces cours.
        var ids = sources.Select(s => (s.Type, Id: Guid.TryParse(s.Id, out var g) ? g : Guid.Empty)).Where(x => x.Id != Guid.Empty).ToList();
        var postIds = ids.Where(x => x.Type == "Post").Select(x => x.Id).ToList();
        var assignmentIds = ids.Where(x => x.Type == "Assignment").Select(x => x.Id).ToList();
        var postCourses = postIds.Count == 0 ? [] : await db.Posts.AsNoTracking().Where(p => postIds.Contains(p.Id) && !p.Deleted)
            .ToDictionaryAsync(p => p.Id, p => p.CourseId, cancellationToken);
        var assignmentCourses = assignmentIds.Count == 0 ? [] : await db.Assignments.AsNoTracking().Where(a => assignmentIds.Contains(a.Id) && !a.Deleted)
            .ToDictionaryAsync(a => a.Id, a => a.CourseId, cancellationToken);
        Guid? CourseOf(string type, Guid id) => type switch
        {
            "Course" => id,
            "Post" => postCourses.TryGetValue(id, out var c) ? c : null,
            "Assignment" => assignmentCourses.TryGetValue(id, out var c) ? c : null,
            _ => null,
        };
        var roles = await access.RolesAsync(ids.Select(x => CourseOf(x.Type, x.Id)).OfType<Guid>().ToList(), caller, cancellationToken);
        foreach (var s in sources)
        {
            if (!Guid.TryParse(s.Id, out var id) || CourseOf(s.Type, id) is not { } courseId)
            {
                continue;
            }

            var role = roles[courseId];
            // Ancien inscrit : ses devoirs (rendus, notes) restent consultables ; le flux et les supports non.
            if (role.CanRead() || (role == CourseRole.Ancien && s.Type == "Assignment"))
            {
                result.Add(s.Id);
            }
        }

        return result;
    }
}

/// <summary>Classe recréée par EduPage sous un nouvel identifiant : les cours suivent la nouvelle classe.</summary>
internal sealed class ClassroomGroupHandler(ClassroomDbContext db) : IGroupMembershipHandler
{
    public Task<int> StartNewAcademicYearAsync(int previousYear, int newYear, CancellationToken cancellationToken = default) => Task.FromResult(0);

    public async Task<GroupMembershipOutcome> ApplyGroupChangesAsync(
        IReadOnlyList<GroupReplacement> replacements, IReadOnlyList<RemovedGroup> removedWithoutReplacement, CancellationToken cancellationToken = default)
    {
        foreach (var r in replacements)
        {
            var rows = await db.Classes.Where(c => c.GroupId == r.OldGroupId).ToListAsync(cancellationToken);
            foreach (var row in rows)
            {
                db.Classes.Remove(row);
                if (!await db.Classes.AnyAsync(c => c.CourseId == row.CourseId && c.GroupId == r.NewGroupId, cancellationToken))
                {
                    db.Classes.Add(new CourseClass { CourseId = row.CourseId, GroupId = r.NewGroupId });
                }
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        return new GroupMembershipOutcome(0, 0);
    }
}

/// <summary>Espace des fichiers des cours (supports, pièces jointes, rendus encore conservés).</summary>
internal sealed class ClassroomStorageUsage(ClassroomDbContext db) : IStorageUsage
{
    public string Area => "Cours (supports et rendus)";

    // Archives ZIP comprises tant qu'elles sont gardées (24 h).
    public async Task<long> BytesAsync(CancellationToken cancellationToken = default) =>
        (await db.Files.Where(f => !f.BlobDeleted).SumAsync(f => (long?)f.SizeBytes, cancellationToken) ?? 0)
        + (await db.Exports.Where(e => e.Status == FsmHub.Modules.Classroom.Domain.ExportStatus.Pret).SumAsync(e => (long?)e.SizeBytes, cancellationToken) ?? 0);
}
