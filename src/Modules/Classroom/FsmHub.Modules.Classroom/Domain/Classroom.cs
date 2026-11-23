using System.Globalization;
using System.Text;

namespace FsmHub.Modules.Classroom.Domain;

public enum Semester
{
    S1,
    S2,
}

public enum CourseStatus
{
    Actif,
    Archive,
}

public enum TeacherRole
{
    Proprietaire,
    CoEnseignant,
}

/// <summary>Origine d'une exception d'inscription.</summary>
public enum MemberSource
{
    /// <summary>Étudiant d'une classe du cours (ligne créée seulement pour le retirer).</summary>
    Classe,

    /// <summary>Demande avec le code d'accès (redoublant, autre classe).</summary>
    Code,
}

public enum MemberStatus
{
    Demande,
    Accepte,
    Refuse,
    Retire,
}

public enum MaterialKind
{
    Fichier,
    Lien,
    Texte,
}

public enum FilePurpose
{
    Support,
    PieceJointe,
    Rendu,
}

public enum SubmissionMode
{
    Individuel,
    Groupe,
}

public enum GroupFormation
{
    /// <summary>L'enseignant compose les groupes.</summary>
    Enseignant,

    /// <summary>Les étudiants forment leurs groupes avant la date de verrouillage.</summary>
    Etudiants,
}

public enum LatePolicy
{
    Refuses,
    AcceptesEnRetard,
}

public enum GroupMemberStatus
{
    Invite,
    Membre,
}

public enum GradeStatus
{
    Brouillon,
    Publiee,
}

/// <summary>Statut d'un rendu, toujours calculé à la lecture (jamais stocké).</summary>
public enum SubmissionStatus
{
    ARendre,
    Rendu,
    RenduEnRetard,
    NonRendu,
    Note,
}

public enum CourseCommentStatus
{
    Visible,
    Masque,
    Supprime,
}

public enum ExportStatus
{
    EnAttente,
    EnCours,
    Pret,
    Echec,
}

/// <summary>Enseignant autorisé à créer des cours pendant la phase pilote.</summary>
public sealed class PilotTeacher
{
    public Guid UserId { get; set; }
    public Guid AddedBy { get; set; }
    public DateTimeOffset AddedAt { get; set; }
}

public sealed class Course
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string SubjectKey { get; set; } = string.Empty;
    public string SubjectName { get; set; } = string.Empty;
    public string Program { get; set; } = string.Empty;
    public int Level { get; set; }
    public Semester Semester { get; set; }

    /// <summary>Année universitaire, ex : « 2026-2027 ».</summary>
    public string AcademicYear { get; set; } = string.Empty;

    /// <summary>Code d'accès (7 caractères, sans caractères ambigus), régénérable.</summary>
    public string AccessCode { get; set; } = string.Empty;

    public CourseStatus Status { get; set; }

    /// <summary>Octets des fichiers encore stockés (supports, pièces jointes, rendus). Plafond : 2 Go.</summary>
    public long StorageBytes { get; set; }

    public Guid CreatedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? ArchivedAt { get; set; }
}

public sealed class CourseTeacher
{
    public Guid CourseId { get; set; }
    public Guid UserId { get; set; }
    public TeacherRole Role { get; set; }
    public DateTimeOffset AddedAt { get; set; }
}

public sealed class CourseClass
{
    public Guid CourseId { get; set; }
    public Guid GroupId { get; set; }
}

/// <summary>Exceptions à l'inscription par classe : demande par code, retrait par l'enseignant.</summary>
public sealed class CourseMember
{
    public Guid CourseId { get; set; }
    public Guid UserId { get; set; }
    public MemberSource Source { get; set; }
    public MemberStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? DecidedAt { get; set; }
    public Guid? DecidedBy { get; set; }
}

/// <summary>Annonce de l'enseignant dans le flux du cours.</summary>
public sealed class CoursePost
{
    public Guid Id { get; set; }
    public Guid CourseId { get; set; }
    public Guid AuthorId { get; set; }
    public string Body { get; set; } = string.Empty;
    public bool Deleted { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? EditedAt { get; set; }
}

public sealed class PostComment
{
    public Guid Id { get; set; }
    public Guid PostId { get; set; }
    public Guid CourseId { get; set; }
    public Guid AuthorId { get; set; }

    /// <summary>Réponse à un commentaire (un seul niveau).</summary>
    public Guid? ParentId { get; set; }

    public string Body { get; set; } = string.Empty;
    public CourseCommentStatus Status { get; set; }
    public int ReportCount { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class CommentReport
{
    public Guid CommentId { get; set; }
    public Guid ReporterId { get; set; }
    public ReportReason Reason { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class Chapter
{
    public Guid Id { get; set; }
    public Guid CourseId { get; set; }
    public string Title { get; set; } = string.Empty;
    public int Position { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class Material
{
    public Guid Id { get; set; }
    public Guid CourseId { get; set; }
    public Guid ChapterId { get; set; }
    public MaterialKind Kind { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Body { get; set; }
    public string? Url { get; set; }
    public Guid? FileId { get; set; }
    public int Position { get; set; }
    public Guid CreatedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>Fichier d'un cours (support, pièce jointe d'un devoir, rendu). Le SHA-256 est celui du fichier stocké.</summary>
public sealed class CourseFile
{
    public Guid Id { get; set; }
    public Guid CourseId { get; set; }
    public Guid UploadedBy { get; set; }
    public FilePurpose Purpose { get; set; }
    public string StorageKey { get; set; } = string.Empty;
    public FileKind Kind { get; set; }
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public string Sha256 { get; set; } = string.Empty;
    public string OriginalName { get; set; } = string.Empty;

    /// <summary>Rattaché à un support, un devoir ou une version de rendu (sinon supprimé au bout de 24 h).</summary>
    public bool Attached { get; set; }

    /// <summary>Contenu supprimé du stockage (version intermédiaire au-delà de 30 jours) : les métadonnées restent.</summary>
    public bool BlobDeleted { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class Assignment
{
    public Guid Id { get; set; }
    public Guid CourseId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Statement { get; set; } = string.Empty;
    public DateTimeOffset DueAt { get; set; }
    public decimal MaxPoints { get; set; }
    public SubmissionMode Mode { get; set; }
    public int GroupMin { get; set; }
    public int GroupMax { get; set; }
    public GroupFormation Formation { get; set; }
    public DateTimeOffset? GroupsLockAt { get; set; }

    /// <summary>Enseignants prévenus du verrouillage des groupes (liste des étudiants sans groupe).</summary>
    public bool GroupsLockNotified { get; set; }

    public LatePolicy LatePolicy { get; set; }

    /// <summary>Moyenne des notes publiées montrée aux étudiants (non par défaut).</summary>
    public bool ShowAverage { get; set; }

    public bool Deleted { get; set; }
    public Guid CreatedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class AssignmentAttachment
{
    public Guid AssignmentId { get; set; }
    public Guid FileId { get; set; }
    public int Position { get; set; }
}

public sealed class StudentGroup
{
    public Guid Id { get; set; }
    public Guid AssignmentId { get; set; }
    public string Name { get; set; } = string.Empty;
    public Guid CreatedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>Membre (ou invité) d'un groupe. Un membre qui quitte le cours garde sa ligne : le rendu du groupe reste.</summary>
public sealed class GroupMember
{
    public Guid GroupId { get; set; }
    public Guid AssignmentId { get; set; }
    public Guid UserId { get; set; }
    public GroupMemberStatus Status { get; set; }
    public Guid InvitedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>Prolongation pour un étudiant ou un groupe précis.</summary>
public sealed class Extension
{
    public Guid Id { get; set; }
    public Guid AssignmentId { get; set; }
    public Guid? UserId { get; set; }
    public Guid? GroupId { get; set; }
    public DateTimeOffset DueAt { get; set; }
    public Guid GrantedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>Rendu d'un étudiant (mode individuel) ou d'un groupe.</summary>
public sealed class Submission
{
    public Guid Id { get; set; }
    public Guid AssignmentId { get; set; }
    public Guid? UserId { get; set; }
    public Guid? GroupId { get; set; }
    public Guid? CurrentVersionId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>Fichiers des versions intermédiaires supprimés (30 jours après la date limite) ; remis à null à chaque nouvelle version.</summary>
    public DateTimeOffset? IntermediatesPurgedAt { get; set; }
}

/// <summary>Version d'un rendu : jamais modifiée ni supprimée (historique et accusé de réception).</summary>
public sealed class SubmissionVersion
{
    public Guid Id { get; set; }
    public Guid SubmissionId { get; set; }
    public int Number { get; set; }
    public Guid SubmittedBy { get; set; }

    /// <summary>Horodatage du serveur, au moment de l'enregistrement.</summary>
    public DateTimeOffset SubmittedAt { get; set; }

    /// <summary>Date limite applicable au moment du dépôt (accusé de réception).</summary>
    public DateTimeOffset DueAtSnapshot { get; set; }

    public bool LateAtSubmission { get; set; }
}

public sealed class VersionFile
{
    public Guid VersionId { get; set; }
    public Guid FileId { get; set; }
    public int Position { get; set; }
    public string Name { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public string Sha256 { get; set; } = string.Empty;
}

/// <summary>Note d'un étudiant (une par personne, même pour un rendu de groupe : copiée puis ajustable).</summary>
public sealed class Grade
{
    public Guid AssignmentId { get; set; }
    public Guid UserId { get; set; }
    public decimal? Points { get; set; }
    public string? Comment { get; set; }
    public GradeStatus Status { get; set; }
    public Guid GradedBy { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
}

/// <summary>Archive ZIP de tous les rendus d'un devoir, préparée en arrière-plan (gardée 24 h).</summary>
public sealed class ExportJob
{
    public Guid Id { get; set; }
    public Guid AssignmentId { get; set; }
    public Guid RequestedBy { get; set; }
    public ExportStatus Status { get; set; }
    public string? StorageKey { get; set; }
    public long SizeBytes { get; set; }
    public int FileCount { get; set; }
    public string? Error { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
}

/// <summary>Règles du Classroom.</summary>
public static class ClassroomRules
{
    public const long MaxSubmissionFileBytes = 25L * 1024 * 1024;
    public const int MaxFilesPerVersion = 10;
    public const long MaxBytesPerVersion = 50L * 1024 * 1024;
    public const long CourseQuotaBytes = 2L * 1024 * 1024 * 1024;

    /// <summary>Alerte à 80 % (plafond d'un cours, stockage total).</summary>
    public const double AlertRatio = 0.8;

    public const int MaxPhotos = 20;
    public const int DailyUploads = 200;
    public const int TitleMax = 150;
    public const int DescriptionMax = 4000;
    public const int StatementMax = 10000;
    public const int PostMax = 5000;
    public const int CommentMax = 1000;
    public const int GradeCommentMax = 2000;

    /// <summary>Moyenne montrée aux étudiants seulement à partir de 5 notes publiées (sinon on devinerait les notes).</summary>
    public const int MinGradesForAverage = 5;

    public static readonly TimeSpan IntermediateFilesKept = TimeSpan.FromDays(30);
    public static readonly TimeSpan ReminderBefore = TimeSpan.FromHours(24);
    public static readonly TimeSpan ExportLifetime = TimeSpan.FromHours(24);

    public static readonly TimeZoneInfo Tunis =
        TimeZoneInfo.TryFindSystemTimeZoneById("Africa/Tunis", out var zone) ? zone : TimeZoneInfo.Utc;

    private const string CodeAlphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    public static string NewAccessCode() =>
        new(Enumerable.Range(0, 7).Select(_ => CodeAlphabet[System.Security.Cryptography.RandomNumberGenerator.GetInt32(CodeAlphabet.Length)]).ToArray());

    /// <summary>
    /// À l'heure si l'horodatage, tronqué à la seconde, ne dépasse pas la date limite :
    /// 23:59:59,9 est à l'heure pour une date limite à 23:59:59 ; 00:00:00 est en retard.
    /// </summary>
    public static bool OnTime(DateTimeOffset submittedAt, DateTimeOffset dueAt) =>
        TruncateToSecond(submittedAt) <= TruncateToSecond(dueAt);

    public static DateTimeOffset TruncateToSecond(DateTimeOffset value) =>
        new(value.Ticks - (value.Ticks % TimeSpan.TicksPerSecond), value.Offset);

    /// <summary>Statut calculé avec la date limite applicable (prolongation comprise).</summary>
    public static SubmissionStatus StatusOf(DateTimeOffset now, DateTimeOffset effectiveDue, DateTimeOffset? lastSubmittedAt, bool gradePublished)
    {
        if (gradePublished)
        {
            return SubmissionStatus.Note;
        }

        if (lastSubmittedAt is { } at)
        {
            return OnTime(at, effectiveDue) ? SubmissionStatus.Rendu : SubmissionStatus.RenduEnRetard;
        }

        return OnTime(now, effectiveDue) ? SubmissionStatus.ARendre : SubmissionStatus.NonRendu;
    }

    /// <summary>Peut encore déposer : avant la date limite, ou après si les retards sont acceptés.</summary>
    public static bool CanSubmit(DateTimeOffset now, DateTimeOffset effectiveDue, LatePolicy policy) =>
        OnTime(now, effectiveDue) || policy == LatePolicy.AcceptesEnRetard;

    /// <summary>Date et heure saisies en heure de Tunis (« 2026-12-01T23:59:59 », secondes facultatives).</summary>
    public static DateTimeOffset? ParseTunis(string? local)
    {
        if (string.IsNullOrWhiteSpace(local)
            || !DateTime.TryParseExact(local.Trim(), ["yyyy-MM-ddTHH:mm:ss", "yyyy-MM-ddTHH:mm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var value))
        {
            return null;
        }

        var unspecified = DateTime.SpecifyKind(value, DateTimeKind.Unspecified);
        return new DateTimeOffset(unspecified, Tunis.GetUtcOffset(unspecified)).ToUniversalTime();
    }

    public static string FormatTunis(DateTimeOffset value) =>
        TimeZoneInfo.ConvertTime(value, Tunis).ToString("dd/MM/yyyy 'à' HH:mm", CultureInfo.GetCultureInfo("fr-FR"));

    /// <summary>Année universitaire en cours (septembre → août), ex : « 2026-2027 ».</summary>
    public static string AcademicYearOf(DateTimeOffset now)
    {
        var local = TimeZoneInfo.ConvertTime(now, Tunis);
        var start = local.Month >= 9 ? local.Year : local.Year - 1;
        return $"{start}-{start + 1}";
    }
}

/// <summary>Export CSV des notes : séparateur « ; », UTF-8 avec BOM, cellules neutralisées.</summary>
public static class Csv
{
    /// <summary>
    /// Une cellule qui commence par = + - @ (ou tabulation, retour chariot) serait lue comme une formule par Excel :
    /// elle est préfixée d'une apostrophe.
    /// </summary>
    public static string Cell(string? value)
    {
        var v = value ?? string.Empty;
        if (v.Length > 0 && v[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
        {
            v = "'" + v;
        }

        return v.IndexOfAny([';', '"', '\n', '\r']) >= 0 ? $"\"{v.Replace("\"", "\"\"")}\"" : v;
    }

    public static byte[] Build(IEnumerable<IEnumerable<string?>> rows)
    {
        var text = new StringBuilder();
        foreach (var row in rows)
        {
            text.Append(string.Join(';', row.Select(Cell))).Append("\r\n");
        }

        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(text.ToString())];
    }

    public static string Number(decimal? value) => value?.ToString("0.##", CultureInfo.GetCultureInfo("fr-FR")) ?? string.Empty;
}
