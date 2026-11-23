using System.Globalization;
using FsmHub.Modules.Classroom.Domain;
using FsmHub.Modules.Groups.Contracts;
using FsmHub.Modules.Identity.Contracts;
using FsmHub.Modules.Notifications.Contracts;
using FsmHub.Modules.Timetable.Contracts;
using FsmHub.SharedKernel.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FsmHub.Modules.Classroom.Application;

/// <summary>Cours : création (enseignants pilotes), co-enseignants, participants, code d'accès, archivage, administration.</summary>
internal sealed partial class CourseService(
    IClassroomDb db,
    ClassroomAccess access,
    AssignmentService assignments,
    ISubjectCatalog subjects,
    IGroupLookup groups,
    IUserDirectory users,
    INotifier notifier,
    IEnumerable<IStorageUsage> storageAreas,
    IOptions<ClassroomOptions> options,
    TimeProvider clock,
    ILogger<CourseService> logger)
{
    // ======================= Moi =======================

    /// <summary>
    /// Onglet « Cours » et carte « À rendre bientôt » : un étudiant inscrit à au moins un cours (ou ancien inscrit),
    /// un enseignant pilote ou qui a déjà un cours, l'administration.
    /// </summary>
    public async Task<ClassroomMe> MeAsync(Caller caller, CancellationToken ct)
    {
        if (!options.Value.Enabled)
        {
            return new ClassroomMe(false, false, false, false, caller.IsAdmin);
        }

        var pilot = caller.IsTeacher && await access.IsPilotAsync(caller.UserId, ct);
        bool show;
        if (caller.IsAdmin)
        {
            show = true;
        }
        else if (caller.IsTeacher)
        {
            show = pilot || await db.Teachers.AnyAsync(t => t.UserId == caller.UserId, ct);
        }
        else
        {
            show = (await access.EnrolledCourseIdsAsync(caller, ct)).Count > 0 || (await access.FormerCourseIdsAsync(caller.UserId, ct)).Count > 0;
        }

        return new ClassroomMe(true, pilot, caller.IsAdmin || pilot, show, caller.IsAdmin);
    }

    // ======================= Liste et détail =======================

    public async Task<CourseList> ListAsync(Caller caller, CancellationToken ct)
    {
        Dictionary<Guid, string> roles;
        if (caller.IsAdmin)
        {
            roles = await db.Courses.Select(c => c.Id).ToDictionaryAsync(id => id, _ => "Admin", ct);
        }
        else if (caller.IsTeacher)
        {
            roles = await db.Teachers.Where(t => t.UserId == caller.UserId).ToDictionaryAsync(t => t.CourseId, t => t.Role.ToString(), ct);
        }
        else
        {
            var enrolled = await access.EnrolledCourseIdsAsync(caller, ct);
            roles = enrolled.ToDictionary(id => id, _ => "Etudiant");
            foreach (var id in await access.FormerCourseIdsAsync(caller.UserId, ct))
            {
                roles.TryAdd(id, "Ancien");
            }
        }

        var summaries = await SummariesAsync(caller, roles, ct);
        return new CourseList(
            summaries.Where(s => s.Status == CourseStatus.Actif && s.MyRole != "Ancien").ToList(),
            summaries.Where(s => s.Status == CourseStatus.Archive && s.MyRole != "Ancien").ToList(),
            summaries.Where(s => s.MyRole == "Ancien").ToList());
    }

    private async Task<List<CourseSummary>> SummariesAsync(Caller caller, IReadOnlyDictionary<Guid, string> roles, CancellationToken ct)
    {
        var ids = roles.Keys.ToList();
        var courses = await db.Courses.AsNoTracking().Where(c => ids.Contains(c.Id)).ToListAsync(ct);
        var teachers = await db.Teachers.AsNoTracking().Where(t => ids.Contains(t.CourseId)).ToListAsync(ct);
        var classes = await db.Classes.AsNoTracking().Where(c => ids.Contains(c.CourseId)).ToListAsync(ct);
        var names = await users.FindManyAsync(teachers.Select(t => t.UserId).Distinct(), ct);
        var groupInfo = await groups.FindManyAsync(classes.Select(c => c.GroupId).Distinct(), ct);
        var todo = await assignments.ToDoCountsAsync(caller, roles, ct);
        return courses
            .OrderBy(c => c.Status).ThenByDescending(c => c.AcademicYear).ThenBy(c => c.Semester).ThenBy(c => c.Title, StringComparer.Create(CultureInfo.GetCultureInfo("fr-FR"), true))
            .Select(c => new CourseSummary(c.Id, c.Title, c.SubjectName, c.Program, c.Level, c.Semester, c.AcademicYear, c.Status, roles[c.Id],
                teachers.Where(t => t.CourseId == c.Id).OrderBy(t => t.Role).Select(t => names.TryGetValue(t.UserId, out var u) ? $"{u.FirstName} {u.LastName}" : "?").ToList(),
                classes.Where(x => x.CourseId == c.Id).Select(x => groupInfo.TryGetValue(x.GroupId, out var g) ? g.FullName : "?").Order().ToList(),
                todo.GetValueOrDefault(c.Id)))
            .ToList();
    }

    public async Task<CourseDetail> GetAsync(Caller caller, Guid id, CancellationToken ct)
    {
        var (course, role) = await LoadAsync(caller, id, ct);
        if (role == CourseRole.Aucun)
        {
            throw ClassroomException.NotFound("Cours introuvable.");
        }

        var roleName = role switch
        {
            CourseRole.Admin => "Admin",
            CourseRole.Proprietaire => "Proprietaire",
            CourseRole.CoEnseignant => "CoEnseignant",
            CourseRole.Etudiant => "Etudiant",
            _ => "Ancien",
        };
        var summary = (await SummariesAsync(caller, new Dictionary<Guid, string> { [id] = roleName }, ct)).Single();
        var teacherRows = await db.Teachers.AsNoTracking().Where(t => t.CourseId == id).OrderBy(t => t.Role).ThenBy(t => t.AddedAt).ToListAsync(ct);
        var names = await users.FindManyAsync(teacherRows.Select(t => t.UserId), ct);
        var classIds = await db.Classes.AsNoTracking().Where(c => c.CourseId == id).Select(c => c.GroupId).ToListAsync(ct);
        var groupInfo = await groups.FindManyAsync(classIds, ct);
        var isTeacher = role.IsTeacher();
        return new CourseDetail(summary, role == CourseRole.Ancien ? null : course.Description, course.SubjectKey, isTeacher ? course.AccessCode : null,
            isTeacher, role is CourseRole.Proprietaire or CourseRole.Admin, isTeacher && course.Status == CourseStatus.Actif,
            teacherRows.Select(t => new CourseTeacherDto(t.UserId, names.TryGetValue(t.UserId, out var u) ? $"{u.FirstName} {u.LastName}" : "?", t.Role)).ToList(),
            classIds.Select(g => new ClassRef(g, groupInfo.TryGetValue(g, out var info) ? info.FullName : "?")).OrderBy(c => c.Name).ToList(),
            isTeacher ? course.StorageBytes : null, ClassroomRules.CourseQuotaBytes);
    }

    public async Task<IReadOnlyList<SubjectOption>> SubjectsAsync(string program, int level, CancellationToken ct) =>
        (await subjects.GetSubjectsAsync(program, level, ct)).Select(s => new SubjectOption(s.Key, s.Name)).ToList();

    // ======================= Création et modification =======================

    public async Task<CourseDetail> CreateAsync(Caller caller, CourseRequest request, CancellationToken ct)
    {
        if (!caller.IsTeacher || !await access.IsPilotAsync(caller.UserId, ct))
        {
            throw new ClassroomException(403, "not_pilot", "Pendant la phase pilote, seuls les enseignants autorisés par l'administration créent des cours.");
        }

        var id = await CreateForAsync(caller.UserId, request, ct);
        return await GetAsync(caller, id, ct);
    }

    /// <summary>L'administration crée un cours pour un enseignant (qui en devient le propriétaire).</summary>
    public async Task<CourseDetail> CreateForTeacherAsync(Caller admin, AdminCourseRequest request, CancellationToken ct)
    {
        var teacher = await users.FindAsync(request.TeacherId, ct);
        if (teacher is not { Role: "Enseignant", IsActive: true })
        {
            throw new ClassroomException(400, "not_a_teacher", "Choisis un compte enseignant actif.");
        }

        var id = await CreateForAsync(teacher.Id, request.Course, ct);
        LogCreatedByAdmin(id, admin.UserId, teacher.Id);
        return await GetAsync(admin, id, ct);
    }

    private async Task<Guid> CreateForAsync(Guid ownerId, CourseRequest request, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var course = new Course
        {
            Id = Guid.CreateVersion7(now),
            AccessCode = await UniqueCodeAsync(ct),
            Status = CourseStatus.Actif,
            AcademicYear = ClassroomRules.AcademicYearOf(now),
            CreatedBy = ownerId,
            CreatedAt = now,
        };
        await ApplyAsync(course, request, ct);
        db.Courses.Add(course);
        db.Teachers.Add(new CourseTeacher { CourseId = course.Id, UserId = ownerId, Role = TeacherRole.Proprietaire, AddedAt = now });
        await db.SaveChangesAsync(ct);
        LogCreated(course.Id, ownerId);
        return course.Id;
    }

    public async Task<CourseDetail> UpdateAsync(Caller caller, Guid id, CourseRequest request, CancellationToken ct)
    {
        var course = await EditableAsync(caller, id, ct);
        await ApplyAsync(course, request, ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(caller, id, ct);
    }

    private async Task ApplyAsync(Course course, CourseRequest r, CancellationToken ct)
    {
        var title = r.Title?.Trim() ?? string.Empty;
        if (title.Length is < 3 or > ClassroomRules.TitleMax)
        {
            throw new ClassroomException(400, "invalid_title", $"Le titre doit faire entre 3 et {ClassroomRules.TitleMax} caractères.");
        }

        var description = string.IsNullOrWhiteSpace(r.Description) ? null : r.Description.Trim();
        if (description?.Length > ClassroomRules.DescriptionMax)
        {
            throw new ClassroomException(400, "description_too_long", $"{ClassroomRules.DescriptionMax} caractères au plus.");
        }

        var program = r.Program?.Trim().ToUpperInvariant() ?? string.Empty;
        if (program.Length == 0 || r.Level is < 1 or > 8)
        {
            throw new ClassroomException(400, "invalid_program", "Choisis la filière et le niveau.");
        }

        var subject = (await subjects.GetSubjectsAsync(program, r.Level, ct)).FirstOrDefault(s => s.Key == r.SubjectKey)
            ?? throw new ClassroomException(400, "unknown_subject", "Choisis une matière de l'emploi du temps de cette filière et de ce niveau.");

        var classIds = (r.ClassIds ?? []).Distinct().ToList();
        if (classIds.Count == 0)
        {
            throw new ClassroomException(400, "no_class", "Choisis au moins une classe.");
        }

        var found = await groups.FindManyAsync(classIds, ct);
        if (classIds.Any(c => !found.TryGetValue(c, out var g) || !g.IsSelectable))
        {
            throw new ClassroomException(400, "unknown_class", "Une des classes choisies n'existe plus. Recharge la page.");
        }

        course.Title = title;
        course.Description = description;
        course.Program = program;
        course.Level = r.Level;
        course.SubjectKey = subject.Key;
        course.SubjectName = subject.Name;
        course.Semester = r.Semester;
        course.UpdatedAt = clock.GetUtcNow();

        var current = await db.Classes.Where(c => c.CourseId == course.Id).ToListAsync(ct);
        db.Classes.RemoveRange(current.Where(c => !classIds.Contains(c.GroupId)));
        foreach (var g in classIds.Where(g => current.All(c => c.GroupId != g)))
        {
            db.Classes.Add(new CourseClass { CourseId = course.Id, GroupId = g });
        }
    }

    private async Task<string> UniqueCodeAsync(CancellationToken ct)
    {
        while (true)
        {
            var code = ClassroomRules.NewAccessCode();
            if (!await db.Courses.AnyAsync(c => c.AccessCode == code, ct))
            {
                return code;
            }
        }
    }

    public async Task<CourseDetail> RegenerateCodeAsync(Caller caller, Guid id, CancellationToken ct)
    {
        var course = await EditableAsync(caller, id, ct);
        course.AccessCode = await UniqueCodeAsync(ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(caller, id, ct);
    }

    // ======================= Archivage =======================

    /// <summary>Fin de semestre : lecture seule (toujours consultable), rappels annulés. Propriétaire et administration.</summary>
    public async Task<CourseDetail> ArchiveAsync(Caller caller, Guid id, bool archive, CancellationToken ct)
    {
        var (course, role) = await LoadAsync(caller, id, ct);
        if (role is not (CourseRole.Proprietaire or CourseRole.Admin))
        {
            throw new ClassroomException(403, "owner_only", "Seul le propriétaire du cours (ou l'administration) peut l'archiver ou le désarchiver.");
        }

        var now = clock.GetUtcNow();
        course.Status = archive ? CourseStatus.Archive : CourseStatus.Actif;
        course.ArchivedAt = archive ? now : null;
        course.UpdatedAt = now;
        await db.SaveChangesAsync(ct);
        await assignments.RescheduleAllAsync(course, ct);
        LogArchived(id, archive, caller.UserId);
        return await GetAsync(caller, id, ct);
    }

    // ======================= Enseignants =======================

    public async Task<IReadOnlyList<TeacherOption>> TeacherOptionsAsync(string? q, CancellationToken ct)
    {
        var text = q?.Trim() ?? string.Empty;
        if (text.Length < 2)
        {
            return [];
        }

        var found = (await users.SearchAsync(text, 50, ct)).Where(u => u.Role == "Enseignant" && u.IsActive).Take(20).ToList();
        var ids = found.Select(u => u.Id).ToList();
        var pilots = await db.PilotTeachers.Where(p => ids.Contains(p.UserId)).Select(p => p.UserId).ToListAsync(ct);
        return found.Select(u => new TeacherOption(u.Id, $"{u.FirstName} {u.LastName}", pilots.Contains(u.Id))).ToList();
    }

    /// <summary>Co-enseignant : comptes Enseignant uniquement. Propriétaire et administration.</summary>
    public async Task<CourseDetail> AddTeacherAsync(Caller caller, Guid id, Guid userId, CancellationToken ct)
    {
        var (course, role) = await LoadAsync(caller, id, ct);
        RequireOwner(role);
        RequireActive(course);
        var teacher = await users.FindAsync(userId, ct);
        if (teacher is not { Role: "Enseignant", IsActive: true })
        {
            throw new ClassroomException(400, "not_a_teacher", "Seuls les comptes enseignants peuvent être co-enseignants.");
        }

        if (!await db.Teachers.AnyAsync(t => t.CourseId == id && t.UserId == userId, ct))
        {
            db.Teachers.Add(new CourseTeacher { CourseId = id, UserId = userId, Role = TeacherRole.CoEnseignant, AddedAt = clock.GetUtcNow() });
            await db.SaveChangesAsync(ct);
        }

        return await GetAsync(caller, id, ct);
    }

    /// <summary>Retrait d'un co-enseignant (par le propriétaire, l'administration, ou lui-même) : plus aucun accès.</summary>
    public async Task RemoveTeacherAsync(Caller caller, Guid id, Guid userId, CancellationToken ct)
    {
        var (_, role) = await LoadAsync(caller, id, ct);
        if (role is not (CourseRole.Proprietaire or CourseRole.Admin) && !(role == CourseRole.CoEnseignant && userId == caller.UserId))
        {
            throw new ClassroomException(403, "owner_only", "Seul le propriétaire du cours peut retirer un co-enseignant.");
        }

        var row = await db.Teachers.FirstOrDefaultAsync(t => t.CourseId == id && t.UserId == userId, ct) ?? throw ClassroomException.NotFound();
        if (row.Role == TeacherRole.Proprietaire)
        {
            throw new ClassroomException(409, "owner_stays", "Le propriétaire du cours ne peut pas être retiré.");
        }

        db.Teachers.Remove(row);
        await db.SaveChangesAsync(ct);
    }

    // ======================= Participants =======================

    public async Task<CoursePeople> PeopleAsync(Caller caller, Guid id, CancellationToken ct)
    {
        var (_, role) = await LoadAsync(caller, id, ct);
        RequireTeacher(role);
        var teacherRows = await db.Teachers.AsNoTracking().Where(t => t.CourseId == id).OrderBy(t => t.Role).ToListAsync(ct);
        var students = await access.StudentIdsAsync(id, ct);
        var members = await db.Members.AsNoTracking().Where(m => m.CourseId == id).ToListAsync(ct);
        var everyone = students.Concat(members.Select(m => m.UserId)).Concat(teacherRows.Select(t => t.UserId)).Distinct().ToList();
        var people = await users.FindManyAsync(everyone, ct);
        var groupInfo = await groups.FindManyAsync(people.Values.Where(u => u.GroupId is not null).Select(u => u.GroupId!.Value).Distinct(), ct);

        string Name(Guid u) => people.TryGetValue(u, out var p) ? $"{p.FirstName} {p.LastName}" : "Compte supprimé";
        string? ClassName(Guid u) => people.TryGetValue(u, out var p) && p.GroupId is { } g && groupInfo.TryGetValue(g, out var info) ? info.FullName : null;
        CourseStudentDto Student(Guid u, CourseMember? m) =>
            new(u, Name(u), ClassName(u), m?.Source ?? MemberSource.Classe, m?.DecidedAt ?? m?.CreatedAt);

        var byUser = members.ToDictionary(m => m.UserId);
        var collator = StringComparer.Create(CultureInfo.GetCultureInfo("fr-FR"), true);
        return new CoursePeople(
            teacherRows.Select(t => new CourseTeacherDto(t.UserId, Name(t.UserId), t.Role)).ToList(),
            students.Select(u => Student(u, byUser.GetValueOrDefault(u))).OrderBy(s => s.ClassName).ThenBy(s => s.Name, collator).ToList(),
            members.Where(m => m.Status == MemberStatus.Demande).OrderBy(m => m.CreatedAt).Select(m => Student(m.UserId, m)).ToList(),
            members.Where(m => m.Status == MemberStatus.Retire).Select(m => Student(m.UserId, m)).OrderBy(s => s.Name, collator).ToList());
    }

    /// <summary>Exception (redoublant, autre classe) : demande avec le code d'accès, validée par un enseignant.</summary>
    public async Task<JoinCourseResult> JoinAsync(Caller caller, JoinCourseRequest request, CancellationToken ct)
    {
        if (!caller.IsStudent || !caller.IsVerified)
        {
            throw new ClassroomException(403, "students_only", "Le code d'accès est réservé aux étudiants vérifiés.");
        }

        var code = (request.Code ?? string.Empty).Trim().ToUpperInvariant().Replace(" ", string.Empty, StringComparison.Ordinal);
        var course = await db.Courses.FirstOrDefaultAsync(c => c.AccessCode == code, ct)
            ?? throw new ClassroomException(404, "unknown_code", "Code d'accès inconnu. Vérifie-le auprès de ton enseignant.");
        RequireActive(course);
        if (await access.IsEnrolledAsync(course.Id, caller, ct))
        {
            throw new ClassroomException(409, "already_enrolled", "Tu es déjà inscrit à ce cours.");
        }

        var now = clock.GetUtcNow();
        var member = await db.Members.FirstOrDefaultAsync(m => m.CourseId == course.Id && m.UserId == caller.UserId, ct);
        if (member?.Status == MemberStatus.Retire)
        {
            throw new ClassroomException(403, "removed_from_course", "Un enseignant t'a retiré de ce cours : contacte-le directement.");
        }

        if (member is null)
        {
            member = new CourseMember { CourseId = course.Id, UserId = caller.UserId, Source = MemberSource.Code, CreatedAt = now };
            db.Members.Add(member);
        }

        if (member.Status != MemberStatus.Demande || member.DecidedAt is not null)
        {
            member.Status = MemberStatus.Demande;
            member.Source = MemberSource.Code;
            member.CreatedAt = now;
            member.DecidedAt = null;
            member.DecidedBy = null;
        }

        await db.SaveChangesAsync(ct);
        var teacherIds = await db.Teachers.Where(t => t.CourseId == course.Id).Select(t => t.UserId).ToListAsync(ct);
        await ClassroomNotifications.JoinRequestAsync(notifier, course, teacherIds, caller.UserId, ct);
        return new JoinCourseResult(course.Id, course.Title, member.Status);
    }

    public async Task<CoursePeople> DecideRequestAsync(Caller caller, Guid id, Guid userId, bool accept, CancellationToken ct)
    {
        var (course, role) = await LoadAsync(caller, id, ct);
        RequireTeacher(role);
        RequireActive(course);
        var member = await db.Members.FirstOrDefaultAsync(m => m.CourseId == id && m.UserId == userId && m.Status == MemberStatus.Demande, ct)
            ?? throw ClassroomException.NotFound("Demande introuvable.");
        member.Status = accept ? MemberStatus.Accepte : MemberStatus.Refuse;
        member.DecidedAt = clock.GetUtcNow();
        member.DecidedBy = caller.UserId;
        await db.SaveChangesAsync(ct);
        if (accept)
        {
            await ClassroomNotifications.CourseAddedAsync(notifier, course, userId, caller.UserId, ct);
        }

        return await PeopleAsync(caller, id, ct);
    }

    /// <summary>Retirer un étudiant : il perd l'accès au cours ; ses rendus et ses notes restent visibles par les enseignants.</summary>
    public async Task<CoursePeople> RemoveStudentAsync(Caller caller, Guid id, Guid userId, CancellationToken ct)
    {
        var (_, role) = await LoadAsync(caller, id, ct);
        RequireTeacher(role);
        var member = await db.Members.FirstOrDefaultAsync(m => m.CourseId == id && m.UserId == userId, ct);
        if (member is null)
        {
            member = new CourseMember { CourseId = id, UserId = userId, Source = MemberSource.Classe, CreatedAt = clock.GetUtcNow() };
            db.Members.Add(member);
        }

        member.Status = MemberStatus.Retire;
        member.DecidedAt = clock.GetUtcNow();
        member.DecidedBy = caller.UserId;
        await db.SaveChangesAsync(ct);
        LogStudentRemoved(id, userId, caller.UserId);
        return await PeopleAsync(caller, id, ct);
    }

    public async Task<CoursePeople> RestoreStudentAsync(Caller caller, Guid id, Guid userId, CancellationToken ct)
    {
        var (_, role) = await LoadAsync(caller, id, ct);
        RequireTeacher(role);
        var member = await db.Members.FirstOrDefaultAsync(m => m.CourseId == id && m.UserId == userId && m.Status == MemberStatus.Retire, ct)
            ?? throw ClassroomException.NotFound();
        if (member.Source == MemberSource.Code)
        {
            member.Status = MemberStatus.Accepte;
            member.DecidedAt = clock.GetUtcNow();
            member.DecidedBy = caller.UserId;
        }
        else
        {
            db.Members.Remove(member);
        }

        await db.SaveChangesAsync(ct);
        return await PeopleAsync(caller, id, ct);
    }

    // ======================= Administration =======================

    public async Task<IReadOnlyList<PilotTeacherDto>> PilotsAsync(CancellationToken ct)
    {
        var pilots = await db.PilotTeachers.AsNoTracking().OrderBy(p => p.AddedAt).ToListAsync(ct);
        var ids = pilots.Select(p => p.UserId).ToList();
        var names = await users.FindManyAsync(ids, ct);
        var counts = await db.Teachers.Where(t => ids.Contains(t.UserId)).GroupBy(t => t.UserId).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        return pilots.Select(p => new PilotTeacherDto(p.UserId, names.TryGetValue(p.UserId, out var u) ? $"{u.FirstName} {u.LastName}" : "?", p.AddedAt,
            counts.FirstOrDefault(c => c.Key == p.UserId)?.Count ?? 0)).ToList();
    }

    public async Task<IReadOnlyList<PilotTeacherDto>> AddPilotAsync(Caller admin, Guid userId, CancellationToken ct)
    {
        var teacher = await users.FindAsync(userId, ct);
        if (teacher is not { Role: "Enseignant", IsActive: true })
        {
            throw new ClassroomException(400, "not_a_teacher", "Seuls les comptes enseignants actifs peuvent participer au pilote.");
        }

        if (!await db.PilotTeachers.AnyAsync(p => p.UserId == userId, ct))
        {
            db.PilotTeachers.Add(new PilotTeacher { UserId = userId, AddedBy = admin.UserId, AddedAt = clock.GetUtcNow() });
            await db.SaveChangesAsync(ct);
        }

        return await PilotsAsync(ct);
    }

    /// <summary>Retire l'autorisation de créer des cours (les cours existants restent).</summary>
    public async Task<IReadOnlyList<PilotTeacherDto>> RemovePilotAsync(Guid userId, CancellationToken ct)
    {
        await db.PilotTeachers.Where(p => p.UserId == userId).ExecuteDeleteAsync(ct);
        return await PilotsAsync(ct);
    }

    public async Task<StorageReport> StorageAsync(CancellationToken ct)
    {
        var areas = new List<StorageArea>();
        foreach (var area in storageAreas)
        {
            areas.Add(new StorageArea(area.Area, await area.BytesAsync(ct)));
        }

        var total = areas.Sum(a => a.Bytes);
        var quota = (long)(options.Value.StorageQuotaGb * 1024 * 1024 * 1024);
        var courses = await db.Courses.AsNoTracking().Where(c => c.StorageBytes > 0).OrderByDescending(c => c.StorageBytes).Take(50)
            .Select(c => new { c.Id, c.Title, c.StorageBytes }).ToListAsync(ct);
        var ratio = quota > 0 ? (double)total / quota : 0;
        return new StorageReport(total, quota, ratio, ratio >= ClassroomRules.AlertRatio, areas.OrderByDescending(a => a.Bytes).ToList(),
            courses.Select(c => new CourseStorage(c.Id, c.Title, c.StorageBytes, (double)c.StorageBytes / ClassroomRules.CourseQuotaBytes)).ToList());
    }

    // ======================= Aides =======================

    private async Task<(Course Course, CourseRole Role)> LoadAsync(Caller caller, Guid id, CancellationToken ct)
    {
        var course = await db.Courses.FirstOrDefaultAsync(c => c.Id == id, ct) ?? throw ClassroomException.NotFound("Cours introuvable.");
        var role = await access.RoleAsync(id, caller, ct);
        if (role == CourseRole.Aucun)
        {
            throw ClassroomException.NotFound("Cours introuvable.");
        }

        return (course, role);
    }

    private async Task<Course> EditableAsync(Caller caller, Guid id, CancellationToken ct)
    {
        var (course, role) = await LoadAsync(caller, id, ct);
        RequireTeacher(role);
        RequireActive(course);
        return course;
    }

    private static void RequireTeacher(CourseRole role)
    {
        if (!role.IsTeacher())
        {
            throw role == CourseRole.Aucun ? ClassroomException.NotFound("Cours introuvable.") : new ClassroomException(403, "teachers_only", "Réservé aux enseignants du cours.");
        }
    }

    private static void RequireOwner(CourseRole role)
    {
        if (role is not (CourseRole.Proprietaire or CourseRole.Admin))
        {
            throw new ClassroomException(403, "owner_only", "Réservé au propriétaire du cours.");
        }
    }

    private static void RequireActive(Course course)
    {
        if (course.Status == CourseStatus.Archive)
        {
            throw ClassroomException.Archived();
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Cours {CourseId} créé (propriétaire {OwnerId}).")]
    private partial void LogCreated(Guid courseId, Guid ownerId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Cours {CourseId} créé par l'administration ({AdminId}) pour l'enseignant {TeacherId}.")]
    private partial void LogCreatedByAdmin(Guid courseId, Guid adminId, Guid teacherId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Cours {CourseId} : archivé = {Archived} par {UserId}.")]
    private partial void LogArchived(Guid courseId, bool archived, Guid userId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Cours {CourseId} : étudiant {StudentId} retiré par {TeacherId}.")]
    private partial void LogStudentRemoved(Guid courseId, Guid studentId, Guid teacherId);
}
