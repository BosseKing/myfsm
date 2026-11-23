using System.Globalization;
using FsmHub.Modules.Classroom.Domain;
using FsmHub.Modules.Groups.Contracts;
using FsmHub.Modules.Identity.Contracts;
using FsmHub.Modules.Notifications.Contracts;
using FsmHub.SharedKernel.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FsmHub.Modules.Classroom.Application;

/// <summary>État d'un étudiant pour un devoir (calculé, jamais stocké).</summary>
internal sealed record StudentState(SubmissionStatus Status, DateTimeOffset EffectiveDue, Submission? Submission, Guid? GroupId, DateTimeOffset? LastSubmittedAt);

/// <summary>
/// Devoirs : énoncé, date limite (heure de Tunis), rendus horodatés par le serveur avec historique et accusé de
/// réception, groupes, prolongations, notes (brouillon puis publiées), export CSV et archive ZIP.
/// Confidentialité : un étudiant ne voit que son rendu et sa note ; jamais de classement.
/// </summary>
internal sealed partial class AssignmentService(
    IClassroomDb db,
    ClassroomAccess access,
    IUserDirectory users,
    IGroupLookup groups,
    INotifier notifier,
    TimeProvider clock,
    ILogger<AssignmentService> logger)
{
    private static readonly StringComparer Collator = StringComparer.Create(CultureInfo.GetCultureInfo("fr-FR"), true);

    // ======================= Liste et détail =======================

    public async Task<IReadOnlyList<AssignmentSummary>> ListAsync(Caller caller, Guid courseId, CancellationToken ct)
    {
        var course = await db.Courses.AsNoTracking().FirstOrDefaultAsync(c => c.Id == courseId, ct) ?? throw ClassroomException.NotFound("Cours introuvable.");
        var role = await access.RoleAsync(courseId, caller, ct);
        if (role == CourseRole.Aucun)
        {
            throw ClassroomException.NotFound("Cours introuvable.");
        }

        var list = await db.Assignments.AsNoTracking().Where(a => a.CourseId == courseId && !a.Deleted).OrderByDescending(a => a.DueAt).ToListAsync(ct);
        if (role.IsTeacher())
        {
            var result = new List<AssignmentSummary>();
            foreach (var a in list)
            {
                result.Add(await TeacherSummaryAsync(course, a, ct));
            }

            return result;
        }

        var states = await StudentStatesAsync(caller.UserId, list, ct);
        if (role == CourseRole.Ancien)
        {
            var mine = await MyTracesAsync(caller.UserId, list.Select(a => a.Id).ToList(), ct);
            list = list.Where(a => mine.Contains(a.Id)).ToList();
        }

        return list.Select(a => StudentSummary(course, a, states[a.Id])).ToList();
    }

    public async Task<AssignmentDetail> GetAsync(Caller caller, Guid id, CancellationToken ct)
    {
        var (course, a, role) = await LoadAsync(caller, id, ct);
        return await DetailAsync(caller, course, a, role, ct);
    }

    private async Task<AssignmentDetail> DetailAsync(Caller caller, Course course, Assignment a, CourseRole role, CancellationToken ct)
    {
        var summary = role.IsTeacher()
            ? await TeacherSummaryAsync(course, a, ct)
            : StudentSummary(course, a, (await StudentStatesAsync(caller.UserId, [a], ct))[a.Id]);
        var attachmentIds = await db.Attachments.Where(x => x.AssignmentId == a.Id).OrderBy(x => x.Position).Select(x => x.FileId).ToListAsync(ct);
        var files = await db.Files.AsNoTracking().Where(f => attachmentIds.Contains(f.Id)).ToDictionaryAsync(f => f.Id, ct);
        return new AssignmentDetail(summary, a.Statement, attachmentIds.Where(files.ContainsKey).Select(f => CourseFiles.ToDto(files[f])).ToList(),
            a.Formation, a.GroupMin, a.GroupMax, a.GroupsLockAt, a.ShowAverage, role.IsTeacher(), role.IsTeacher() && course.Status == CourseStatus.Actif);
    }

    private static AssignmentSummary StudentSummary(Course c, Assignment a, StudentState s) =>
        new(a.Id, c.Id, c.Title, a.Title, a.DueAt, s.EffectiveDue, a.MaxPoints, a.Mode, a.LatePolicy, s.Status, null, null, null);

    private async Task<AssignmentSummary> TeacherSummaryAsync(Course c, Assignment a, CancellationToken ct)
    {
        var rows = await RowsAsync(c, a, ct);
        return new AssignmentSummary(a.Id, c.Id, c.Title, a.Title, a.DueAt, a.DueAt, a.MaxPoints, a.Mode, a.LatePolicy, null,
            rows.Count(r => r.LastSubmittedAt is not null), rows.Count(r => !r.LeftCourse), rows.Count(r => r.LastSubmittedAt is not null && r.Grades.Any(g => g.Status is null)));
    }

    // ======================= Création, modification =======================

    public async Task<AssignmentDetail> CreateAsync(Caller caller, Guid courseId, AssignmentRequest request, CancellationToken ct)
    {
        var course = await db.Courses.FirstOrDefaultAsync(c => c.Id == courseId, ct) ?? throw ClassroomException.NotFound("Cours introuvable.");
        var role = await RequireTeacherAsync(caller, course, ct);
        var now = clock.GetUtcNow();
        var a = new Assignment { Id = Guid.CreateVersion7(now), CourseId = courseId, CreatedBy = caller.UserId, CreatedAt = now };
        await ApplyAsync(a, request, hasSubmissions: false, ct);
        db.Assignments.Add(a);
        await db.SaveChangesAsync(ct);
        await ClassroomNotifications.AssignmentCreatedAsync(notifier, course, a, caller.UserId, now, ct);
        LogCreated(a.Id, courseId, caller.UserId);
        return await DetailAsync(caller, course, a, role, ct);
    }

    /// <summary>Date limite modifiée : les statuts sont recalculés (ils ne sont jamais stockés) et le rappel est décalé.</summary>
    public async Task<AssignmentDetail> UpdateAsync(Caller caller, Guid id, AssignmentRequest request, CancellationToken ct)
    {
        var (course, a, role) = await LoadAsync(caller, id, ct);
        await RequireTeacherAsync(caller, course, ct);
        var hasSubmissions = await db.Submissions.AnyAsync(s => s.AssignmentId == id, ct);
        await ApplyAsync(a, request, hasSubmissions, ct);
        await db.SaveChangesAsync(ct);
        await ClassroomNotifications.ScheduleReminderAsync(notifier, course, a, clock.GetUtcNow(), ct);
        return await DetailAsync(caller, course, a, role, ct);
    }

    /// <summary>Supprimer un devoir qui a des rendus est interdit : les rendus sont des preuves.</summary>
    public async Task DeleteAsync(Caller caller, Guid id, CancellationToken ct)
    {
        var (course, a, _) = await LoadAsync(caller, id, ct);
        await RequireTeacherAsync(caller, course, ct);
        if (await db.Submissions.AnyAsync(s => s.AssignmentId == id, ct) || await db.Grades.AnyAsync(g => g.AssignmentId == id, ct))
        {
            throw new ClassroomException(409, "has_submissions", "Ce devoir a déjà des rendus ou des notes : il ne peut pas être supprimé.");
        }

        a.Deleted = true;
        a.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        var extensionIds = await db.Extensions.Where(e => e.AssignmentId == id).Select(e => e.Id).ToListAsync(ct);
        await ClassroomNotifications.CancelRemindersAsync(notifier, a, extensionIds, ct);
    }

    private async Task ApplyAsync(Assignment a, AssignmentRequest r, bool hasSubmissions, CancellationToken ct)
    {
        var title = r.Title?.Trim() ?? string.Empty;
        if (title.Length is < 3 or > ClassroomRules.TitleMax)
        {
            throw new ClassroomException(400, "invalid_title", $"Le titre doit faire entre 3 et {ClassroomRules.TitleMax} caractères.");
        }

        var statement = r.Statement?.Trim() ?? string.Empty;
        if (statement.Length > ClassroomRules.StatementMax)
        {
            throw new ClassroomException(400, "statement_too_long", $"L'énoncé fait {ClassroomRules.StatementMax} caractères au plus.");
        }

        var due = ClassroomRules.ParseTunis(r.Due) ?? throw new ClassroomException(400, "invalid_due", "Date limite invalide.");
        if (r.MaxPoints is <= 0 or > 1000 || decimal.Round(r.MaxPoints, 2) != r.MaxPoints)
        {
            throw new ClassroomException(400, "invalid_max_points", "Le barème doit être un nombre de points positif (1 000 au plus).");
        }

        if (hasSubmissions && r.Mode != a.Mode)
        {
            throw new ClassroomException(409, "mode_locked", "Des rendus existent : le mode (individuel ou en groupe) ne peut plus changer.");
        }

        a.Mode = r.Mode;
        if (r.Mode == SubmissionMode.Groupe)
        {
            var min = r.GroupMin ?? 2;
            var max = r.GroupMax ?? 3;
            if (min < 2 || max < min || max > 6)
            {
                throw new ClassroomException(400, "invalid_group_size", "Taille des groupes : de 2 à 6 étudiants (minimum ≤ maximum).");
            }

            a.GroupMin = min;
            a.GroupMax = max;
            a.Formation = r.Formation ?? GroupFormation.Enseignant;
            var lockAt = a.Formation == GroupFormation.Etudiants
                ? ClassroomRules.ParseTunis(r.GroupsLock) ?? throw new ClassroomException(400, "invalid_groups_lock", "Indique la date de verrouillage des groupes.")
                : (DateTimeOffset?)null;
            if (lockAt > due)
            {
                throw new ClassroomException(400, "invalid_groups_lock", "Les groupes doivent être verrouillés avant la date limite.");
            }

            if (lockAt != a.GroupsLockAt)
            {
                a.GroupsLockNotified = false;
            }

            a.GroupsLockAt = lockAt;
        }
        else
        {
            a.GroupMin = 1;
            a.GroupMax = 1;
            a.Formation = GroupFormation.Enseignant;
            a.GroupsLockAt = null;
        }

        a.Title = title;
        a.Statement = statement;
        a.DueAt = due;
        a.MaxPoints = r.MaxPoints;
        a.LatePolicy = r.LatePolicy;
        a.ShowAverage = r.ShowAverage;
        a.UpdatedAt = clock.GetUtcNow();

        var wanted = (r.AttachmentIds ?? []).Distinct().ToList();
        var current = await db.Attachments.Where(x => x.AssignmentId == a.Id).ToListAsync(ct);
        var files = await db.Files.Where(f => wanted.Contains(f.Id) && f.CourseId == a.CourseId && f.Purpose == FilePurpose.PieceJointe && !f.BlobDeleted).ToListAsync(ct);
        if (files.Count != wanted.Count || files.Any(f => f.Attached && current.All(x => x.FileId != f.Id)))
        {
            throw new ClassroomException(400, "invalid_attachments", "Une pièce jointe n'est plus disponible : renvoie-la.");
        }

        foreach (var removed in current.Where(x => !wanted.Contains(x.FileId)))
        {
            db.Attachments.Remove(removed);
            var file = await db.Files.FirstAsync(f => f.Id == removed.FileId, ct);
            file.Attached = false;
            file.CreatedAt = clock.GetUtcNow();
        }

        for (var i = 0; i < wanted.Count; i++)
        {
            var existing = current.FirstOrDefault(x => x.FileId == wanted[i]);
            if (existing is null)
            {
                db.Attachments.Add(new AssignmentAttachment { AssignmentId = a.Id, FileId = wanted[i], Position = i });
            }
            else
            {
                existing.Position = i;
            }

            files.First(f => f.Id == wanted[i]).Attached = true;
        }
    }

    // ======================= Statut de l'étudiant =======================

    /// <summary>Statut de l'étudiant pour chaque devoir : groupe, rendu, prolongation, note publiée.</summary>
    public async Task<Dictionary<Guid, StudentState>> StudentStatesAsync(Guid userId, IReadOnlyList<Assignment> list, CancellationToken ct)
    {
        var ids = list.Select(a => a.Id).ToList();
        var myGroups = await db.GroupMembers.AsNoTracking()
            .Where(m => m.UserId == userId && m.Status == GroupMemberStatus.Membre && ids.Contains(m.AssignmentId))
            .ToDictionaryAsync(m => m.AssignmentId, m => m.GroupId, ct);
        var groupIds = myGroups.Values.ToList();
        var submissions = await db.Submissions.AsNoTracking()
            .Where(s => ids.Contains(s.AssignmentId) && (s.UserId == userId || (s.GroupId != null && groupIds.Contains(s.GroupId.Value))))
            .ToListAsync(ct);
        var versionIds = submissions.Where(s => s.CurrentVersionId is not null).Select(s => s.CurrentVersionId!.Value).ToList();
        var lastAt = await db.Versions.AsNoTracking().Where(v => versionIds.Contains(v.Id)).ToDictionaryAsync(v => v.SubmissionId, v => v.SubmittedAt, ct);
        var extensions = await db.Extensions.AsNoTracking()
            .Where(e => ids.Contains(e.AssignmentId) && (e.UserId == userId || (e.GroupId != null && groupIds.Contains(e.GroupId.Value))))
            .ToListAsync(ct);
        var published = await db.Grades.AsNoTracking()
            .Where(g => g.UserId == userId && ids.Contains(g.AssignmentId) && g.Status == GradeStatus.Publiee)
            .Select(g => g.AssignmentId).ToListAsync(ct);
        var now = clock.GetUtcNow();
        return list.ToDictionary(a => a.Id, a =>
        {
            var group = myGroups.TryGetValue(a.Id, out var g) ? g : (Guid?)null;
            // Le rendu du groupe d'abord ; sinon un rendu individuel (étudiant sans groupe après le verrouillage).
            var submission = submissions.FirstOrDefault(s => s.AssignmentId == a.Id && group is not null && s.GroupId == group)
                ?? submissions.FirstOrDefault(s => s.AssignmentId == a.Id && s.UserId == userId);
            var due = EffectiveDue(a, extensions.Where(e => e.AssignmentId == a.Id && (e.UserId == userId || (group is not null && e.GroupId == group))));
            DateTimeOffset? last = submission is not null && lastAt.TryGetValue(submission.Id, out var at) ? at : null;
            return new StudentState(ClassroomRules.StatusOf(now, due, last, published.Contains(a.Id)), due, submission, group, last);
        });
    }

    private static DateTimeOffset EffectiveDue(Assignment a, IEnumerable<Extension> extensions)
    {
        var due = a.DueAt;
        foreach (var e in extensions)
        {
            if (e.DueAt > due)
            {
                due = e.DueAt;
            }
        }

        return due;
    }

    /// <summary>Devoirs où l'étudiant a laissé une trace (rendu, groupe, note) : lisibles dans un ancien cours.</summary>
    private async Task<HashSet<Guid>> MyTracesAsync(Guid userId, IReadOnlyList<Guid> ids, CancellationToken ct) =>
        (await db.Grades.Where(g => g.UserId == userId && ids.Contains(g.AssignmentId)).Select(g => g.AssignmentId)
            .Union(db.Submissions.Where(s => s.UserId == userId && ids.Contains(s.AssignmentId)).Select(s => s.AssignmentId))
            .Union(db.GroupMembers.Where(m => m.UserId == userId && m.Status == GroupMemberStatus.Membre && ids.Contains(m.AssignmentId)).Select(m => m.AssignmentId))
            .ToListAsync(ct)).ToHashSet();

    // ======================= Mon rendu =======================

    public async Task<MySubmission> MySubmissionAsync(Caller caller, Guid id, CancellationToken ct)
    {
        var (course, a, role) = await LoadAsync(caller, id, ct);
        if (role.IsTeacher())
        {
            throw new ClassroomException(400, "students_only", "Vue réservée aux étudiants : utilise le tableau des rendus.");
        }

        if (role == CourseRole.Ancien && !(await MyTracesAsync(caller.UserId, [a.Id], ct)).Contains(a.Id))
        {
            throw ClassroomException.NotFound("Devoir introuvable.");
        }

        var state = (await StudentStatesAsync(caller.UserId, [a], ct))[a.Id];
        var versions = state.Submission is null ? [] : await VersionsAsync(state.Submission, state.EffectiveDue, ct);
        var grade = await db.Grades.AsNoTracking().FirstOrDefaultAsync(g => g.AssignmentId == id && g.UserId == caller.UserId && g.Status == GradeStatus.Publiee, ct);
        var group = state.GroupId is { } gid ? (await GroupDtosAsync(a, [gid], caller.UserId, ct)).FirstOrDefault() : null;
        var reason = CannotSubmit(course, a, role, state);
        return new MySubmission(state.Status, state.EffectiveDue, reason is null, reason?.Message, state.Submission?.Id, versions,
            grade is null ? null : new GradeView(grade.Points, a.MaxPoints, grade.Comment, grade.PublishedAt, await AverageForStudentsAsync(a, ct)),
            group, role == CourseRole.Ancien || course.Status == CourseStatus.Archive);
    }

    /// <summary>Raison (statut HTTP, code, message) pour laquelle l'étudiant ne peut pas déposer ; null s'il peut.</summary>
    private (int Status, string Code, string Message)? CannotSubmit(Course course, Assignment a, CourseRole role, StudentState state)
    {
        if (role != CourseRole.Etudiant)
        {
            return (403, "not_enrolled", "Tu n'es plus inscrit à ce cours.");
        }

        if (course.Status == CourseStatus.Archive)
        {
            return (409, "course_archived", "Ce cours est archivé : aucun rendu possible.");
        }

        if (state.Status == SubmissionStatus.Note)
        {
            return (409, "already_graded", "Ton rendu est noté : il ne peut plus être modifié.");
        }

        if (!ClassroomRules.CanSubmit(clock.GetUtcNow(), state.EffectiveDue, a.LatePolicy))
        {
            return (409, "deadline_passed", "La date limite est passée : les rendus en retard sont refusés pour ce devoir.");
        }

        if (a.Mode == SubmissionMode.Groupe && state.GroupId is null && !CanSubmitAlone(a))
        {
            return (409, "no_group", "Forme d'abord ton groupe (ou rejoins-en un) avant la date de verrouillage.");
        }

        return null;
    }

    /// <summary>Mode groupe : sans groupe, un étudiant rend seul si l'enseignant compose les groupes, ou après le verrouillage.</summary>
    private bool CanSubmitAlone(Assignment a) =>
        a.Formation == GroupFormation.Enseignant || (a.GroupsLockAt is { } lockAt && clock.GetUtcNow() >= lockAt);

    /// <summary>Nouvelle version : horodatée par le serveur ; les versions précédentes restent dans l'historique.</summary>
    public async Task<MySubmission> SubmitAsync(Caller caller, Guid id, SubmitRequest request, CancellationToken ct)
    {
        var (course, a, role) = await LoadAsync(caller, id, ct);
        var state = (await StudentStatesAsync(caller.UserId, [a], ct))[a.Id];
        if (CannotSubmit(course, a, role, state) is { } refused)
        {
            throw new ClassroomException(refused.Status, refused.Code, refused.Message);
        }

        var fileIds = (request.FileIds ?? []).Distinct().ToList();
        if (fileIds.Count == 0)
        {
            throw new ClassroomException(400, "no_file", "Ajoute au moins un fichier.");
        }

        if (fileIds.Count > ClassroomRules.MaxFilesPerVersion)
        {
            throw new ClassroomException(400, "too_many_files", $"{ClassroomRules.MaxFilesPerVersion} fichiers au plus par rendu.");
        }

        var files = await db.Files.Where(f => fileIds.Contains(f.Id) && f.CourseId == a.CourseId && f.Purpose == FilePurpose.Rendu && !f.BlobDeleted).ToListAsync(ct);
        var reusable = state.Submission?.CurrentVersionId is { } currentVersion
            ? await db.VersionFiles.Where(v => v.VersionId == currentVersion).Select(v => v.FileId).ToListAsync(ct)
            : [];
        var groupMembers = state.GroupId is { } gid
            ? await db.GroupMembers.Where(m => m.GroupId == gid && m.Status == GroupMemberStatus.Membre).Select(m => m.UserId).ToListAsync(ct)
            : [caller.UserId];
        if (files.Count != fileIds.Count || files.Any(f => !reusable.Contains(f.Id) && (f.Attached || !groupMembers.Contains(f.UploadedBy))))
        {
            throw new ClassroomException(400, "invalid_files", "Un fichier n'est plus disponible : renvoie-le.");
        }

        if (files.Sum(f => f.SizeBytes) > ClassroomRules.MaxBytesPerVersion)
        {
            throw new ClassroomException(413, "submission_too_large", $"{ClassroomRules.MaxBytesPerVersion / (1024 * 1024)} Mo au plus par rendu.");
        }

        var now = clock.GetUtcNow();
        var submission = state.Submission is null ? null : await db.Submissions.FirstAsync(s => s.Id == state.Submission.Id, ct);
        if (submission is null)
        {
            submission = new Submission
            {
                Id = Guid.CreateVersion7(now),
                AssignmentId = a.Id,
                UserId = state.GroupId is null ? caller.UserId : null,
                GroupId = state.GroupId,
                CreatedAt = now,
            };
            db.Submissions.Add(submission);
        }

        var number = (await db.Versions.Where(v => v.SubmissionId == submission.Id).Select(v => (int?)v.Number).MaxAsync(ct) ?? 0) + 1;
        var version = new SubmissionVersion
        {
            Id = Guid.CreateVersion7(now),
            SubmissionId = submission.Id,
            Number = number,
            SubmittedBy = caller.UserId,
            SubmittedAt = now,
            DueAtSnapshot = state.EffectiveDue,
            LateAtSubmission = !ClassroomRules.OnTime(now, state.EffectiveDue),
        };
        db.Versions.Add(version);
        for (var i = 0; i < fileIds.Count; i++)
        {
            var f = files.First(x => x.Id == fileIds[i]);
            f.Attached = true;
            db.VersionFiles.Add(new VersionFile { VersionId = version.Id, FileId = f.Id, Position = i, Name = f.OriginalName, SizeBytes = f.SizeBytes, Sha256 = f.Sha256 });
        }

        submission.CurrentVersionId = version.Id;
        submission.UpdatedAt = now;
        submission.IntermediatesPurgedAt = null;
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Deux dépôts simultanés (même étudiant ou même groupe) : l'utilisateur renvoie.
            throw new ClassroomException(409, "concurrent_submission", "Un autre dépôt vient d'être enregistré pour ce rendu. Recharge la page.");
        }

        LogSubmitted(a.Id, submission.Id, number, caller.UserId, version.LateAtSubmission);
        return await MySubmissionAsync(caller, id, ct);
    }

    /// <summary>Historique des versions (accusé de réception) : date et heure, nom, taille et SHA-256 de chaque fichier.</summary>
    private async Task<List<VersionDto>> VersionsAsync(Submission submission, DateTimeOffset effectiveDue, CancellationToken ct)
    {
        var versions = await db.Versions.AsNoTracking().Where(v => v.SubmissionId == submission.Id).OrderByDescending(v => v.Number).ToListAsync(ct);
        var versionIds = versions.Select(v => v.Id).ToList();
        var vfiles = await db.VersionFiles.AsNoTracking().Where(f => versionIds.Contains(f.VersionId)).OrderBy(f => f.Position).ToListAsync(ct);
        var fileIds = vfiles.Select(f => f.FileId).Distinct().ToList();
        var stored = await db.Files.AsNoTracking().Where(f => fileIds.Contains(f.Id)).ToDictionaryAsync(f => f.Id, ct);
        var people = await users.FindManyAsync(versions.Select(v => v.SubmittedBy).Distinct(), ct);
        return versions.Select(v => new VersionDto(v.Id, v.Number,
            new PersonRef(v.SubmittedBy, people.TryGetValue(v.SubmittedBy, out var u) ? $"{u.FirstName} {u.LastName}" : "?"),
            v.SubmittedAt, v.DueAtSnapshot, !ClassroomRules.OnTime(v.SubmittedAt, effectiveDue), v.Id == submission.CurrentVersionId,
            vfiles.Where(f => f.VersionId == v.Id).Select(f => new CourseFileDto(f.FileId, f.Name,
                stored.TryGetValue(f.FileId, out var s) ? s.Kind : FileKind.Pdf, f.SizeBytes, f.Sha256,
                stored.TryGetValue(f.FileId, out var k) && !k.BlobDeleted, stored.TryGetValue(f.FileId, out var p) && FileSniffer.IsPreviewable(p.Kind))).ToList()))
            .ToList();
    }

    // ======================= Tableau des rendus (enseignants) =======================

    public async Task<SubmissionTable> TableAsync(Caller caller, Guid id, CancellationToken ct)
    {
        var (course, a, role) = await LoadAsync(caller, id, ct);
        RequireTeacherRole(role);
        var rows = await RowsAsync(course, a, ct);
        var extensions = await ExtensionsAsync(a, ct);
        var grades = await db.Grades.AsNoTracking().Where(g => g.AssignmentId == id).ToListAsync(ct);
        var published = grades.Where(g => g.Status == GradeStatus.Publiee && g.Points is not null).ToList();
        return new SubmissionTable(await DetailAsync(caller, course, a, role, ct), rows, extensions,
            published.Count > 0 ? decimal.Round(published.Average(g => g.Points!.Value), 2) : null,
            published.Count, grades.Count(g => g.Status == GradeStatus.Brouillon));
    }

    /// <summary>
    /// Une ligne par groupe (mode groupe) ou par étudiant : inscrits, plus tous ceux qui ont rendu ou ont une note
    /// (un étudiant parti garde sa ligne, marquée « a quitté le cours »).
    /// </summary>
    private async Task<List<SubmissionRow>> RowsAsync(Course course, Assignment a, CancellationToken ct)
    {
        var enrolled = (await access.StudentIdsAsync(course.Id, ct)).ToHashSet();
        var submissions = await db.Submissions.AsNoTracking().Where(s => s.AssignmentId == a.Id).ToListAsync(ct);
        var versionCounts = await db.Versions.AsNoTracking().Where(v => submissions.Select(s => s.Id).Contains(v.SubmissionId))
            .GroupBy(v => v.SubmissionId).Select(g => new { g.Key, Count = g.Count(), Last = g.Max(v => v.SubmittedAt) }).ToListAsync(ct);
        var currentAt = await db.Versions.AsNoTracking().Where(v => submissions.Select(s => s.CurrentVersionId).Contains(v.Id))
            .ToDictionaryAsync(v => v.SubmissionId, v => v.SubmittedAt, ct);
        var grades = await db.Grades.AsNoTracking().Where(g => g.AssignmentId == a.Id).ToDictionaryAsync(g => g.UserId, ct);
        var extensions = await db.Extensions.AsNoTracking().Where(e => e.AssignmentId == a.Id).ToListAsync(ct);
        var studentGroups = await db.Groups.AsNoTracking().Where(g => g.AssignmentId == a.Id).OrderBy(g => g.Name).ToListAsync(ct);
        var members = await db.GroupMembers.AsNoTracking().Where(m => m.AssignmentId == a.Id && m.Status == GroupMemberStatus.Membre).ToListAsync(ct);
        var inGroup = members.Select(m => m.UserId).ToHashSet();
        var individuals = enrolled.Where(u => a.Mode == SubmissionMode.Individuel || !inGroup.Contains(u))
            .Concat(submissions.Where(s => s.UserId is not null).Select(s => s.UserId!.Value))
            .Concat(a.Mode == SubmissionMode.Individuel ? grades.Keys : grades.Keys.Where(u => !inGroup.Contains(u)))
            .Distinct().ToList();
        var people = await users.FindManyAsync(individuals.Concat(members.Select(m => m.UserId)).Distinct(), ct);
        var groupInfo = await groups.FindManyAsync(people.Values.Where(p => p.GroupId is not null).Select(p => p.GroupId!.Value).Distinct(), ct);
        var now = clock.GetUtcNow();

        string Name(Guid u) => people.TryGetValue(u, out var p) ? $"{p.LastName.ToUpperInvariant()} {p.FirstName}" : "Compte supprimé";
        GradeRowDto GradeOf(Guid u) => grades.TryGetValue(u, out var g)
            ? new GradeRowDto(u, Name(u), g.Points, g.Comment, g.Status, !enrolled.Contains(u))
            : new GradeRowDto(u, Name(u), null, null, null, !enrolled.Contains(u));
        SubmissionRow Row(Guid key, Guid? userId, Guid? groupId, string name, string? className, Submission? s, IEnumerable<Extension> ext, IReadOnlyList<Guid> gradeUsers)
        {
            var due = EffectiveDue(a, ext);
            DateTimeOffset? last = s is not null && currentAt.TryGetValue(s.Id, out var at) ? at : null;
            var allPublished = gradeUsers.Count > 0 && gradeUsers.All(u => grades.TryGetValue(u, out var g) && g.Status == GradeStatus.Publiee);
            return new SubmissionRow(key, userId, groupId, name, className, ClassroomRules.StatusOf(now, due, last, allPublished), due, last,
                s is null ? 0 : versionCounts.FirstOrDefault(v => v.Key == s.Id)?.Count ?? 0, s?.Id, gradeUsers.All(u => !enrolled.Contains(u)),
                gradeUsers.Select(GradeOf).ToList());
        }

        var rows = new List<SubmissionRow>();
        foreach (var g in studentGroups)
        {
            var memberIds = members.Where(m => m.GroupId == g.Id).Select(m => m.UserId).OrderBy(Name, Collator).ToList();
            if (memberIds.Count == 0 && submissions.All(s => s.GroupId != g.Id))
            {
                continue;
            }

            rows.Add(Row(g.Id, null, g.Id, g.Name, null, submissions.FirstOrDefault(s => s.GroupId == g.Id),
                extensions.Where(e => e.GroupId == g.Id), memberIds));
        }

        foreach (var u in individuals.OrderBy(Name, Collator))
        {
            var className = people.TryGetValue(u, out var p) && p.GroupId is { } gid && groupInfo.TryGetValue(gid, out var info) ? info.FullName : null;
            rows.Add(Row(u, u, null, Name(u), className, submissions.FirstOrDefault(s => s.UserId == u), extensions.Where(e => e.UserId == u), [u]));
        }

        return rows;
    }

    public async Task<SubmissionView> SubmissionAsync(Caller caller, Guid submissionId, CancellationToken ct)
    {
        var s = await db.Submissions.AsNoTracking().FirstOrDefaultAsync(x => x.Id == submissionId, ct) ?? throw ClassroomException.NotFound("Rendu introuvable.");
        var (course, a, role) = await LoadAsync(caller, s.AssignmentId, ct);
        if (!role.IsTeacher())
        {
            // Un étudiant ne lit jamais le rendu d'un autre, même avec l'adresse exacte.
            throw ClassroomException.NotFound("Rendu introuvable.");
        }

        var row = (await RowsAsync(course, a, ct)).First(r => r.SubmissionId == submissionId);
        return new SubmissionView(row, await VersionsAsync(s, row.EffectiveDue, ct));
    }

    // ======================= Notes =======================

    /// <summary>Note en brouillon (une note déjà publiée reste publiée : l'étudiant est prévenu du changement).</summary>
    public async Task<SubmissionTable> GradeAsync(Caller caller, Guid id, Guid userId, GradeRequest request, CancellationToken ct)
    {
        var (course, a, role) = await LoadAsync(caller, id, ct);
        RequireTeacherRole(role);
        RequireActive(course);
        var rows = await RowsAsync(course, a, ct);
        if (!rows.Any(r => r.Grades.Any(g => g.UserId == userId)))
        {
            throw ClassroomException.NotFound("Étudiant introuvable dans ce devoir.");
        }

        await SetGradeAsync(course, a, caller.UserId, userId, request, ct);
        await db.SaveChangesAsync(ct);
        return await TableAsync(caller, id, ct);
    }

    /// <summary>Note de groupe : copiée pour chaque membre, puis ajustable individuellement.</summary>
    public async Task<SubmissionTable> GradeGroupAsync(Caller caller, Guid id, Guid groupId, GradeRequest request, CancellationToken ct)
    {
        var (course, a, role) = await LoadAsync(caller, id, ct);
        RequireTeacherRole(role);
        RequireActive(course);
        var memberIds = await db.GroupMembers.Where(m => m.GroupId == groupId && m.AssignmentId == id && m.Status == GroupMemberStatus.Membre)
            .Select(m => m.UserId).ToListAsync(ct);
        if (memberIds.Count == 0)
        {
            throw ClassroomException.NotFound("Groupe introuvable.");
        }

        foreach (var u in memberIds)
        {
            await SetGradeAsync(course, a, caller.UserId, u, request, ct);
        }

        await db.SaveChangesAsync(ct);
        return await TableAsync(caller, id, ct);
    }

    private async Task SetGradeAsync(Course course, Assignment a, Guid teacherId, Guid userId, GradeRequest r, CancellationToken ct)
    {
        if (r.Points is { } points && (points < 0 || points > a.MaxPoints || decimal.Round(points, 2) != points))
        {
            throw new ClassroomException(400, "invalid_points", $"La note doit être comprise entre 0 et {a.MaxPoints.ToString("0.##", CultureInfo.GetCultureInfo("fr-FR"))}.");
        }

        var comment = string.IsNullOrWhiteSpace(r.Comment) ? null : r.Comment.Trim();
        if (comment?.Length > ClassroomRules.GradeCommentMax)
        {
            throw new ClassroomException(400, "comment_too_long", $"{ClassroomRules.GradeCommentMax} caractères au plus.");
        }

        var now = clock.GetUtcNow();
        var grade = await db.Grades.FirstOrDefaultAsync(g => g.AssignmentId == a.Id && g.UserId == userId, ct);
        if (grade is null)
        {
            grade = new Grade { AssignmentId = a.Id, UserId = userId, Status = GradeStatus.Brouillon };
            db.Grades.Add(grade);
        }

        var pointsChanged = grade.Points != r.Points;
        var commentChanged = grade.Comment != comment;
        grade.Points = r.Points;
        grade.Comment = comment;
        grade.GradedBy = teacherId;
        grade.UpdatedAt = now;
        if (grade.Status == GradeStatus.Publiee)
        {
            if (pointsChanged)
            {
                await ClassroomNotifications.GradePublishedAsync(notifier, course, a, userId, teacherId, ct);
            }
            else if (commentChanged && comment is not null)
            {
                await ClassroomNotifications.SubmissionCommentAsync(notifier, course, a, userId, teacherId, ct);
            }
        }
    }

    /// <summary>Publie les notes en brouillon (toutes, ou celles des étudiants donnés). Chaque étudiant est prévenu.</summary>
    public async Task<PublishResult> PublishAsync(Caller caller, Guid id, PublishGradesRequest request, CancellationToken ct)
    {
        var (course, a, role) = await LoadAsync(caller, id, ct);
        RequireTeacherRole(role);
        RequireActive(course);
        var query = db.Grades.Where(g => g.AssignmentId == id && g.Status == GradeStatus.Brouillon && g.Points != null);
        if (request.UserIds is { Count: > 0 } only)
        {
            query = query.Where(g => only.Contains(g.UserId));
        }

        var drafts = await query.ToListAsync(ct);
        var now = clock.GetUtcNow();
        foreach (var g in drafts)
        {
            g.Status = GradeStatus.Publiee;
            g.PublishedAt = now;
        }

        await db.SaveChangesAsync(ct);
        foreach (var g in drafts)
        {
            await ClassroomNotifications.GradePublishedAsync(notifier, course, a, g.UserId, caller.UserId, ct);
        }

        LogPublished(id, drafts.Count, caller.UserId);
        return new PublishResult(drafts.Count);
    }

    /// <summary>
    /// Rouvrir un rendu noté (étudiant ou groupe) : la note publiée repasse en brouillon, l'étudiant peut de nouveau
    /// déposer (selon la date limite et le réglage des retards) et il est prévenu.
    /// </summary>
    public async Task<SubmissionTable> ReopenAsync(Caller caller, Guid id, ReopenRequest request, CancellationToken ct)
    {
        var (course, a, role) = await LoadAsync(caller, id, ct);
        RequireTeacherRole(role);
        RequireActive(course);
        if ((request.UserId is null) == (request.GroupId is null))
        {
            throw new ClassroomException(400, "invalid_target", "Choisis un étudiant ou un groupe.");
        }

        var userIds = request.GroupId is { } gid
            ? await db.GroupMembers.Where(m => m.GroupId == gid && m.AssignmentId == id && m.Status == GroupMemberStatus.Membre).Select(m => m.UserId).ToListAsync(ct)
            : [request.UserId!.Value];
        var grades = await db.Grades.Where(g => g.AssignmentId == id && userIds.Contains(g.UserId) && g.Status == GradeStatus.Publiee).ToListAsync(ct);
        if (grades.Count == 0)
        {
            throw new ClassroomException(409, "not_graded", "Ce rendu n'a pas de note publiée : il est déjà ouvert.");
        }

        var now = clock.GetUtcNow();
        foreach (var g in grades)
        {
            g.Status = GradeStatus.Brouillon;
            g.PublishedAt = null;
            g.UpdatedAt = now;
        }

        await db.SaveChangesAsync(ct);
        await ClassroomNotifications.SubmissionReopenedAsync(notifier, course, a, grades.Select(g => g.UserId).ToList(), caller.UserId, ct);
        LogReopened(id, string.Join(", ", grades.Select(g => g.UserId)), caller.UserId);
        return await TableAsync(caller, id, ct);
    }

    /// <summary>Moyenne des notes publiées : seulement si l'enseignant l'affiche, et à partir de 5 notes (jamais de classement).</summary>
    private async Task<decimal?> AverageForStudentsAsync(Assignment a, CancellationToken ct)
    {
        if (!a.ShowAverage)
        {
            return null;
        }

        var points = await db.Grades.Where(g => g.AssignmentId == a.Id && g.Status == GradeStatus.Publiee && g.Points != null).Select(g => g.Points!.Value).ToListAsync(ct);
        return points.Count >= ClassroomRules.MinGradesForAverage ? decimal.Round(points.Average(), 2) : null;
    }

    /// <summary>
    /// Export CSV des notes du cours (une colonne de note et une de statut par devoir) : séparateur « ; »,
    /// UTF-8 avec BOM (accents dans Excel), cellules commençant par = + - @ neutralisées.
    /// </summary>
    public async Task<(byte[] Content, string FileName)> GradesCsvAsync(Caller caller, Guid courseId, CancellationToken ct)
    {
        var course = await db.Courses.AsNoTracking().FirstOrDefaultAsync(c => c.Id == courseId, ct) ?? throw ClassroomException.NotFound("Cours introuvable.");
        RequireTeacherRole(await access.RoleAsync(courseId, caller, ct));
        var list = await db.Assignments.AsNoTracking().Where(a => a.CourseId == courseId && !a.Deleted).OrderBy(a => a.DueAt).ToListAsync(ct);
        var perAssignment = new Dictionary<Guid, List<SubmissionRow>>();
        foreach (var a in list)
        {
            perAssignment[a.Id] = await RowsAsync(course, a, ct);
        }

        var students = new Dictionary<Guid, (string Name, string? ClassName, bool Left)>();
        foreach (var row in perAssignment.Values.SelectMany(r => r))
        {
            foreach (var g in row.Grades)
            {
                students.TryAdd(g.UserId, (g.Name, row.UserId == g.UserId ? row.ClassName : null, g.LeftCourse));
            }
        }

        var header = new List<string?> { "Étudiant", "Classe", "Inscrit" };
        foreach (var a in list)
        {
            header.Add($"{a.Title} (/{a.MaxPoints.ToString("0.##", CultureInfo.GetCultureInfo("fr-FR"))})");
            header.Add($"{a.Title} — statut");
        }

        var lines = new List<IEnumerable<string?>> { header };
        foreach (var (userId, info) in students.OrderBy(s => s.Value.Name, Collator))
        {
            var line = new List<string?> { info.Name, info.ClassName, info.Left ? "non (a quitté le cours)" : "oui" };
            foreach (var a in list)
            {
                var row = perAssignment[a.Id].FirstOrDefault(r => r.Grades.Any(g => g.UserId == userId));
                var grade = row?.Grades.First(g => g.UserId == userId);
                line.Add(Csv.Number(grade?.Points));
                line.Add(row is null ? string.Empty : grade?.Status == GradeStatus.Brouillon ? $"{StatusLabel(row.Status)} (note en brouillon)" : StatusLabel(row.Status));
            }

            lines.Add(line);
        }

        var safeTitle = new string(course.Title.Select(ch => char.IsLetterOrDigit(ch) ? ch : '-').ToArray()).Trim('-');
        return (Csv.Build(lines), $"notes-{(safeTitle.Length > 40 ? safeTitle[..40] : safeTitle)}.csv");
    }

    private static string StatusLabel(SubmissionStatus s) => s switch
    {
        SubmissionStatus.ARendre => "À rendre",
        SubmissionStatus.Rendu => "Rendu",
        SubmissionStatus.RenduEnRetard => "Rendu en retard",
        SubmissionStatus.NonRendu => "Non rendu",
        _ => "Noté",
    };

    // ======================= Prolongations =======================

    private async Task<List<ExtensionDto>> ExtensionsAsync(Assignment a, CancellationToken ct)
    {
        var list = await db.Extensions.AsNoTracking().Where(e => e.AssignmentId == a.Id).OrderBy(e => e.DueAt).ToListAsync(ct);
        var people = await users.FindManyAsync(list.Where(e => e.UserId is not null).Select(e => e.UserId!.Value), ct);
        var groupNames = await db.Groups.AsNoTracking().Where(g => g.AssignmentId == a.Id).ToDictionaryAsync(g => g.Id, g => g.Name, ct);
        return list.Select(e => new ExtensionDto(e.Id, e.UserId, e.GroupId,
            e.UserId is { } u ? (people.TryGetValue(u, out var p) ? $"{p.FirstName} {p.LastName}" : "?") : groupNames.GetValueOrDefault(e.GroupId!.Value, "Groupe"),
            e.DueAt)).ToList();
    }

    public async Task<SubmissionTable> ExtendAsync(Caller caller, Guid id, ExtensionRequest request, CancellationToken ct)
    {
        var (course, a, role) = await LoadAsync(caller, id, ct);
        RequireTeacherRole(role);
        RequireActive(course);
        if ((request.UserId is null) == (request.GroupId is null))
        {
            throw new ClassroomException(400, "invalid_target", "Choisis un étudiant ou un groupe.");
        }

        var due = ClassroomRules.ParseTunis(request.Due) ?? throw new ClassroomException(400, "invalid_due", "Date invalide.");
        if (due <= a.DueAt)
        {
            throw new ClassroomException(400, "extension_too_early", "La prolongation doit être postérieure à la date limite du devoir.");
        }

        List<Guid> recipients;
        if (request.GroupId is { } gid)
        {
            recipients = await db.GroupMembers.Where(m => m.GroupId == gid && m.AssignmentId == id && m.Status == GroupMemberStatus.Membre).Select(m => m.UserId).ToListAsync(ct);
            if (recipients.Count == 0)
            {
                throw ClassroomException.NotFound("Groupe introuvable.");
            }
        }
        else
        {
            if (!await access.IsStudentOfAsync(course.Id, request.UserId!.Value, ct))
            {
                throw ClassroomException.NotFound("Étudiant introuvable dans ce cours.");
            }

            recipients = [request.UserId.Value];
        }

        var existing = await db.Extensions.FirstOrDefaultAsync(e => e.AssignmentId == id && e.UserId == request.UserId && e.GroupId == request.GroupId, ct);
        var now = clock.GetUtcNow();
        if (existing is null)
        {
            existing = new Extension { Id = Guid.CreateVersion7(now), AssignmentId = id, UserId = request.UserId, GroupId = request.GroupId, CreatedAt = now };
            db.Extensions.Add(existing);
        }

        existing.DueAt = due;
        existing.GrantedBy = caller.UserId;
        await db.SaveChangesAsync(ct);
        await ClassroomNotifications.ExtensionGrantedAsync(notifier, course, a, recipients, due, caller.UserId, ct);
        await ClassroomNotifications.ScheduleExtensionReminderAsync(notifier, course, a, existing, now, ct);
        return await TableAsync(caller, id, ct);
    }

    public async Task<SubmissionTable> RemoveExtensionAsync(Caller caller, Guid id, Guid extensionId, CancellationToken ct)
    {
        var (course, a, role) = await LoadAsync(caller, id, ct);
        RequireTeacherRole(role);
        RequireActive(course);
        var e = await db.Extensions.FirstOrDefaultAsync(x => x.Id == extensionId && x.AssignmentId == id, ct) ?? throw ClassroomException.NotFound();
        db.Extensions.Remove(e);
        await db.SaveChangesAsync(ct);
        await notifier.CancelAsync($"areminder:{a.Id:N}:{e.Id:N}", ct);
        return await TableAsync(caller, id, ct);
    }

    // ======================= Groupes =======================

    public async Task<GroupsView> GroupsAsync(Caller caller, Guid id, CancellationToken ct)
    {
        var (course, a, role) = await LoadAsync(caller, id, ct);
        if (a.Mode != SubmissionMode.Groupe)
        {
            throw new ClassroomException(400, "not_a_group_assignment", "Ce devoir se rend individuellement.");
        }

        var groupIds = await db.Groups.Where(g => g.AssignmentId == id).OrderBy(g => g.Name).Select(g => g.Id).ToListAsync(ct);
        var all = await GroupDtosAsync(a, groupIds, caller.UserId, ct);
        var locked = IsLocked(a);
        var studentsCanEdit = a.Formation == GroupFormation.Etudiants && !locked && course.Status == CourseStatus.Actif && role == CourseRole.Etudiant;
        if (!role.IsTeacher())
        {
            // Étudiant : les groupes (noms des membres seulement), son groupe, ses invitations.
            var invitedTo = await db.GroupMembers.Where(m => m.AssignmentId == id && m.UserId == caller.UserId && m.Status == GroupMemberStatus.Invite)
                .Select(m => m.GroupId).ToListAsync(ct);
            return new GroupsView(all.Select(g => g with { Invited = g.Mine ? g.Invited : [] }).ToList(), await WithoutGroupAsync(course, a, ct), locked,
                studentsCanEdit, all.Where(g => invitedTo.Contains(g.Id)).ToList());
        }

        return new GroupsView(all, await WithoutGroupAsync(course, a, ct), locked, false, []);
    }

    private async Task<List<GroupPersonDto>> WithoutGroupAsync(Course course, Assignment a, CancellationToken ct)
    {
        var enrolled = await access.StudentIdsAsync(course.Id, ct);
        var inGroup = await db.GroupMembers.Where(m => m.AssignmentId == a.Id && m.Status == GroupMemberStatus.Membre).Select(m => m.UserId).ToListAsync(ct);
        var without = enrolled.Except(inGroup).ToList();
        var people = await users.FindManyAsync(without, ct);
        return without.Select(u => new GroupPersonDto(u, people.TryGetValue(u, out var p) ? $"{p.FirstName} {p.LastName}" : "?")).OrderBy(p => p.Name, Collator).ToList();
    }

    private async Task<List<StudentGroupDto>> GroupDtosAsync(Assignment a, IReadOnlyList<Guid> groupIds, Guid viewer, CancellationToken ct)
    {
        var groupRows = await db.Groups.AsNoTracking().Where(g => groupIds.Contains(g.Id)).ToListAsync(ct);
        var members = await db.GroupMembers.AsNoTracking().Where(m => groupIds.Contains(m.GroupId)).ToListAsync(ct);
        var people = await users.FindManyAsync(members.Select(m => m.UserId).Distinct(), ct);
        GroupPersonDto Person(Guid u) => new(u, people.TryGetValue(u, out var p) ? $"{p.FirstName} {p.LastName}" : "?");
        return groupIds.Select(id => groupRows.First(g => g.Id == id)).Select(g =>
        {
            var mine = members.Where(m => m.GroupId == g.Id).ToList();
            var full = mine.Count(m => m.Status == GroupMemberStatus.Membre);
            return new StudentGroupDto(g.Id, g.Name,
                mine.Where(m => m.Status == GroupMemberStatus.Membre).Select(m => Person(m.UserId)).OrderBy(p => p.Name, Collator).ToList(),
                mine.Where(m => m.Status == GroupMemberStatus.Invite).Select(m => Person(m.UserId)).OrderBy(p => p.Name, Collator).ToList(),
                mine.Any(m => m.UserId == viewer && m.Status == GroupMemberStatus.Membre), full >= a.GroupMax);
        }).ToList();
    }

    private bool IsLocked(Assignment a) => a.Formation == GroupFormation.Etudiants && a.GroupsLockAt is { } at && clock.GetUtcNow() >= at;

    /// <summary>Étudiant : crée son groupe (il en est membre). Enseignant : crée un groupe avec ses membres.</summary>
    public async Task<GroupsView> CreateGroupAsync(Caller caller, Guid id, CreateGroupRequest request, CancellationToken ct)
    {
        var (course, a, role) = await LoadAsync(caller, id, ct);
        RequireActive(course);
        var now = clock.GetUtcNow();
        var count = await db.Groups.CountAsync(g => g.AssignmentId == id, ct);
        var name = string.IsNullOrWhiteSpace(request.Name) ? $"Groupe {count + 1}" : request.Name.Trim();
        if (name.Length > 60)
        {
            throw new ClassroomException(400, "invalid_name", "60 caractères au plus.");
        }

        var group = new StudentGroup { Id = Guid.CreateVersion7(now), AssignmentId = id, Name = name, CreatedBy = caller.UserId, CreatedAt = now };
        if (role.IsTeacher())
        {
            RequireGroupMode(a);
            db.Groups.Add(group);
            await db.SaveChangesAsync(ct);
            await SetMembersAsync(course, a, group, request.MemberIds ?? [], caller.UserId, ct);
            return await GroupsAsync(caller, id, ct);
        }

        RequireStudentsCanEdit(course, a, role);
        if (await db.GroupMembers.AnyAsync(m => m.AssignmentId == id && m.UserId == caller.UserId && m.Status == GroupMemberStatus.Membre, ct))
        {
            throw new ClassroomException(409, "already_in_group", "Tu fais déjà partie d'un groupe pour ce devoir.");
        }

        db.Groups.Add(group);
        db.GroupMembers.Add(new GroupMember { GroupId = group.Id, AssignmentId = id, UserId = caller.UserId, Status = GroupMemberStatus.Membre, InvitedBy = caller.UserId, CreatedAt = now });
        await db.GroupMembers.Where(m => m.AssignmentId == id && m.UserId == caller.UserId && m.Status == GroupMemberStatus.Invite).ExecuteDeleteAsync(ct);
        await db.SaveChangesAsync(ct);
        return await GroupsAsync(caller, id, ct);
    }

    /// <summary>Un membre invite des camarades inscrits (sans groupe) ; ils acceptent ou refusent.</summary>
    public async Task<GroupsView> InviteAsync(Caller caller, Guid id, Guid groupId, GroupMembersRequest request, CancellationToken ct)
    {
        var (course, a, role) = await LoadAsync(caller, id, ct);
        RequireStudentsCanEdit(course, a, role);
        if (!await db.GroupMembers.AnyAsync(m => m.GroupId == groupId && m.UserId == caller.UserId && m.Status == GroupMemberStatus.Membre, ct))
        {
            throw new ClassroomException(403, "not_in_group", "Seuls les membres du groupe invitent.");
        }

        var members = await db.GroupMembers.Where(m => m.GroupId == groupId).ToListAsync(ct);
        var enrolled = (await access.StudentIdsAsync(course.Id, ct)).ToHashSet();
        var taken = await db.GroupMembers.Where(m => m.AssignmentId == id && m.Status == GroupMemberStatus.Membre).Select(m => m.UserId).ToListAsync(ct);
        var now = clock.GetUtcNow();
        foreach (var u in (request.UserIds ?? []).Distinct())
        {
            if (!enrolled.Contains(u) || taken.Contains(u) || members.Any(m => m.UserId == u))
            {
                continue;
            }

            if (members.Count >= a.GroupMax + 3)
            {
                break; // quelques invitations en attente au-delà de la taille, pas plus
            }

            var invite = new GroupMember { GroupId = groupId, AssignmentId = id, UserId = u, Status = GroupMemberStatus.Invite, InvitedBy = caller.UserId, CreatedAt = now };
            db.GroupMembers.Add(invite);
            members.Add(invite);
        }

        await db.SaveChangesAsync(ct);
        return await GroupsAsync(caller, id, ct);
    }

    public async Task<GroupsView> RespondAsync(Caller caller, Guid id, Guid groupId, bool accept, CancellationToken ct)
    {
        var (course, a, role) = await LoadAsync(caller, id, ct);
        RequireStudentsCanEdit(course, a, role);
        var invite = await db.GroupMembers.FirstOrDefaultAsync(m => m.GroupId == groupId && m.UserId == caller.UserId && m.Status == GroupMemberStatus.Invite, ct)
            ?? throw ClassroomException.NotFound("Invitation introuvable.");
        if (!accept)
        {
            db.GroupMembers.Remove(invite);
            await db.SaveChangesAsync(ct);
            return await GroupsAsync(caller, id, ct);
        }

        if (await db.GroupMembers.AnyAsync(m => m.AssignmentId == id && m.UserId == caller.UserId && m.Status == GroupMemberStatus.Membre, ct))
        {
            throw new ClassroomException(409, "already_in_group", "Tu fais déjà partie d'un groupe : quitte-le d'abord.");
        }

        if (await db.GroupMembers.CountAsync(m => m.GroupId == groupId && m.Status == GroupMemberStatus.Membre, ct) >= a.GroupMax)
        {
            throw new ClassroomException(409, "group_full", $"Ce groupe est complet ({a.GroupMax} étudiants).");
        }

        invite.Status = GroupMemberStatus.Membre;
        await db.GroupMembers.Where(m => m.AssignmentId == id && m.UserId == caller.UserId && m.Status == GroupMemberStatus.Invite && m.GroupId != groupId).ExecuteDeleteAsync(ct);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            throw new ClassroomException(409, "already_in_group", "Tu fais déjà partie d'un groupe.");
        }

        return await GroupsAsync(caller, id, ct);
    }

    /// <summary>Quitter son groupe (avant le verrouillage, et tant que le groupe n'a rien rendu).</summary>
    public async Task<GroupsView> LeaveGroupAsync(Caller caller, Guid id, Guid groupId, CancellationToken ct)
    {
        var (course, a, role) = await LoadAsync(caller, id, ct);
        RequireStudentsCanEdit(course, a, role);
        var member = await db.GroupMembers.FirstOrDefaultAsync(m => m.GroupId == groupId && m.UserId == caller.UserId && m.Status == GroupMemberStatus.Membre, ct)
            ?? throw ClassroomException.NotFound("Groupe introuvable.");
        if (await db.Submissions.AnyAsync(s => s.GroupId == groupId, ct))
        {
            throw new ClassroomException(409, "group_has_submission", "Ton groupe a déjà rendu : demande à l'enseignant de modifier les groupes.");
        }

        db.GroupMembers.Remove(member);
        await db.SaveChangesAsync(ct);
        if (!await db.GroupMembers.AnyAsync(m => m.GroupId == groupId && m.Status == GroupMemberStatus.Membre, ct))
        {
            await db.GroupMembers.Where(m => m.GroupId == groupId).ExecuteDeleteAsync(ct);
            await db.Groups.Where(g => g.Id == groupId).ExecuteDeleteAsync(ct);
        }

        return await GroupsAsync(caller, id, ct);
    }

    /// <summary>Enseignant : compose un groupe (à tout moment, même après le verrouillage).</summary>
    public async Task<GroupsView> SetGroupMembersAsync(Caller caller, Guid id, Guid groupId, GroupMembersRequest request, CancellationToken ct)
    {
        var (course, a, role) = await LoadAsync(caller, id, ct);
        RequireTeacherRole(role);
        RequireActive(course);
        var group = await db.Groups.FirstOrDefaultAsync(g => g.Id == groupId && g.AssignmentId == id, ct) ?? throw ClassroomException.NotFound("Groupe introuvable.");
        await SetMembersAsync(course, a, group, request.UserIds ?? [], caller.UserId, ct);
        return await GroupsAsync(caller, id, ct);
    }

    public async Task<GroupsView> DeleteGroupAsync(Caller caller, Guid id, Guid groupId, CancellationToken ct)
    {
        var (course, _, role) = await LoadAsync(caller, id, ct);
        RequireTeacherRole(role);
        RequireActive(course);
        if (await db.Submissions.AnyAsync(s => s.GroupId == groupId, ct))
        {
            throw new ClassroomException(409, "group_has_submission", "Ce groupe a rendu : il ne peut pas être supprimé.");
        }

        await db.GroupMembers.Where(m => m.GroupId == groupId).ExecuteDeleteAsync(ct);
        await db.Groups.Where(g => g.Id == groupId && g.AssignmentId == id).ExecuteDeleteAsync(ct);
        return await GroupsAsync(caller, id, ct);
    }

    private async Task SetMembersAsync(Course course, Assignment a, StudentGroup group, IReadOnlyList<Guid> userIds, Guid teacherId, CancellationToken ct)
    {
        var wanted = userIds.Distinct().ToList();
        if (wanted.Count > a.GroupMax)
        {
            throw new ClassroomException(400, "group_too_large", $"{a.GroupMax} étudiants au plus par groupe.");
        }

        var enrolled = (await access.StudentIdsAsync(course.Id, ct)).ToHashSet();
        if (wanted.Any(u => !enrolled.Contains(u)))
        {
            throw new ClassroomException(400, "not_enrolled", "Un des étudiants n'est pas inscrit au cours.");
        }

        var current = await db.GroupMembers.Where(m => m.GroupId == group.Id).ToListAsync(ct);
        db.GroupMembers.RemoveRange(current.Where(m => !wanted.Contains(m.UserId) || m.Status == GroupMemberStatus.Invite));
        // Un étudiant placé ici quitte son ancien groupe pour ce devoir.
        await db.GroupMembers.Where(m => m.AssignmentId == a.Id && wanted.Contains(m.UserId) && m.GroupId != group.Id).ExecuteDeleteAsync(ct);
        var now = clock.GetUtcNow();
        foreach (var u in wanted.Where(u => current.All(m => m.UserId != u || m.Status == GroupMemberStatus.Invite)))
        {
            db.GroupMembers.Add(new GroupMember { GroupId = group.Id, AssignmentId = a.Id, UserId = u, Status = GroupMemberStatus.Membre, InvitedBy = teacherId, CreatedAt = now });
        }

        await db.SaveChangesAsync(ct);
    }

    private void RequireStudentsCanEdit(Course course, Assignment a, CourseRole role)
    {
        RequireGroupMode(a);
        RequireActive(course);
        if (role != CourseRole.Etudiant)
        {
            throw new ClassroomException(403, "students_only", "Réservé aux étudiants inscrits.");
        }

        if (a.Formation != GroupFormation.Etudiants)
        {
            throw new ClassroomException(403, "teacher_forms_groups", "Pour ce devoir, l'enseignant compose les groupes.");
        }

        if (IsLocked(a))
        {
            throw new ClassroomException(409, "groups_locked", "Les groupes sont verrouillés : demande à l'enseignant.");
        }
    }

    private static void RequireGroupMode(Assignment a)
    {
        if (a.Mode != SubmissionMode.Groupe)
        {
            throw new ClassroomException(400, "not_a_group_assignment", "Ce devoir se rend individuellement.");
        }
    }

    // ======================= À rendre =======================

    /// <summary>À rendre, trié par date limite ; <paramref name="days"/> : seulement les 7 prochains jours (carte de l'accueil).</summary>
    public async Task<IReadOnlyList<AssignmentSummary>> ToDoAsync(Caller caller, int? days, CancellationToken ct)
    {
        var courseIds = await access.EnrolledCourseIdsAsync(caller, ct);
        var courses = await db.Courses.AsNoTracking().Where(c => courseIds.Contains(c.Id) && c.Status == CourseStatus.Actif).ToDictionaryAsync(c => c.Id, ct);
        var active = courses.Keys.ToList();
        var list = await db.Assignments.AsNoTracking().Where(a => active.Contains(a.CourseId) && !a.Deleted).ToListAsync(ct);
        var states = await StudentStatesAsync(caller.UserId, list, ct);
        var now = clock.GetUtcNow();
        return list
            .Where(a => states[a.Id].Status == SubmissionStatus.ARendre
                || (states[a.Id].Status == SubmissionStatus.NonRendu && a.LatePolicy == LatePolicy.AcceptesEnRetard && days is null))
            .Where(a => days is not { } d || states[a.Id].EffectiveDue <= now.AddDays(d))
            .OrderBy(a => states[a.Id].EffectiveDue)
            .Select(a => StudentSummary(courses[a.CourseId], a, states[a.Id]))
            .ToList();
    }

    /// <summary>Compteurs des cartes de cours : étudiant, devoirs à rendre ; enseignant, rendus sans note.</summary>
    public async Task<Dictionary<Guid, int>> ToDoCountsAsync(Caller caller, IReadOnlyDictionary<Guid, string> roles, CancellationToken ct)
    {
        var result = new Dictionary<Guid, int>();
        var studentCourses = roles.Where(r => r.Value == "Etudiant").Select(r => r.Key).ToList();
        if (studentCourses.Count > 0)
        {
            var list = await db.Assignments.AsNoTracking().Where(a => studentCourses.Contains(a.CourseId) && !a.Deleted).ToListAsync(ct);
            var states = await StudentStatesAsync(caller.UserId, list, ct);
            foreach (var g in list.Where(a => states[a.Id].Status == SubmissionStatus.ARendre).GroupBy(a => a.CourseId))
            {
                result[g.Key] = g.Count();
            }
        }

        var teacherCourses = roles.Where(r => r.Value is "Proprietaire" or "CoEnseignant").Select(r => r.Key).ToList();
        if (teacherCourses.Count > 0)
        {
            var counts = await (
                from s in db.Submissions
                join a in db.Assignments on s.AssignmentId equals a.Id
                where teacherCourses.Contains(a.CourseId) && !a.Deleted && s.CurrentVersionId != null
                      && ((s.UserId != null && !db.Grades.Any(g => g.AssignmentId == s.AssignmentId && g.UserId == s.UserId))
                          || (s.GroupId != null && db.GroupMembers.Any(m => m.GroupId == s.GroupId && m.Status == GroupMemberStatus.Membre
                              && !db.Grades.Any(g => g.AssignmentId == s.AssignmentId && g.UserId == m.UserId))))
                group s by a.CourseId into g
                select new { g.Key, Count = g.Count() }).ToListAsync(ct);
            foreach (var c in counts)
            {
                result[c.Key] = c.Count;
            }
        }

        return result;
    }

    /// <summary>Archivage / désarchivage : rappels annulés ou reprogrammés.</summary>
    public async Task RescheduleAllAsync(Course course, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        foreach (var a in await db.Assignments.AsNoTracking().Where(x => x.CourseId == course.Id && !x.Deleted).ToListAsync(ct))
        {
            var extensions = await db.Extensions.AsNoTracking().Where(e => e.AssignmentId == a.Id).ToListAsync(ct);
            if (course.Status == CourseStatus.Archive)
            {
                await ClassroomNotifications.CancelRemindersAsync(notifier, a, extensions.Select(e => e.Id), ct);
                continue;
            }

            await ClassroomNotifications.ScheduleReminderAsync(notifier, course, a, now, ct);
            foreach (var e in extensions)
            {
                await ClassroomNotifications.ScheduleExtensionReminderAsync(notifier, course, a, e, now, ct);
            }
        }
    }

    // ======================= Aides =======================

    private async Task<(Course Course, Assignment Assignment, CourseRole Role)> LoadAsync(Caller caller, Guid id, CancellationToken ct)
    {
        var a = await db.Assignments.FirstOrDefaultAsync(x => x.Id == id && !x.Deleted, ct) ?? throw ClassroomException.NotFound("Devoir introuvable.");
        var course = await db.Courses.FirstAsync(c => c.Id == a.CourseId, ct);
        var role = await access.RoleAsync(course.Id, caller, ct);
        if (role == CourseRole.Aucun)
        {
            throw ClassroomException.NotFound("Devoir introuvable.");
        }

        return (course, a, role);
    }

    private async Task<CourseRole> RequireTeacherAsync(Caller caller, Course course, CancellationToken ct)
    {
        var role = await access.RoleAsync(course.Id, caller, ct);
        RequireTeacherRole(role);
        RequireActive(course);
        return role;
    }

    private static void RequireTeacherRole(CourseRole role)
    {
        if (!role.IsTeacher())
        {
            throw role == CourseRole.Aucun ? ClassroomException.NotFound() : new ClassroomException(403, "teachers_only", "Réservé aux enseignants du cours.");
        }
    }

    private static void RequireActive(Course course)
    {
        if (course.Status == CourseStatus.Archive)
        {
            throw ClassroomException.Archived();
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Devoir {AssignmentId} créé dans le cours {CourseId} par {UserId}.")]
    private partial void LogCreated(Guid assignmentId, Guid courseId, Guid userId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Rendu {SubmissionId} (devoir {AssignmentId}) : version {Number} déposée par {UserId}, en retard = {Late}.")]
    private partial void LogSubmitted(Guid assignmentId, Guid submissionId, int number, Guid userId, bool late);

    [LoggerMessage(Level = LogLevel.Information, Message = "Devoir {AssignmentId} : rendu rouvert ({Students}) par {UserId}.")]
    private partial void LogReopened(Guid assignmentId, string students, Guid userId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Devoir {AssignmentId} : {Count} note(s) publiée(s) par {UserId}.")]
    private partial void LogPublished(Guid assignmentId, int count, Guid userId);
}
