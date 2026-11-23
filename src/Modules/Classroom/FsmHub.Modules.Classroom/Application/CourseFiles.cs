using System.Security.Cryptography;
using FsmHub.Modules.Classroom.Domain;
using FsmHub.SharedKernel.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FsmHub.Modules.Classroom.Application;

/// <summary>
/// Fichiers d'un cours. Supports et pièces jointes : règles des ressources (PDF, images, DOCX, PPTX, 20 Mo).
/// Rendus : en plus le ZIP (jamais ouvert ni exécuté), 25 Mo par fichier. Plusieurs photos sont assemblées en un PDF.
/// Le SHA-256 est calculé sur le fichier tel qu'il est stocké : c'est celui de l'accusé de réception.
/// </summary>
internal sealed partial class CourseFiles(
    IClassroomDb db,
    ClassroomAccess access,
    IDocumentProcessor processor,
    IFileStorage storage,
    IFileUrlLimiter urlLimiter,
    TimeProvider clock,
    ILogger<CourseFiles> logger)
{
    public static CourseFileDto ToDto(CourseFile f, string? name = null) =>
        new(f.Id, name ?? f.OriginalName, f.Kind, f.SizeBytes, f.Sha256, !f.BlobDeleted, FileSniffer.IsPreviewable(f.Kind));

    public async Task<CourseFileDto> UploadAsync(Caller caller, Guid courseId, FilePurpose purpose, IReadOnlyList<(string Name, byte[] Content)> files, CancellationToken ct)
    {
        var course = await db.Courses.FirstOrDefaultAsync(c => c.Id == courseId, ct) ?? throw ClassroomException.NotFound("Cours introuvable.");
        var role = await access.RoleAsync(courseId, caller, ct);
        if (purpose == FilePurpose.Rendu ? role != CourseRole.Etudiant : !role.IsTeacher())
        {
            throw role == CourseRole.Aucun
                ? ClassroomException.NotFound("Cours introuvable.")
                : new ClassroomException(403, "upload_not_allowed", purpose == FilePurpose.Rendu ? "Seuls les étudiants inscrits déposent des rendus." : "Réservé aux enseignants du cours.");
        }

        if (course.Status == CourseStatus.Archive)
        {
            throw ClassroomException.Archived();
        }

        if (files.Count == 0)
        {
            throw new ClassroomException(400, "no_file", "Aucun fichier reçu.");
        }

        var maxBytes = purpose == FilePurpose.Rendu ? ClassroomRules.MaxSubmissionFileBytes : FileLimits.MaxFileBytes;
        if (files.Any(f => f.Content.LongLength > maxBytes))
        {
            throw TooLarge(maxBytes);
        }

        var dayStart = clock.GetUtcNow().AddDays(-1);
        if (await db.Files.CountAsync(f => f.UploadedBy == caller.UserId && f.CreatedAt >= dayStart, ct) >= ClassroomRules.DailyUploads)
        {
            throw new ClassroomException(429, "upload_quota", "Trop d'envois en 24 heures. Réessaie plus tard.");
        }

        ProcessedFile processed;
        string name;
        if (files.Count > 1)
        {
            if (files.Count > ClassroomRules.MaxPhotos || files.Any(f => FileSniffer.Detect(f.Content) is not (FileKind.Jpeg or FileKind.Png)))
            {
                throw new ClassroomException(415, "photos_only", $"Plusieurs fichiers à la fois : seulement des photos (JPG, PNG, {ClassroomRules.MaxPhotos} au plus), assemblées en un PDF.");
            }

            processed = processor.PhotosToPdf(files.Select(f => f.Content).ToList());
            name = "photos.pdf";
        }
        else
        {
            var kind = (purpose == FilePurpose.Rendu ? FileSniffer.DetectSubmission(files[0].Content, files[0].Name) : FileSniffer.Detect(files[0].Content))
                ?? throw new ClassroomException(415, "unsupported_file_type", purpose == FilePurpose.Rendu
                    ? "Formats acceptés : PDF, JPG, PNG, DOCX, PPTX et ZIP."
                    : $"Formats acceptés : {FileLimits.AcceptedFormats}.");
            // Un ZIP est stocké tel quel : jamais décompressé, ni inspecté, ni exécuté.
            processed = kind == FileKind.Zip ? new ProcessedFile(files[0].Content, FileKind.Zip, null) : processor.Prepare(files[0].Content, kind);
            name = Path.GetFileName(files[0].Name);
        }

        if (processed.Content.LongLength > maxBytes)
        {
            throw TooLarge(maxBytes);
        }

        if (course.StorageBytes + processed.Content.LongLength > ClassroomRules.CourseQuotaBytes)
        {
            throw new ClassroomException(413, "course_storage_full", "L'espace de ce cours (2 Go) est plein. Les enseignants peuvent supprimer des supports.");
        }

        var now = clock.GetUtcNow();
        var id = Guid.CreateVersion7(now);
        var file = new CourseFile
        {
            Id = id,
            CourseId = courseId,
            UploadedBy = caller.UserId,
            Purpose = purpose,
            Kind = processed.Kind,
            ContentType = FileSniffer.ContentType(processed.Kind),
            SizeBytes = processed.Content.LongLength,
            Sha256 = Convert.ToHexStringLower(SHA256.HashData(processed.Content)),
            OriginalName = Truncate(string.IsNullOrWhiteSpace(name) ? "fichier" + FileSniffer.Extension(processed.Kind) : name, 200),
            StorageKey = $"classroom/{courseId:N}/{now:yyyy/MM}/{id:N}{FileSniffer.Extension(processed.Kind)}",
            CreatedAt = now,
        };
        await storage.UploadAsync(file.StorageKey, new MemoryStream(processed.Content), file.ContentType, ct);
        db.Files.Add(file);
        await db.SaveChangesAsync(ct);
        await db.Courses.Where(c => c.Id == courseId).ExecuteUpdateAsync(s => s.SetProperty(c => c.StorageBytes, c => c.StorageBytes + file.SizeBytes), ct);
        return ToDto(file);
    }

    /// <summary>URL signée (5 min). Un rendu n'est lisible que par les enseignants du cours et par ses auteurs (404 sinon).</summary>
    public async Task<CourseFileUrl> UrlAsync(Caller caller, Guid fileId, bool download, CancellationToken ct)
    {
        var file = await db.Files.AsNoTracking().FirstOrDefaultAsync(f => f.Id == fileId, ct) ?? throw ClassroomException.NotFound("Fichier introuvable.");
        var role = await access.RoleAsync(file.CourseId, caller, ct);
        var allowed = role.IsTeacher() || file.UploadedBy == caller.UserId || file.Purpose switch
        {
            FilePurpose.Rendu => await IsMySubmissionFileAsync(caller.UserId, fileId, ct),
            FilePurpose.Support => role == CourseRole.Etudiant && await db.Materials.AnyAsync(m => m.FileId == fileId, ct),
            _ => role == CourseRole.Etudiant && await db.Attachments.AnyAsync(a => a.FileId == fileId
                && db.Assignments.Any(x => x.Id == a.AssignmentId && !x.Deleted), ct),
        };
        if (!allowed)
        {
            throw ClassroomException.NotFound("Fichier introuvable.");
        }

        if (file.BlobDeleted)
        {
            throw new ClassroomException(410, "file_not_kept", "Fichier non conservé (version intermédiaire) : son empreinte reste dans l'accusé de réception.");
        }

        if (!download && !FileSniffer.IsPreviewable(file.Kind))
        {
            throw new ClassroomException(400, "preview_unavailable", "Aperçu disponible pour les PDF et les images seulement.");
        }

        if (!await urlLimiter.TryAcquireAsync(caller.UserId))
        {
            throw new ClassroomException(429, "file_rate_limited", $"Trop de demandes : au plus {FileLimits.HourlyFileUrls} aperçus ou téléchargements par heure.");
        }

        var url = await storage.GetPresignedDownloadUrlAsync(file.StorageKey, FileLimits.UrlValidity, download ? file.OriginalName : null,
            inline: !download, file.ContentType);
        return new CourseFileUrl(url, file.OriginalName, clock.GetUtcNow() + FileLimits.UrlValidity);
    }

    /// <summary>Fichier d'une version d'un rendu dont l'appelant est l'auteur (individuel) ou membre du groupe.</summary>
    private Task<bool> IsMySubmissionFileAsync(Guid userId, Guid fileId, CancellationToken ct) =>
        (from vf in db.VersionFiles
         join v in db.Versions on vf.VersionId equals v.Id
         join s in db.Submissions on v.SubmissionId equals s.Id
         where vf.FileId == fileId
               && (s.UserId == userId || db.GroupMembers.Any(m => m.GroupId == s.GroupId && m.UserId == userId && m.Status == GroupMemberStatus.Membre))
         select vf).AnyAsync(ct);

    /// <summary>Supprime le contenu stocké (les métadonnées restent) et libère l'espace du cours.</summary>
    public async Task DeleteBlobAsync(CourseFile file, CancellationToken ct)
    {
        if (file.BlobDeleted)
        {
            return;
        }

        try
        {
            await storage.DeleteAsync(file.StorageKey, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogDeleteFailed(file.Id, ex);
            return;
        }

        file.BlobDeleted = true;
        await db.SaveChangesAsync(ct);
        await db.Courses.Where(c => c.Id == file.CourseId)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.StorageBytes, c => c.StorageBytes - file.SizeBytes < 0 ? 0 : c.StorageBytes - file.SizeBytes), ct);
    }

    private static ClassroomException TooLarge(long max) =>
        new(413, "file_too_large", $"Fichier trop lourd : {max / (1024 * 1024)} Mo au maximum.");

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];

    [LoggerMessage(Level = LogLevel.Warning, Message = "Suppression du fichier {FileId} impossible (nouvel essai plus tard).")]
    private partial void LogDeleteFailed(Guid fileId, Exception ex);
}
