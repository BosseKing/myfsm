using FsmHub.Modules.Classroom.Domain;
using FsmHub.Modules.Identity.Contracts;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Classroom.Application;

/// <summary>Rôle de l'appelant dans un cours.</summary>
internal enum CourseRole
{
    Aucun,

    /// <summary>Ancien inscrit : seulement ses rendus et ses notes publiées, en lecture seule.</summary>
    Ancien,

    Etudiant,
    CoEnseignant,
    Proprietaire,

    /// <summary>Administration : gestion du cours (archiver, désarchiver, participants), comme le propriétaire.</summary>
    Admin,
}

internal static class CourseRoles
{
    public static bool IsTeacher(this CourseRole role) => role is CourseRole.Proprietaire or CourseRole.CoEnseignant or CourseRole.Admin;

    public static bool CanRead(this CourseRole role) => role is CourseRole.Etudiant || role.IsTeacher();
}

/// <summary>
/// Inscription CALCULÉE, jamais copiée : un étudiant est inscrit s'il est vérifié et dans une classe du cours, ou si sa
/// demande par code a été acceptée, et s'il n'a pas été retiré. Un changement de classe agit donc tout seul ; les rendus
/// et les notes, rattachés à l'étudiant, sont conservés.
/// </summary>
internal sealed class ClassroomAccess(IClassroomDb db, IUserDirectory users)
{
    public async Task<Caller> CallerAsync(Guid userId, string role, CancellationToken ct)
    {
        var u = await users.FindAsync(userId, ct);
        return u is null
            ? new Caller(userId, role, false, null, "?")
            : new Caller(userId, u.Role, u.IsVerified && u.IsActive, u.GroupId, $"{u.FirstName} {u.LastName}");
    }

    public async Task<bool> IsPilotAsync(Guid userId, CancellationToken ct) => await db.PilotTeachers.AnyAsync(p => p.UserId == userId, ct);

    public async Task<CourseRole> RoleAsync(Guid courseId, Caller caller, CancellationToken ct)
    {
        if (caller.IsAdmin)
        {
            return CourseRole.Admin;
        }

        var teacher = await db.Teachers.AsNoTracking().FirstOrDefaultAsync(t => t.CourseId == courseId && t.UserId == caller.UserId, ct);
        if (teacher is not null)
        {
            return teacher.Role == TeacherRole.Proprietaire ? CourseRole.Proprietaire : CourseRole.CoEnseignant;
        }

        if (await IsEnrolledAsync(courseId, caller, ct))
        {
            return CourseRole.Etudiant;
        }

        return await IsFormerAsync(courseId, caller.UserId, ct) ? CourseRole.Ancien : CourseRole.Aucun;
    }

    /// <summary>Mêmes règles que RoleAsync pour plusieurs cours en quelques requêtes (notifications, commentaires).</summary>
    public async Task<Dictionary<Guid, CourseRole>> RolesAsync(IReadOnlyCollection<Guid> courseIds, Caller caller, CancellationToken ct)
    {
        var ids = courseIds.Distinct().ToList();
        if (caller.IsAdmin || ids.Count == 0)
        {
            return ids.ToDictionary(id => id, _ => CourseRole.Admin);
        }

        var teaching = await db.Teachers.AsNoTracking().Where(t => ids.Contains(t.CourseId) && t.UserId == caller.UserId)
            .ToDictionaryAsync(t => t.CourseId, t => t.Role, ct);
        var enrolled = (await EnrolledCourseIdsAsync(caller, ct)).ToHashSet();
        var former = ids.Any(id => !teaching.ContainsKey(id) && !enrolled.Contains(id))
            ? (await FormerCourseIdsAsync(caller.UserId, ct)).ToHashSet()
            : [];
        return ids.ToDictionary(id => id, id =>
            teaching.TryGetValue(id, out var role) ? (role == TeacherRole.Proprietaire ? CourseRole.Proprietaire : CourseRole.CoEnseignant)
            : enrolled.Contains(id) ? CourseRole.Etudiant
            : former.Contains(id) ? CourseRole.Ancien
            : CourseRole.Aucun);
    }

    public async Task<bool> IsEnrolledAsync(Guid courseId, Caller caller, CancellationToken ct)
    {
        if (!caller.IsStudent || !caller.IsVerified)
        {
            return false;
        }

        var member = await db.Members.AsNoTracking().FirstOrDefaultAsync(m => m.CourseId == courseId && m.UserId == caller.UserId, ct);
        if (member?.Status == MemberStatus.Retire)
        {
            return false;
        }

        if (member?.Status == MemberStatus.Accepte)
        {
            return true;
        }

        return caller.GroupId is { } group && await db.Classes.AnyAsync(c => c.CourseId == courseId && c.GroupId == group, ct);
    }

    /// <summary>A rendu, fait partie d'un groupe ou a une note dans ce cours.</summary>
    public async Task<bool> IsFormerAsync(Guid courseId, Guid userId, CancellationToken ct)
    {
        var assignments = db.Assignments.Where(a => a.CourseId == courseId).Select(a => a.Id);
        return await db.Grades.AnyAsync(g => g.UserId == userId && assignments.Contains(g.AssignmentId), ct)
            || await db.Submissions.AnyAsync(s => s.UserId == userId && assignments.Contains(s.AssignmentId), ct)
            || await db.GroupMembers.AnyAsync(m => m.UserId == userId && m.Status == GroupMemberStatus.Membre && assignments.Contains(m.AssignmentId), ct);
    }

    /// <summary>Cours où l'étudiant est inscrit (classe ou code accepté, sans retrait).</summary>
    public async Task<List<Guid>> EnrolledCourseIdsAsync(Caller caller, CancellationToken ct)
    {
        if (!caller.IsStudent || !caller.IsVerified)
        {
            return [];
        }

        var byClass = caller.GroupId is { } g
            ? await db.Classes.Where(c => c.GroupId == g).Select(c => c.CourseId).ToListAsync(ct)
            : [];
        var members = await db.Members.AsNoTracking().Where(m => m.UserId == caller.UserId).ToListAsync(ct);
        var removed = members.Where(m => m.Status == MemberStatus.Retire).Select(m => m.CourseId).ToHashSet();
        return byClass.Where(id => !removed.Contains(id))
            .Concat(members.Where(m => m.Status == MemberStatus.Accepte).Select(m => m.CourseId))
            .Distinct().ToList();
    }

    /// <summary>Cours où l'étudiant a laissé des rendus, un groupe ou des notes.</summary>
    public async Task<List<Guid>> FormerCourseIdsAsync(Guid userId, CancellationToken ct)
    {
        var assignmentIds = db.Grades.Where(g => g.UserId == userId).Select(g => g.AssignmentId)
            .Union(db.Submissions.Where(s => s.UserId == userId).Select(s => s.AssignmentId))
            .Union(db.GroupMembers.Where(m => m.UserId == userId && m.Status == GroupMemberStatus.Membre).Select(m => m.AssignmentId));
        return await db.Assignments.Where(a => assignmentIds.Contains(a.Id)).Select(a => a.CourseId).Distinct().ToListAsync(ct);
    }

    /// <summary>Tous les étudiants inscrits (vérifiés et actifs), par identifiant croissant.</summary>
    public async Task<List<Guid>> StudentIdsAsync(Guid courseId, CancellationToken ct)
    {
        var classIds = await db.Classes.Where(c => c.CourseId == courseId).Select(c => c.GroupId).ToListAsync(ct);
        var ids = new List<Guid>();
        if (classIds.Count > 0)
        {
            Guid? after = null;
            while (true)
            {
                var page = await users.PageMemberIdsAsync(classIds, includeTeachers: false, after, 1000, ct);
                ids.AddRange(page);
                if (page.Count < 1000)
                {
                    break;
                }

                after = page[^1];
            }
        }

        var members = await db.Members.AsNoTracking().Where(m => m.CourseId == courseId).ToListAsync(ct);
        var removed = members.Where(m => m.Status == MemberStatus.Retire).Select(m => m.UserId).ToHashSet();
        var accepted = members.Where(m => m.Status == MemberStatus.Accepte).Select(m => m.UserId).ToList();
        if (accepted.Count > 0)
        {
            var found = await users.FindManyAsync(accepted, ct);
            ids.AddRange(accepted.Where(id => found.TryGetValue(id, out var u) && u.IsActive && u.IsVerified));
        }

        return ids.Where(id => !removed.Contains(id)).Distinct().Order().ToList();
    }

    public async Task<bool> IsStudentOfAsync(Guid courseId, Guid userId, CancellationToken ct)
    {
        var u = await users.FindAsync(userId, ct);
        return u is not null && await IsEnrolledAsync(courseId, new Caller(u.Id, u.Role, u.IsVerified && u.IsActive, u.GroupId, string.Empty), ct);
    }
}
