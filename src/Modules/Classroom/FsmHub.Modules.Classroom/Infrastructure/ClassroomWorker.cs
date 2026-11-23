using System.Globalization;
using System.IO.Compression;
using FsmHub.Modules.Classroom.Application;
using FsmHub.Modules.Classroom.Domain;
using FsmHub.Modules.Identity.Contracts;
using FsmHub.Modules.Notifications.Contracts;
using FsmHub.SharedKernel.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FsmHub.Modules.Classroom.Infrastructure;

/// <summary>
/// Tâches de fond du Classroom :
/// - archives ZIP de tous les rendus d'un devoir (gardées 24 h) ;
/// - verrouillage des groupes : les enseignants reçoivent la liste des étudiants sans groupe ;
/// - 30 jours après la date limite, suppression des fichiers des versions intermédiaires (la version courante et la
///   dernière version rendue à l'heure sont gardées ; les métadonnées de toutes les versions restent) ;
/// - fichiers envoyés mais jamais utilisés (24 h) ;
/// - alerte de l'administration à 80 % du stockage total ou du plafond d'un cours.
/// </summary>
internal sealed partial class ClassroomWorker(IServiceScopeFactory scopes, TimeProvider clock, ILogger<ClassroomWorker> logger) : BackgroundService
{
    private DateTimeOffset _nextHourly = DateTimeOffset.MinValue;
    private DateTimeOffset _nextGroups = DateTimeOffset.MinValue;
    private DateTimeOffset _lastStorageAlert = DateTimeOffset.MinValue;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken).ContinueWith(_ => { }, TaskScheduler.Default);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var worked = await ProcessExportAsync(stoppingToken);
                var now = clock.GetUtcNow();
                if (now >= _nextGroups)
                {
                    _nextGroups = now.AddMinutes(1);
                    await GroupsLockAsync(stoppingToken);
                }

                if (now >= _nextHourly)
                {
                    _nextHourly = now.AddHours(1);
                    await RetentionAsync(stoppingToken);
                    await CleanupAsync(stoppingToken);
                    await StorageAlertAsync(stoppingToken);
                }

                if (!worked)
                {
                    await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                LogLoopFailed(ex);
                await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken).ContinueWith(_ => { }, TaskScheduler.Default);
            }
        }
    }

    // ======================= Archive ZIP =======================

    /// <summary>Prépare la plus ancienne archive demandée ; faux s'il n'y en a aucune.</summary>
    internal async Task<bool> ProcessExportAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ClassroomDbContext>();
        var job = await db.Exports.Where(e => e.Status == ExportStatus.EnAttente).OrderBy(e => e.CreatedAt).FirstOrDefaultAsync(ct);
        if (job is null)
        {
            return false;
        }

        job.Status = ExportStatus.EnCours;
        await db.SaveChangesAsync(ct);
        var storage = scope.ServiceProvider.GetRequiredService<IFileStorage>();
        var temp = Path.Combine(Path.GetTempPath(), $"classroom-export-{job.Id:N}.zip");
        try
        {
            var a = await db.Assignments.AsNoTracking().FirstAsync(x => x.Id == job.AssignmentId, ct);
            var count = await WriteZipAsync(scope.ServiceProvider, db, storage, a, temp, ct);
            job.StorageKey = $"classroom/{a.CourseId:N}/exports/{job.Id:N}.zip";
            await using (var stream = File.OpenRead(temp))
            {
                await storage.UploadAsync(job.StorageKey, stream, "application/zip", ct);
            }

            job.SizeBytes = new FileInfo(temp).Length;
            job.FileCount = count;
            job.Status = ExportStatus.Pret;
            job.CompletedAt = clock.GetUtcNow();
            job.ExpiresAt = clock.GetUtcNow() + ClassroomRules.ExportLifetime;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogExportFailed(job.Id, ex);
            job.Status = ExportStatus.Echec;
            job.Error = "L'archive n'a pas pu être préparée. Réessaie.";
        }
        finally
        {
            if (File.Exists(temp))
            {
                File.Delete(temp);
            }
        }

        await db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>Un dossier par étudiant ou par groupe, la version courante de chaque rendu (les fichiers ne sont jamais ouverts).</summary>
    private static async Task<int> WriteZipAsync(IServiceProvider services, ClassroomDbContext db, IFileStorage storage, Assignment a, string path, CancellationToken ct)
    {
        var users = services.GetRequiredService<IUserDirectory>();
        var submissions = await db.Submissions.AsNoTracking().Where(s => s.AssignmentId == a.Id && s.CurrentVersionId != null).ToListAsync(ct);
        var people = await users.FindManyAsync(submissions.Where(s => s.UserId is not null).Select(s => s.UserId!.Value), ct);
        var groupNames = await db.Groups.AsNoTracking().Where(g => g.AssignmentId == a.Id).ToDictionaryAsync(g => g.Id, g => g.Name, ct);
        var count = 0;
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using var output = File.Create(path);
        using var zip = new ZipArchive(output, ZipArchiveMode.Create);
        foreach (var s in submissions)
        {
            var version = await db.Versions.AsNoTracking().FirstAsync(v => v.Id == s.CurrentVersionId, ct);
            var folder = Safe(s.UserId is { } u
                ? (people.TryGetValue(u, out var p) ? $"{p.LastName} {p.FirstName}" : u.ToString())
                : groupNames.GetValueOrDefault(s.GroupId!.Value, "Groupe"));
            while (!used.Add(folder))
            {
                folder += "_";
            }

            var late = ClassroomRules.OnTime(version.SubmittedAt, version.DueAtSnapshot) ? string.Empty : " (en retard)";
            var vfiles = await db.VersionFiles.AsNoTracking().Where(f => f.VersionId == version.Id).OrderBy(f => f.Position).ToListAsync(ct);
            foreach (var vf in vfiles)
            {
                var file = await db.Files.AsNoTracking().FirstAsync(f => f.Id == vf.FileId, ct);
                if (file.BlobDeleted)
                {
                    continue;
                }

                var entry = zip.CreateEntry($"{folder}/v{version.Number}{late}/{vf.Position + 1}-{Safe(vf.Name)}", CompressionLevel.Fastest);
                await using var source = await storage.OpenReadAsync(file.StorageKey, ct);
                await using var target = entry.Open();
                await source.CopyToAsync(target, ct);
                count++;
            }
        }

        return count;
    }

    private static string Safe(string name)
    {
        var cleaned = new string(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) || c is '/' or '\\' ? '_' : c).ToArray()).Trim(' ', '.');
        return cleaned.Length == 0 ? "fichier" : cleaned.Length > 80 ? cleaned[..80] : cleaned;
    }

    // ======================= Verrouillage des groupes =======================

    internal async Task GroupsLockAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ClassroomDbContext>();
        var access = scope.ServiceProvider.GetRequiredService<ClassroomAccess>();
        var users = scope.ServiceProvider.GetRequiredService<IUserDirectory>();
        var notifier = scope.ServiceProvider.GetRequiredService<INotifier>();
        var now = clock.GetUtcNow();
        var due = await db.Assignments.Where(a => !a.Deleted && !a.GroupsLockNotified && a.Mode == SubmissionMode.Groupe
            && a.Formation == GroupFormation.Etudiants && a.GroupsLockAt != null && a.GroupsLockAt <= now).ToListAsync(ct);
        foreach (var a in due)
        {
            a.GroupsLockNotified = true;
            var course = await db.Courses.AsNoTracking().FirstAsync(c => c.Id == a.CourseId, ct);
            if (course.Status != CourseStatus.Actif)
            {
                continue;
            }

            var enrolled = await access.StudentIdsAsync(course.Id, ct);
            var inGroup = await db.GroupMembers.Where(m => m.AssignmentId == a.Id && m.Status == GroupMemberStatus.Membre).Select(m => m.UserId).ToListAsync(ct);
            var without = enrolled.Except(inGroup).ToList();
            var people = await users.FindManyAsync(without, ct);
            var names = without.Select(u => people.TryGetValue(u, out var p) ? $"{p.FirstName} {p.LastName}" : "?")
                .Order(StringComparer.Create(CultureInfo.GetCultureInfo("fr-FR"), true)).ToList();
            var teachers = await db.Teachers.Where(t => t.CourseId == course.Id).Select(t => t.UserId).ToListAsync(ct);
            await ClassroomNotifications.GroupsLockedAsync(notifier, course, a, teachers, names, ct);
            LogGroupsLocked(a.Id, without.Count);
        }

        await db.SaveChangesAsync(ct);
    }

    // ======================= Conservation des rendus =======================

    /// <summary>
    /// 30 jours après la date limite (prolongations comprises) : garde les fichiers de la version courante et de la
    /// dernière version rendue à l'heure, supprime ceux des versions intermédiaires. L'accusé de réception reste
    /// consultable (« fichier non conservé »).
    /// </summary>
    internal async Task RetentionAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ClassroomDbContext>();
        var files = scope.ServiceProvider.GetRequiredService<CourseFiles>();
        var limit = clock.GetUtcNow() - ClassroomRules.IntermediateFilesKept;
        var candidates = await (
            from s in db.Submissions
            join a in db.Assignments on s.AssignmentId equals a.Id
            where s.IntermediatesPurgedAt == null && a.DueAt < limit
            select new { Submission = s, Assignment = a }).Take(500).ToListAsync(ct);
        foreach (var item in candidates)
        {
            var s = item.Submission;
            var members = s.GroupId is { } gid ? db.GroupMembers.Where(m => m.GroupId == gid).Select(m => m.UserId) : null;
            var extensions = await db.Extensions.AsNoTracking()
                .Where(e => e.AssignmentId == s.AssignmentId && ((s.UserId != null && e.UserId == s.UserId) || (s.GroupId != null && e.GroupId == s.GroupId)))
                .Select(e => e.DueAt).ToListAsync(ct);
            var effectiveDue = extensions.Append(item.Assignment.DueAt).Max();
            if (effectiveDue >= limit)
            {
                continue; // prolongation : on attend 30 jours après la nouvelle date
            }

            var versions = await db.Versions.AsNoTracking().Where(v => v.SubmissionId == s.Id).OrderBy(v => v.Number).ToListAsync(ct);
            var keep = new HashSet<Guid>();
            if (s.CurrentVersionId is { } current)
            {
                keep.Add(current);
            }

            var lastOnTime = versions.LastOrDefault(v => ClassroomRules.OnTime(v.SubmittedAt, effectiveDue));
            if (lastOnTime is not null)
            {
                keep.Add(lastOnTime.Id);
            }

            var versionIds = versions.Select(v => v.Id).ToList();
            var links = await db.VersionFiles.AsNoTracking().Where(f => versionIds.Contains(f.VersionId)).ToListAsync(ct);
            var kept = links.Where(l => keep.Contains(l.VersionId)).Select(l => l.FileId).ToHashSet();
            var toDelete = links.Where(l => !keep.Contains(l.VersionId) && !kept.Contains(l.FileId)).Select(l => l.FileId).Distinct().ToList();
            foreach (var file in await db.Files.Where(f => toDelete.Contains(f.Id) && !f.BlobDeleted).ToListAsync(ct))
            {
                await files.DeleteBlobAsync(file, ct);
            }

            var tracked = await db.Submissions.FirstAsync(x => x.Id == s.Id, ct);
            tracked.IntermediatesPurgedAt = clock.GetUtcNow();
            await db.SaveChangesAsync(ct);
            if (toDelete.Count > 0)
            {
                LogPurged(s.Id, toDelete.Count);
            }
        }
    }

    // ======================= Nettoyage =======================

    internal async Task CleanupAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ClassroomDbContext>();
        var files = scope.ServiceProvider.GetRequiredService<CourseFiles>();
        var storage = scope.ServiceProvider.GetRequiredService<IFileStorage>();
        var now = clock.GetUtcNow();
        var cutoff = now - FileLimits.PendingFileLifetime;
        var pending = await db.Files.Where(f => !f.Attached && !f.BlobDeleted && f.CreatedAt < cutoff).Take(200).ToListAsync(ct);
        foreach (var file in pending)
        {
            await files.DeleteBlobAsync(file, ct);
            var referenced = await db.VersionFiles.AnyAsync(v => v.FileId == file.Id, ct)
                || await db.Materials.AnyAsync(m => m.FileId == file.Id, ct)
                || await db.Attachments.AnyAsync(x => x.FileId == file.Id, ct);
            if (!referenced && file.BlobDeleted)
            {
                db.Files.Remove(file);
            }
        }

        foreach (var export in await db.Exports.Where(e => e.ExpiresAt < now && e.Status != ExportStatus.EnCours).Take(100).ToListAsync(ct))
        {
            if (export.StorageKey is not null)
            {
                try
                {
                    await storage.DeleteAsync(export.StorageKey, ct);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    LogExportFailed(export.Id, ex);
                    continue;
                }
            }

            db.Exports.Remove(export);
        }

        await db.SaveChangesAsync(ct);
    }

    // ======================= Alerte de stockage =======================

    /// <summary>
    /// Alerte l'administration (au plus une fois par jour) à 80 % du stockage total (10 Go gratuits partagés entre
    /// ressources, vidéos et rendus) ou du plafond d'un cours (2 Go). Renvoie vrai si une alerte a été envoyée.
    /// </summary>
    internal async Task<bool> StorageAlertAsync(CancellationToken ct, bool force = false, long? quotaBytes = null)
    {
        var now = clock.GetUtcNow();
        if (!force && now - _lastStorageAlert < TimeSpan.FromHours(24))
        {
            return false;
        }

        using var scope = scopes.CreateScope();
        var courses = scope.ServiceProvider.GetRequiredService<CourseService>();
        var notifier = scope.ServiceProvider.GetRequiredService<INotifier>();
        var report = await courses.StorageAsync(ct);
        var quota = quotaBytes ?? report.QuotaBytes;
        var ratio = quota > 0 ? (double)report.TotalBytes / quota : 0;
        var full = report.Courses.Where(c => c.Ratio >= ClassroomRules.AlertRatio).ToList();
        if (ratio < ClassroomRules.AlertRatio && full.Count == 0)
        {
            return false;
        }

        _lastStorageAlert = now;
        var p = new Dictionary<string, string>
        {
            ["used"] = Size(report.TotalBytes),
            ["quota"] = Size(quota),
            ["percent"] = ((int)Math.Round(ratio * 100)).ToString(CultureInfo.InvariantCulture),
            ["courses"] = string.Join(", ", full.Take(5).Select(c => $"{c.Title} ({(int)Math.Round(c.Ratio * 100)} %)")),
        };
        await notifier.PublishAsync(new NotificationEvent(NotificationKind.StorageAlert, new Audience(AudienceKind.Moderators, []), null, null,
            "/admin", "storage-alert", p), ct);
        LogStorageAlert(report.TotalBytes, quota, full.Count);
        return true;
    }

    private static string Size(long bytes) =>
        bytes >= 1024L * 1024 * 1024
            ? $"{(bytes / (1024.0 * 1024 * 1024)).ToString("0.#", CultureInfo.GetCultureInfo("fr-FR"))} Go"
            : $"{(bytes / (1024.0 * 1024)).ToString("0", CultureInfo.GetCultureInfo("fr-FR"))} Mo";

    [LoggerMessage(Level = LogLevel.Error, Message = "Classroom : erreur de la tâche de fond.")]
    private partial void LogLoopFailed(Exception ex);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Archive ZIP {ExportId} : échec.")]
    private partial void LogExportFailed(Guid exportId, Exception ex);

    [LoggerMessage(Level = LogLevel.Information, Message = "Devoir {AssignmentId} : groupes verrouillés, {Count} étudiant(s) sans groupe.")]
    private partial void LogGroupsLocked(Guid assignmentId, int count);

    [LoggerMessage(Level = LogLevel.Information, Message = "Rendu {SubmissionId} : {Count} fichier(s) de versions intermédiaires supprimé(s).")]
    private partial void LogPurged(Guid submissionId, int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Stockage : {Used} octets utilisés sur {Quota} ; {Courses} cours à plus de 80 %.")]
    private partial void LogStorageAlert(long used, long quota, int courses);
}
