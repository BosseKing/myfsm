using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using FsmHub.Modules.Groups.Contracts;
using FsmHub.Modules.Identity.Contracts;
using FsmHub.Modules.Resources.Domain;
using FsmHub.Modules.Timetable.Contracts;
using FsmHub.SharedKernel.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FsmHub.Modules.Resources.Application;

/// <summary>Ressources partagées : dépôt (doublons, quota), consultation, téléchargement, signalements, modération.</summary>
internal sealed partial class ResourceService(
    IResourcesDb db,
    IResourceSearch search,
    IDocumentProcessor processor,
    IFileStorage storage,
    IFileUrlLimiter urlLimiter,
    ISubjectCatalog subjects,
    IGroupLookup groups,
    IUserDirectory users,
    FsmHub.Modules.Notifications.Contracts.INotifier notifier,
    TimeProvider clock,
    ILogger<ResourceService> logger)
{
    private static readonly TimeZoneInfo Tunis =
        TimeZoneInfo.TryFindSystemTimeZoneById("Africa/Tunis", out var zone) ? zone : TimeZoneInfo.Utc;

    // ======================= Appelant =======================

    public async Task<CallerProfile> ProfileAsync(Guid userId, string role, Guid? groupId, CancellationToken ct)
    {
        var group = groupId is { } id ? await groups.FindAsync(id, ct) : null;
        return new CallerProfile(userId, role, groupId, group?.Program, group?.Level);
    }

    // ======================= Consultation =======================

    public async Task<ResourceCatalogResponse> CatalogAsync(CallerProfile caller, string? program, int? level, CancellationToken ct)
    {
        var (p, l) = ResolveScope(caller, program, level);
        var fromTimetable = await subjects.GetSubjectsAsync(p, l, ct);
        var counts = await db.Resources.AsNoTracking()
            .Where(r => r.Program == p && r.Level == l && r.Status == ResourceStatus.Visible)
            .GroupBy(r => new { r.SubjectKey, r.SubjectName })
            .Select(g => new { g.Key.SubjectKey, g.Key.SubjectName, Count = g.Count() })
            .ToListAsync(ct);

        var timetableKeys = fromTimetable.Select(s => s.Key).ToHashSet();
        var list = fromTimetable
            .Select(s => new SubjectSummary(s.Key, s.Name, counts.Where(c => c.SubjectKey == s.Key).Sum(c => c.Count), true))
            .Concat(counts.Where(c => !timetableKeys.Contains(c.SubjectKey))
                .GroupBy(c => c.SubjectKey)
                .Select(g => new SubjectSummary(g.Key, g.First().SubjectName, g.Sum(c => c.Count), false)))
            .OrderBy(s => s.Name, StringComparer.Create(CultureInfo.GetCultureInfo("fr-FR"), ignoreCase: true))
            .ToList();

        return new ResourceCatalogResponse(p, l, DepositPolicy.CanDeposit(caller.IsTeacher, caller.Program, caller.Level, p, l), list);
    }

    public async Task<ResourcePage> SearchAsync(CallerProfile caller, ResourceQuery query, CancellationToken ct)
    {
        var page = Math.Max(1, query.Page);
        var size = Math.Clamp(query.PageSize, 1, 50);
        // Sans texte recherché, on liste la filière / le niveau (par défaut ceux de l'appelant).
        if (string.IsNullOrWhiteSpace(query.Q) || query.Subject is not null)
        {
            var (p, l) = ResolveScope(caller, query.Program, query.Level);
            query = query with { Program = p, Level = l };
        }

        var (items, total) = await search.SearchAsync(query with { Page = page, PageSize = size }, ct);
        return new ResourcePage(items.Select(r => ToItem(r, Reveal(caller, r))).ToList(), total, page, size);
    }

    public async Task<ResourceDetail> GetAsync(CallerProfile caller, Guid id, CancellationToken ct)
    {
        var r = await LoadVisibleToAsync(caller, id, ct);
        var reportedByMe = await db.Reports.AnyAsync(x => x.ResourceId == id && x.ReporterId == caller.UserId && x.Active, ct);
        string? removal = null;
        if (r.Status == ResourceStatus.Retiree)
        {
            removal = await db.Moderation.AsNoTracking()
                .Where(m => m.ResourceId == id && m.Action == ModerationActionType.Retrait)
                .OrderByDescending(m => m.CreatedAt).Select(m => m.Note).FirstOrDefaultAsync(ct);
        }

        var canModerate = CanModerate(caller, r);
        return new ResourceDetail(ToItem(r, Reveal(caller, r)), r.Description, r.Anonymous, r.UploaderId == caller.UserId,
            canModerate, canModerate || r.UploaderId == caller.UserId ? r.ReportCount : 0, reportedByMe, removal);
    }

    public async Task<FileUrlResponse> FileUrlAsync(CallerProfile caller, Guid id, bool download, CancellationToken ct)
    {
        var r = await LoadVisibleToAsync(caller, id, ct);
        if (r.Status == ResourceStatus.Retiree || r.File.BlobDeleted)
        {
            throw new ResourceException(410, "file_unavailable", "Ce fichier n'est plus disponible.");
        }

        if (!download && !FileSniffer.IsPreviewable(r.File.Kind))
        {
            throw new ResourceException(400, "preview_unavailable", "Aperçu disponible pour les PDF et les images seulement.");
        }

        if (!await urlLimiter.TryAcquireAsync(caller.UserId))
        {
            throw new ResourceException(429, "file_rate_limited",
                $"Trop de demandes : au plus {ResourceLimits.HourlyFileUrls} aperçus ou téléchargements par heure. Réessaie plus tard.");
        }

        if (download && r.Status == ResourceStatus.Visible && r.UploaderId != caller.UserId
            && !await db.Downloads.AnyAsync(d => d.ResourceId == id && d.UserId == caller.UserId, ct))
        {
            db.Downloads.Add(new ResourceDownload { ResourceId = id, UserId = caller.UserId, FirstAt = clock.GetUtcNow() });
            r.DownloadCount++;
            await db.SaveChangesAsync(ct);
        }

        var fileName = FileNameFor(r);
        var url = await storage.GetPresignedDownloadUrlAsync(
            r.File.StorageKey, FileLimits.UrlValidity, download ? fileName : null, inline: !download, r.File.ContentType);
        return new FileUrlResponse(url, fileName, r.File.ContentType, clock.GetUtcNow() + FileLimits.UrlValidity);
    }

    // ======================= Dépôt =======================

    /// <summary>Étape 1 : reçoit un fichier, ou plusieurs photos assemblées en un PDF.</summary>
    public async Task<UploadedFileResponse> UploadAsync(CallerProfile caller, IReadOnlyList<(string Name, byte[] Content)> files, CancellationToken ct)
    {
        if (files.Count == 0)
        {
            throw new ResourceException(400, "no_file", "Aucun fichier reçu.");
        }

        if (files.Any(f => f.Content.LongLength > ResourceLimits.MaxFileBytes))
        {
            throw TooLarge();
        }

        var dayStart = StartOfDay();
        var uploadsToday = await db.Files.CountAsync(f => f.UploadedBy == caller.UserId && f.CreatedAt >= dayStart, ct);
        if (uploadsToday >= ResourceLimits.DailyFileUploads)
        {
            throw new ResourceException(429, "upload_quota", "Trop d'envois aujourd'hui. Réessaie demain.",
                new Dictionary<string, object?> { ["resetsAt"] = NextDay() });
        }

        ProcessedFile processed;
        string originalName;
        if (files.Count > 1)
        {
            if (files.Count > ResourceLimits.MaxPhotos)
            {
                throw new ResourceException(400, "too_many_photos", $"{ResourceLimits.MaxPhotos} photos au maximum.");
            }

            if (files.Any(f => FileSniffer.Detect(f.Content) is not (FileKind.Jpeg or FileKind.Png)))
            {
                throw new ResourceException(415, "photos_only", "Plusieurs fichiers : seules des photos (JPG, PNG) peuvent être assemblées en PDF.");
            }

            processed = processor.PhotosToPdf(files.Select(f => f.Content).ToList());
            originalName = "photos.pdf";
        }
        else
        {
            var kind = FileSniffer.Detect(files[0].Content)
                ?? throw new ResourceException(415, "unsupported_file_type", "Formats acceptés : PDF, JPG, PNG, DOCX, PPTX.");
            processed = processor.Prepare(files[0].Content, kind);
            originalName = Path.GetFileName(files[0].Name);
        }

        if (processed.Content.LongLength > ResourceLimits.MaxFileBytes)
        {
            throw TooLarge();
        }

        // Empreinte sur le fichier FINAL (PDF assemblé, image compressée) : un fichier identique n'est stocké qu'une fois.
        var hash = Convert.ToHexStringLower(SHA256.HashData(processed.Content));
        var file = await db.Files.FirstOrDefaultAsync(f => f.Sha256 == hash, ct);
        if (file is { Blocked: true })
        {
            throw new ResourceException(409, "file_blocked", "Ce fichier a été retiré pour contenu protégé : il ne peut pas être redéposé.");
        }

        var now = clock.GetUtcNow();
        if (file is null)
        {
            var id = Guid.CreateVersion7(now);
            file = new StoredFile
            {
                Id = id,
                Sha256 = hash,
                Kind = processed.Kind,
                ContentType = FileSniffer.ContentType(processed.Kind),
                SizeBytes = processed.Content.LongLength,
                StorageKey = $"resources/{now:yyyy/MM}/{id:N}{FileSniffer.Extension(processed.Kind)}",
                OriginalName = Truncate(originalName, 200),
                PageCount = processed.PageCount,
                UploadedBy = caller.UserId,
                CreatedAt = now,
            };
            await storage.UploadAsync(file.StorageKey, new MemoryStream(processed.Content), file.ContentType, ct);
            db.Files.Add(file);
        }
        else if (file.BlobDeleted)
        {
            await storage.UploadAsync(file.StorageKey, new MemoryStream(processed.Content), file.ContentType, ct);
            file.BlobDeleted = false;
        }

        await db.SaveChangesAsync(ct);

        var existing = await db.Resources.AsNoTracking().Include(r => r.File)
            .Where(r => r.FileId == file.Id && r.Status == ResourceStatus.Visible)
            .OrderByDescending(r => r.CreatedAt).Take(5).ToListAsync(ct);
        return new UploadedFileResponse(file.Id, file.Kind, file.SizeBytes, file.PageCount,
            existing.Select(r => ToItem(r, Reveal(caller, r))).ToList());
    }

    /// <summary>Étape 2 : publie la ressource (matière, type, titre…).</summary>
    public async Task<ResourceDetail> CreateAsync(CallerProfile caller, CreateResourceRequest request, CancellationToken ct)
    {
        if (!request.AcceptRules)
        {
            throw new ResourceException(400, "rules_not_accepted", "Confirme que tu as lu les règles de dépôt.");
        }

        if (!DepositPolicy.CanDeposit(caller.IsTeacher, caller.Program, caller.Level, request.Program, request.Level))
        {
            throw new ResourceException(403, "deposit_not_allowed",
                "Tu peux déposer dans ta filière, à ton niveau ou à un niveau inférieur.");
        }

        var (title, description) = ValidateText(request.Title, request.Description);
        var (examYear, examSession) = ValidateExam(request.Type, request.ExamYear, request.ExamSession);
        var subjectName = await ResolveSubjectAsync(request.Program, request.Level, request.SubjectKey, ct);

        var file = await db.Files.FirstOrDefaultAsync(f => f.Id == request.FileId, ct)
            ?? throw new ResourceException(404, "file_not_found", "Fichier introuvable : renvoie-le.");
        if (file.Blocked || file.BlobDeleted)
        {
            throw new ResourceException(409, "file_unavailable", "Ce fichier n'est plus disponible : renvoie-le.");
        }

        var used = await db.Resources.CountAsync(r => r.UploaderId == caller.UserId && r.CreatedAt >= StartOfDay(), ct);
        if (used >= ResourceLimits.DailyDeposits)
        {
            throw new ResourceException(429, "daily_quota", $"Limite de {ResourceLimits.DailyDeposits} dépôts par jour atteinte.",
                new Dictionary<string, object?> { ["resetsAt"] = NextDay() });
        }

        var duplicate = await db.Resources.AsNoTracking()
            .Where(r => r.FileId == file.Id && r.Program == request.Program && r.Level == request.Level
                && r.SubjectKey == request.SubjectKey && (r.Status == ResourceStatus.Visible || r.Status == ResourceStatus.Masquee))
            .Select(r => (Guid?)r.Id).FirstOrDefaultAsync(ct);
        if (duplicate is { } existingId)
        {
            throw new ResourceException(409, "duplicate_resource", "Ce fichier est déjà publié dans cette matière.",
                new Dictionary<string, object?> { ["existingId"] = existingId });
        }

        var me = await users.FindAsync(caller.UserId, ct);
        var now = clock.GetUtcNow();
        var resource = new Resource
        {
            Id = Guid.CreateVersion7(now),
            Program = request.Program,
            Level = request.Level,
            SubjectKey = request.SubjectKey,
            SubjectName = subjectName,
            Type = request.Type,
            ExamYear = examYear,
            ExamSession = examSession,
            Title = title,
            Description = description,
            FileId = file.Id,
            UploaderId = caller.UserId,
            UploaderFirstName = me?.FirstName ?? "?",
            UploaderLastName = me?.LastName ?? string.Empty,
            UploadedAsTeacher = caller.IsTeacher,
            Anonymous = request.Anonymous,
            Status = ResourceStatus.Visible,
            CreatedAt = now,
            UpdatedAt = now,
        };
        file.Attached = true;
        db.Resources.Add(resource);
        await db.SaveChangesAsync(ct);
        return await GetAsync(caller, resource.Id, ct);
    }

    public async Task<ResourceDetail> UpdateAsync(CallerProfile caller, Guid id, UpdateResourceRequest request, CancellationToken ct)
    {
        var r = await db.Resources.Include(x => x.File).FirstOrDefaultAsync(x => x.Id == id && x.UploaderId == caller.UserId, ct)
            ?? throw NotFound();
        if (r.Status is not (ResourceStatus.Visible or ResourceStatus.Masquee))
        {
            throw new ResourceException(409, "not_editable", "Cette ressource ne peut plus être modifiée.");
        }

        (r.Title, r.Description) = ValidateText(request.Title, request.Description);
        (r.ExamYear, r.ExamSession) = ValidateExam(request.Type, request.ExamYear, request.ExamSession);
        if (request.SubjectKey != r.SubjectKey)
        {
            r.SubjectName = await ResolveSubjectAsync(r.Program, r.Level, request.SubjectKey, ct);
            r.SubjectKey = request.SubjectKey;
        }

        r.Type = request.Type;
        r.Anonymous = request.Anonymous;
        r.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return await GetAsync(caller, id, ct);
    }

    public async Task DeleteAsync(CallerProfile caller, Guid id, CancellationToken ct)
    {
        var r = await db.Resources.FirstOrDefaultAsync(x => x.Id == id && x.UploaderId == caller.UserId && x.Status != ResourceStatus.Supprimee, ct)
            ?? throw NotFound();
        r.Status = ResourceStatus.Supprimee;
        r.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        await ReleaseFileAsync(r.FileId, ct);
    }

    public async Task<IReadOnlyList<ResourceListItem>> MineAsync(CallerProfile caller, CancellationToken ct)
    {
        var mine = await db.Resources.AsNoTracking().Include(r => r.File)
            .Where(r => r.UploaderId == caller.UserId && r.Status != ResourceStatus.Supprimee)
            .OrderByDescending(r => r.CreatedAt).ToListAsync(ct);
        return mine.Select(r => ToItem(r, reveal: true)).ToList();
    }

    public async Task<QuotaResponse> QuotaAsync(CallerProfile caller, CancellationToken ct)
    {
        var used = await db.Resources.CountAsync(r => r.UploaderId == caller.UserId && r.CreatedAt >= StartOfDay(), ct);
        return new QuotaResponse(used, ResourceLimits.DailyDeposits, NextDay());
    }

    // ======================= Tableau de bord (admin) =======================

    public async Task<ResourceStatsResponse> StatsAsync(CancellationToken ct)
    {
        var weekAgo = clock.GetUtcNow().AddDays(-7);
        var all = db.Resources.AsNoTracking();
        var visible = all.Where(r => r.Status == ResourceStatus.Visible);
        var byProgram = await visible
            .GroupBy(r => new { r.Program, r.Level })
            .Select(g => new ResourceProgramStat(g.Key.Program, g.Key.Level, g.Count(), g.Count(r => r.CreatedAt >= weekAgo),
                g.Select(r => r.SubjectKey).Distinct().Count()))
            .ToListAsync(ct);
        var top = await visible.Include(r => r.File).Where(r => r.DownloadCount > 0)
            .OrderByDescending(r => r.DownloadCount).Take(5).ToListAsync(ct);
        return new ResourceStatsResponse(
            await visible.CountAsync(ct),
            await visible.CountAsync(r => r.CreatedAt >= weekAgo, ct),
            await all.CountAsync(r => r.Status == ResourceStatus.Masquee, ct),
            await visible.CountAsync(r => r.ReportCount > 0, ct),
            await all.CountAsync(r => r.Status == ResourceStatus.Retiree, ct),
            await visible.SumAsync(r => (long)r.DownloadCount, ct),
            byProgram.OrderBy(p => p.Program).ThenBy(p => p.Level).ToList(),
            top.Select(r => ToItem(r, reveal: true)).ToList());
    }

    // ======================= Signalements et modération =======================

    /// <summary>Ne renvoie rien : au 3e signalement la ressource est masquée et le signaleur ne peut plus la voir.</summary>
    public async Task ReportAsync(CallerProfile caller, Guid id, ReportRequest request, CancellationToken ct)
    {
        var r = await db.Resources.Include(x => x.File).FirstOrDefaultAsync(x => x.Id == id && x.Status == ResourceStatus.Visible, ct)
            ?? throw NotFound();
        if (r.UploaderId == caller.UserId)
        {
            throw new ResourceException(400, "own_resource", "Tu ne peux pas signaler ta propre ressource.");
        }

        if (await db.Reports.AnyAsync(x => x.ResourceId == id && x.ReporterId == caller.UserId && x.Active, ct))
        {
            throw new ResourceException(409, "already_reported", "Tu as déjà signalé cette ressource.");
        }

        var now = clock.GetUtcNow();
        db.Reports.Add(new ResourceReport
        {
            Id = Guid.CreateVersion7(now),
            ResourceId = id,
            ReporterId = caller.UserId,
            Reason = request.Reason,
            Comment = string.IsNullOrWhiteSpace(request.Comment) ? null : Truncate(request.Comment.Trim(), 500),
            CreatedAt = now,
        });
        r.ReportCount++;

        // Masquage automatique à 3 signalements de comptes différents (un seul signalement actif par compte).
        if (r.ReportCount >= ResourceLimits.ReportsToHide)
        {
            r.Status = ResourceStatus.Masquee;
            db.Moderation.Add(new ModerationEntry
            {
                Id = Guid.CreateVersion7(now),
                ResourceId = id,
                ModeratorName = "Automatique",
                Action = ModerationActionType.MasquageAutomatique,
                Note = $"{r.ReportCount} signalements",
                CreatedAt = now,
            });
            LogAutoHidden(id, r.ReportCount);
        }

        await db.SaveChangesAsync(ct);
        if (r.Status == ResourceStatus.Masquee && r.ReportCount == ResourceLimits.ReportsToHide)
        {
            await ResourceNotifications.HiddenAsync(notifier, r, ct);
        }

        await ResourceNotifications.QueueAsync(notifier, r.Program, r.Level, ct);
    }

    public async Task<IReadOnlyList<ModerationItem>> ModerationQueueAsync(CallerProfile caller, CancellationToken ct)
    {
        if (!caller.IsAdmin && !(caller.IsDelegate && caller.Program is not null))
        {
            throw new ResourceException(403, "not_moderator", "Réservé aux délégués et à l'administration.");
        }

        var query = db.Resources.AsNoTracking().Include(r => r.File)
            .Where(r => r.Status == ResourceStatus.Masquee || (r.Status == ResourceStatus.Visible && r.ReportCount > 0));
        if (!caller.IsAdmin)
        {
            query = query.Where(r => r.Program == caller.Program && r.Level == caller.Level);
        }

        var items = await query.OrderByDescending(r => r.Status == ResourceStatus.Masquee).ThenByDescending(r => r.ReportCount).Take(100).ToListAsync(ct);
        var ids = items.Select(r => r.Id).ToList();
        var reports = await db.Reports.AsNoTracking().Where(x => ids.Contains(x.ResourceId) && x.Active).ToListAsync(ct);
        return items.Select(r =>
        {
            var mine = reports.Where(x => x.ResourceId == r.Id).ToList();
            return new ModerationItem(
                ToItem(r, reveal: true),
                UploaderNames.Display(r.UploaderFirstName, r.UploaderLastName, teacher: true),
                mine.Count,
                mine.GroupBy(x => x.Reason).ToDictionary(g => g.Key, g => g.Count()),
                mine.Where(x => x.Comment is not null).Select(x => x.Comment!).ToList());
        }).ToList();
    }

    public async Task<ResourceDetail> RemoveAsync(CallerProfile caller, Guid id, ModerationRequest request, CancellationToken ct)
    {
        var r = await LoadForModerationAsync(caller, id, ct);
        if (string.IsNullOrWhiteSpace(request.Note))
        {
            throw new ResourceException(400, "note_required", "Indique pourquoi la ressource est retirée.");
        }

        if (r.Status is not (ResourceStatus.Visible or ResourceStatus.Masquee))
        {
            throw new ResourceException(409, "not_removable", "Cette ressource n'est plus en ligne.");
        }

        r.Status = ResourceStatus.Retiree;
        r.ReportCount = 0; // signalements traités (gardés en base, inactifs)
        r.UpdatedAt = clock.GetUtcNow();
        if (request.Reason == ReportReason.ContenuProtege)
        {
            r.File.Blocked = true; // l'empreinte empêche de redéposer le même fichier
        }

        await AddEntryAsync(caller, r, ModerationActionType.Retrait, request, ct);
        await DeactivateReportsAsync(id, ct);
        await db.SaveChangesAsync(ct);
        await ReleaseFileAsync(r.FileId, ct);
        LogRemoved(id, caller.UserId, request.Reason);
        await ResourceNotifications.RemovedAsync(notifier, r, request.Note, ct);
        return await GetAsync(caller, id, ct);
    }

    public async Task<ResourceDetail> RestoreAsync(CallerProfile caller, Guid id, ModerationRequest request, CancellationToken ct)
    {
        var r = await LoadForModerationAsync(caller, id, ct);
        if (r.Status is not (ResourceStatus.Visible or ResourceStatus.Masquee))
        {
            throw new ResourceException(409, "not_restorable", "Seule une ressource masquée ou signalée peut être restaurée.");
        }

        r.Status = ResourceStatus.Visible;
        r.ReportCount = 0;
        r.UpdatedAt = clock.GetUtcNow();
        await AddEntryAsync(caller, r, ModerationActionType.Restauration, request, ct);
        await DeactivateReportsAsync(id, ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(caller, id, ct);
    }

    public async Task<IReadOnlyList<ModerationEntryDto>> HistoryAsync(CallerProfile caller, Guid id, CancellationToken ct)
    {
        await LoadForModerationAsync(caller, id, ct);
        return await db.Moderation.AsNoTracking().Where(m => m.ResourceId == id).OrderByDescending(m => m.CreatedAt)
            .Select(m => new ModerationEntryDto(m.Action, m.ModeratorName, m.Reason, m.Note, m.CreatedAt))
            .ToListAsync(ct);
    }

    // ======================= Utilitaires =======================

    private (string Program, int Level) ResolveScope(CallerProfile caller, string? program, int? level)
    {
        var p = string.IsNullOrWhiteSpace(program) ? caller.Program : program.Trim().ToUpperInvariant();
        var l = level ?? (p == caller.Program ? caller.Level : null);
        if (p is null || l is null)
        {
            throw new ResourceException(400, "scope_required", "Choisis une filière et un niveau.");
        }

        return (p, l.Value);
    }

    private async Task<Resource> LoadVisibleToAsync(CallerProfile caller, Guid id, CancellationToken ct)
    {
        var r = await db.Resources.Include(x => x.File).FirstOrDefaultAsync(x => x.Id == id && x.Status != ResourceStatus.Supprimee, ct)
            ?? throw NotFound();
        var allowed = r.Status == ResourceStatus.Visible || r.UploaderId == caller.UserId || CanModerate(caller, r);
        return allowed ? r : throw NotFound();
    }

    private async Task<Resource> LoadForModerationAsync(CallerProfile caller, Guid id, CancellationToken ct)
    {
        var r = await db.Resources.Include(x => x.File).FirstOrDefaultAsync(x => x.Id == id && x.Status != ResourceStatus.Supprimee, ct)
            ?? throw NotFound();
        return CanModerate(caller, r)
            ? r
            : throw new ResourceException(403, "not_moderator", "Tu ne modères pas cette filière et ce niveau.");
    }

    private static bool CanModerate(CallerProfile caller, Resource r) =>
        ModerationPolicy.CanModerate(caller.IsAdmin, caller.IsDelegate, caller.Program, caller.Level, r.Program, r.Level);

    private static bool Reveal(CallerProfile caller, Resource r) => r.UploaderId == caller.UserId || CanModerate(caller, r);

    internal static ResourceListItem ToItem(Resource r, bool reveal)
    {
        var name = UploaderNames.Display(r.UploaderFirstName, r.UploaderLastName, r.UploadedAsTeacher);
        var uploader = !r.Anonymous ? name : reveal ? $"{name} (anonyme)" : UploaderNames.Anonymous;
        return new ResourceListItem(r.Id, r.Title, r.Type, r.SubjectKey, r.SubjectName, r.Program, r.Level, r.ExamYear, r.ExamSession,
            uploader, r.UploadedAsTeacher && (!r.Anonymous || reveal), r.CreatedAt, r.DownloadCount, r.File.Kind, r.File.SizeBytes,
            r.File.PageCount, FileSniffer.IsPreviewable(r.File.Kind), r.Status);
    }

    private async Task<string> ResolveSubjectAsync(string program, int level, string key, CancellationToken ct)
    {
        var fromTimetable = (await subjects.GetSubjectsAsync(program, level, ct)).FirstOrDefault(s => s.Key == key);
        if (fromTimetable is not null)
        {
            return fromTimetable.Name;
        }

        // Matière d'un semestre précédent qui a déjà des ressources.
        return await db.Resources.AsNoTracking()
            .Where(r => r.Program == program && r.Level == level && r.SubjectKey == key)
            .Select(r => r.SubjectName).FirstOrDefaultAsync(ct)
            ?? throw new ResourceException(400, "unknown_subject", "Choisis une matière de l'emploi du temps.");
    }

    private (int? Year, ExamSession? Session) ValidateExam(ResourceType type, int? year, ExamSession? session)
    {
        if (!ResourceTypes.NeedsExamInfo(type))
        {
            return (null, null);
        }

        var thisYear = TimeZoneInfo.ConvertTime(clock.GetUtcNow(), Tunis).Year;
        if (year is null || year < 1990 || year > thisYear || session is null)
        {
            throw new ResourceException(400, "exam_info_required", "Pour un examen ou un corrigé, indique l'année (passée) et la session.");
        }

        return (year, session);
    }

    private static (string Title, string? Description) ValidateText(string title, string? description)
    {
        var t = (title ?? string.Empty).Trim();
        if (t.Length is < 3 or > 160)
        {
            throw new ResourceException(400, "invalid_title", "Le titre doit faire entre 3 et 160 caractères.");
        }

        var d = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        if (d is { Length: > 2000 })
        {
            throw new ResourceException(400, "invalid_description", "La description est limitée à 2 000 caractères.");
        }

        return (t, d);
    }

    private async Task AddEntryAsync(CallerProfile caller, Resource r, ModerationActionType action, ModerationRequest request, CancellationToken ct)
    {
        var me = await users.FindAsync(caller.UserId, ct);
        var now = clock.GetUtcNow();
        db.Moderation.Add(new ModerationEntry
        {
            Id = Guid.CreateVersion7(now),
            ResourceId = r.Id,
            ModeratorId = caller.UserId,
            ModeratorName = me is null ? caller.Role : $"{me.FirstName} {me.LastName} ({(caller.IsAdmin ? "admin" : "délégué")})",
            Action = action,
            Reason = request.Reason,
            Note = string.IsNullOrWhiteSpace(request.Note) ? null : Truncate(request.Note.Trim(), 500),
            CreatedAt = now,
        });
    }

    private async Task DeactivateReportsAsync(Guid id, CancellationToken ct)
    {
        foreach (var report in await db.Reports.Where(x => x.ResourceId == id && x.Active).ToListAsync(ct))
        {
            report.Active = false;
        }
    }

    /// <summary>Plus aucune ressource en ligne n'utilise le fichier : on l'efface de S3 (l'empreinte reste en base).</summary>
    private async Task ReleaseFileAsync(Guid fileId, CancellationToken ct)
    {
        var stillUsed = await db.Resources.AnyAsync(
            r => r.FileId == fileId && (r.Status == ResourceStatus.Visible || r.Status == ResourceStatus.Masquee), ct);
        var file = await db.Files.FirstOrDefaultAsync(f => f.Id == fileId, ct);
        if (stillUsed || file is null || file.BlobDeleted)
        {
            return;
        }

        await storage.DeleteAsync(file.StorageKey, ct);
        file.BlobDeleted = true;
        file.Attached = false;
        await db.SaveChangesAsync(ct);
    }

    private DateTimeOffset StartOfDay()
    {
        var local = TimeZoneInfo.ConvertTime(clock.GetUtcNow(), Tunis);
        return new DateTimeOffset(local.Date, local.Offset).ToUniversalTime();
    }

    private DateTimeOffset NextDay() => StartOfDay().AddDays(1);

    private static string FileNameFor(Resource r)
    {
        var builder = new StringBuilder();
        foreach (var c in $"{r.SubjectName} - {r.Title}".Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            builder.Append(char.IsLetterOrDigit(c) || c is ' ' or '-' or '_' ? c : ' ');
        }

        var name = string.Join(' ', builder.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return Truncate(name.Length == 0 ? "ressource" : name, 120) + FileSniffer.Extension(r.File.Kind);
    }

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];

    private static ResourceException NotFound() => new(404, "resource_not_found", "Ressource introuvable.");

    private static ResourceException TooLarge() =>
        new(413, "file_too_large", $"Fichier trop lourd : {ResourceLimits.MaxFileBytes / 1024 / 1024} Mo au maximum.");

    [LoggerMessage(Level = LogLevel.Information, Message = "Ressource {ResourceId} masquée automatiquement ({Reports} signalements).")]
    private partial void LogAutoHidden(Guid resourceId, int reports);

    [LoggerMessage(Level = LogLevel.Information, Message = "Ressource {ResourceId} retirée par {ModeratorId} (motif : {Reason}).")]
    private partial void LogRemoved(Guid resourceId, Guid moderatorId, ReportReason? reason);
}
