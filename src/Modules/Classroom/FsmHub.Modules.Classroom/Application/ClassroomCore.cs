using FsmHub.Modules.Classroom.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace FsmHub.Modules.Classroom.Application;

internal interface IClassroomDb
{
    DbSet<PilotTeacher> PilotTeachers { get; }
    DbSet<Course> Courses { get; }
    DbSet<CourseTeacher> Teachers { get; }
    DbSet<CourseClass> Classes { get; }
    DbSet<CourseMember> Members { get; }
    DbSet<CoursePost> Posts { get; }
    DbSet<PostComment> Comments { get; }
    DbSet<CommentReport> CommentReports { get; }
    DbSet<Chapter> Chapters { get; }
    DbSet<Material> Materials { get; }
    DbSet<CourseFile> Files { get; }
    DbSet<Assignment> Assignments { get; }
    DbSet<AssignmentAttachment> Attachments { get; }
    DbSet<StudentGroup> Groups { get; }
    DbSet<GroupMember> GroupMembers { get; }
    DbSet<Extension> Extensions { get; }
    DbSet<Submission> Submissions { get; }
    DbSet<SubmissionVersion> Versions { get; }
    DbSet<VersionFile> VersionFiles { get; }
    DbSet<Grade> Grades { get; }
    DbSet<ExportJob> Exports { get; }
    DatabaseFacade Database { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

/// <summary>Réglages (section « Classroom ») : feature flag CLASSROOM_ENABLED, plafond total du stockage.</summary>
public sealed class ClassroomOptions
{
    public const string Section = "Classroom";

    /// <summary>Faux par défaut (production) : toutes les routes répondent 404 feature_disabled.</summary>
    public bool Enabled { get; set; }

    /// <summary>Stockage total (ressources, vidéos, rendus) : alerte à 80 % de ce plafond.</summary>
    public double StorageQuotaGb { get; set; } = 10;
}

/// <summary>Erreur métier renvoyée en Problem Details (code stable).</summary>
internal sealed class ClassroomException(int status, string code, string message) : Exception(message)
{
    public int Status { get; } = status;
    public string Code { get; } = code;

    public static ClassroomException NotFound(string what = "Introuvable.") => new(404, "not_found", what);

    public static ClassroomException Archived() => new(409, "course_archived", "Ce cours est archivé : il est en lecture seule.");
}

/// <summary>L'appelant (relu en base à chaque requête : classe et vérification à jour).</summary>
internal sealed record Caller(Guid UserId, string Role, bool IsVerified, Guid? GroupId, string Name)
{
    public bool IsAdmin => Role == "Admin";
    public bool IsTeacher => Role == "Enseignant";
    public bool IsStudent => Role is "Etudiant" or "Delegue";
}

// ======================= Réponses et requêtes =======================

public sealed record ClassroomMe(bool Enabled, bool IsPilot, bool CanCreate, bool ShowNav, bool IsAdmin);

public sealed record PersonRef(Guid UserId, string Name);

public sealed record ClassRef(Guid Id, string Name);

public sealed record SubjectOption(string Key, string Name);

// MyRole : Proprietaire, CoEnseignant, Etudiant, Ancien (ancien cours : mes rendus et mes notes seulement), Admin.
// ToDo : Étudiant : devoirs à rendre. Enseignant : rendus à noter.
public sealed record CourseSummary(
    Guid Id, string Title, string SubjectName, string Program, int Level, Semester Semester, string AcademicYear,
    CourseStatus Status, string MyRole, IReadOnlyList<string> Teachers, IReadOnlyList<string> Classes, int ToDo);

public sealed record CourseList(IReadOnlyList<CourseSummary> Active, IReadOnlyList<CourseSummary> Archived, IReadOnlyList<CourseSummary> Former);

public sealed record CourseDetail(
    CourseSummary Summary, string? Description, string SubjectKey, string? AccessCode, bool IsTeacher, bool IsOwner, bool CanEdit,
    IReadOnlyList<CourseTeacherDto> TeacherList, IReadOnlyList<ClassRef> ClassList, long? StorageBytes, long StorageQuotaBytes);

public sealed record CourseRequest(
    string Title, string? Description, string SubjectKey, string Program, int Level, Semester Semester, IReadOnlyList<Guid> ClassIds);

public sealed record AdminCourseRequest(Guid TeacherId, CourseRequest Course);

public sealed record CourseTeacherDto(Guid UserId, string Name, TeacherRole Role);

// Origin : Classe (inscription automatique) ou Code (demande acceptée).
public sealed record CourseStudentDto(Guid UserId, string Name, string? ClassName, MemberSource Origin, DateTimeOffset? Since);

public sealed record CoursePeople(
    IReadOnlyList<CourseTeacherDto> Teachers, IReadOnlyList<CourseStudentDto> Students,
    IReadOnlyList<CourseStudentDto> Requests, IReadOnlyList<CourseStudentDto> Removed);

public sealed record UserIdRequest(Guid UserId);

public sealed record JoinCourseRequest(string Code);

public sealed record JoinCourseResult(Guid CourseId, string Title, MemberStatus Status);

public sealed record PilotTeacherDto(Guid UserId, string Name, DateTimeOffset AddedAt, int CourseCount);

public sealed record TeacherOption(Guid UserId, string Name, bool IsPilot);

public sealed record CourseFileDto(Guid Id, string Name, FileKind Kind, long SizeBytes, string Sha256, bool Kept, bool Previewable);

public sealed record CourseFileUrl(string Url, string FileName, DateTimeOffset ExpiresAt);

public sealed record CoursePostRequest(string Body);

public sealed record CourseCommentRequest(string Body, Guid? ParentId);

public sealed record CourseReportRequest(ReportReason Reason);

// Body : Null pour un commentaire masqué (sauf pour les enseignants du cours).
public sealed record CourseCommentDto(
    Guid Id, Guid? ParentId, PersonRef Author, bool AuthorIsTeacher, string? Body, CourseCommentStatus Status, DateTimeOffset CreatedAt,
    bool CanDelete, bool CanReport, bool ReportedByMe);

public sealed record CoursePostDto(
    Guid Id, PersonRef Author, string Body, DateTimeOffset CreatedAt, DateTimeOffset? EditedAt, bool CanEdit, bool CanComment,
    IReadOnlyList<CourseCommentDto> Comments);

public sealed record ChapterRequest(string Title);

public sealed record MaterialRequest(Guid ChapterId, MaterialKind Kind, string Title, string? Body, string? Url, Guid? FileId);

public sealed record OrderRequest(IReadOnlyList<Guid> Ids);

public sealed record MaterialDto(Guid Id, Guid ChapterId, MaterialKind Kind, string Title, string? Body, string? Url, CourseFileDto? File, DateTimeOffset CreatedAt);

public sealed record ChapterDto(Guid Id, string Title, int Position, IReadOnlyList<MaterialDto> Materials);

// Due : Date limite en heure de Tunis, « 2026-12-01T23:59:59 » (secondes facultatives).
// GroupsLock : Formation par les étudiants : date de verrouillage des groupes (heure de Tunis).
public sealed record AssignmentRequest(
    string Title, string Statement, string Due, decimal MaxPoints, SubmissionMode Mode, int? GroupMin, int? GroupMax,
    GroupFormation? Formation, string? GroupsLock, LatePolicy LatePolicy, bool ShowAverage, IReadOnlyList<Guid>? AttachmentIds);

// MyDueAt : Date limite applicable à l'appelant (prolongation comprise).
// MyStatus : Étudiant seulement.
// Submitted : Enseignant : rendus reçus.
// Expected : Enseignant : rendus attendus (étudiants ou groupes).
// ToGrade : Enseignant : rendus sans note.
public sealed record AssignmentSummary(
    Guid Id, Guid CourseId, string CourseTitle, string Title, DateTimeOffset DueAt, DateTimeOffset MyDueAt, decimal MaxPoints,
    SubmissionMode Mode, LatePolicy LatePolicy, SubmissionStatus? MyStatus, int? Submitted, int? Expected, int? ToGrade);

public sealed record AssignmentDetail(
    AssignmentSummary Summary, string Statement, IReadOnlyList<CourseFileDto> Attachments, GroupFormation Formation, int GroupMin,
    int GroupMax, DateTimeOffset? GroupsLockAt, bool ShowAverage, bool IsTeacher, bool CanEdit);

public sealed record GroupPersonDto(Guid UserId, string Name);

public sealed record StudentGroupDto(
    Guid Id, string Name, IReadOnlyList<GroupPersonDto> Members, IReadOnlyList<GroupPersonDto> Invited, bool Mine, bool Full);

// MyInvitations : Étudiant : groupes qui m'ont invité.
public sealed record GroupsView(
    IReadOnlyList<StudentGroupDto> Groups, IReadOnlyList<GroupPersonDto> WithoutGroup, bool Locked, bool StudentsCanEdit,
    IReadOnlyList<StudentGroupDto> MyInvitations);

// MemberIds : Enseignant : membres du groupe.
public sealed record CreateGroupRequest(string? Name, IReadOnlyList<Guid>? MemberIds);

public sealed record GroupMembersRequest(IReadOnlyList<Guid> UserIds);

public sealed record ExtensionRequest(Guid? UserId, Guid? GroupId, string Due);

public sealed record ExtensionDto(Guid Id, Guid? UserId, Guid? GroupId, string Name, DateTimeOffset DueAt);

// Late : En retard par rapport à la date limite actuelle (recalculé si elle change).
public sealed record VersionDto(
    Guid Id, int Number, PersonRef SubmittedBy, DateTimeOffset SubmittedAt, DateTimeOffset DueAtSnapshot, bool Late, bool Current,
    IReadOnlyList<CourseFileDto> Files);

// Average : Moyenne des notes publiées, seulement si l'enseignant l'affiche (et à partir de 3 notes).
public sealed record GradeView(decimal? Points, decimal MaxPoints, string? Comment, DateTimeOffset? PublishedAt, decimal? Average);

public sealed record MySubmission(
    SubmissionStatus Status, DateTimeOffset EffectiveDue, bool CanSubmit, string? CannotSubmitReason, Guid? SubmissionId,
    IReadOnlyList<VersionDto> Versions, GradeView? Grade, StudentGroupDto? Group, bool ReadOnly);

public sealed record SubmitRequest(IReadOnlyList<Guid> FileIds);

public sealed record GradeRowDto(Guid UserId, string Name, decimal? Points, string? Comment, GradeStatus? Status, bool LeftCourse);

// Key : Identifiant de l'étudiant (individuel) ou du groupe.
public sealed record SubmissionRow(
    Guid Key, Guid? UserId, Guid? GroupId, string Name, string? ClassName, SubmissionStatus Status, DateTimeOffset EffectiveDue,
    DateTimeOffset? LastSubmittedAt, int VersionCount, Guid? SubmissionId, bool LeftCourse, IReadOnlyList<GradeRowDto> Grades);

public sealed record SubmissionTable(
    AssignmentDetail Assignment, IReadOnlyList<SubmissionRow> Rows, IReadOnlyList<ExtensionDto> Extensions, decimal? Average,
    int Published, int Drafts);

public sealed record SubmissionView(SubmissionRow Row, IReadOnlyList<VersionDto> Versions);

public sealed record GradeRequest(decimal? Points, string? Comment);

// UserIds : Null : toutes les notes en brouillon.
public sealed record PublishGradesRequest(IReadOnlyList<Guid>? UserIds);

public sealed record PublishResult(int Published);

// UserId ou GroupId : rendu à rouvrir (la note publiée repasse en brouillon).
public sealed record ReopenRequest(Guid? UserId, Guid? GroupId);

public sealed record ExportDto(Guid Id, ExportStatus Status, int FileCount, long SizeBytes, string? Url, DateTimeOffset ExpiresAt, string? Error);

public sealed record StorageArea(string Area, long Bytes);

public sealed record CourseStorage(Guid CourseId, string Title, long Bytes, double Ratio);

public sealed record StorageReport(long TotalBytes, long QuotaBytes, double Ratio, bool Alert, IReadOnlyList<StorageArea> Areas, IReadOnlyList<CourseStorage> Courses);
