using System.Globalization;
using System.Text;
using FsmHub.Modules.Announcements.Domain;
using FsmHub.Modules.Groups.Contracts;
using FsmHub.Modules.Identity.Contracts;
using FsmHub.SharedKernel.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FsmHub.Modules.Announcements.Application;

/// <summary>Annonces : publication ciblée, pièces jointes, modification avec historique, signalements (file admin).</summary>
internal sealed partial class AnnouncementService(
    IAnnouncementsDb db,
    IDocumentProcessor processor,
    IFileStorage storage,
    IFileUrlLimiter urlLimiter,
    IGroupLookup groups,
    IUserDirectory users,
    AnnouncementNotifications notifications,
    TimeProvider clock,
    ILogger<AnnouncementService> logger)
{
    internal static readonly TimeZoneInfo Tunis =
        TimeZoneInfo.TryFindSystemTimeZoneById("Africa/Tunis", out var zone) ? zone : TimeZoneInfo.Utc;

    // ======================= Appelant et visibilité =======================

    public async Task<Caller> CallerAsync(Guid userId, string role, Guid? groupId, CancellationToken ct)
    {
        var group = groupId is { } id ? await groups.FindAsync(id, ct) : null;
        var profile = group is null
            ? ClassProfile.None
            : new ClassProfile(group.Program, group.Level, group.Section, group.Td, group.Id);
        return new Caller(userId, role, profile);
    }

    /// <summary>
    /// Annonces en ligne que l'appelant peut lire. Étudiant / délégué : celles dont une cible contient sa classe.
    /// Enseignant : « Toute la fac » et les siennes. Admin : toutes.
    /// </summary>
    internal IQueryable<Announcement> VisibleTo(Caller caller)
    {
        var query = db.Announcements.Where(a => a.Status == AnnouncementStatus.Visible);
        if (caller.IsAdmin)
        {
            return query;
        }

        var me = caller.UserId;
        if (!caller.IsStudent)
        {
            return query.Where(a => a.AuthorId == me || a.Targets.Any(t => t.Kind == TargetKind.Fac));
        }

        var (p, l, s, td, g) = (caller.Class.Program, caller.Class.Level, caller.Class.Section, caller.Class.Td, caller.Class.GroupId);
        return query.Where(a => a.AuthorId == me || a.Targets.Any(t =>
            t.Kind == TargetKind.Fac
            || (p != null && t.Kind == TargetKind.Filiere && t.Program == p)
            || (p != null && t.Kind == TargetKind.Niveau && t.Program == p && t.Level == l)
            || (s != null && t.Kind == TargetKind.Section && t.Program == p && t.Level == l && t.Section == s)
            || (td != null && t.Kind == TargetKind.Td && t.Program == p && t.Level == l && t.Td == td)
            || (g != null && t.Kind == TargetKind.Classe && t.GroupId == g)));
    }

    /// <summary>Annonce lisible : en ligne et ciblée, ou mienne (même retirée), ou admin.</summary>
    internal async Task<Announcement> LoadReadableAsync(Caller caller, Guid id, CancellationToken ct)
    {
        var a = await db.Announcements.Include(x => x.Targets).Include(x => x.Files)
            .FirstOrDefaultAsync(x => x.Id == id && x.Status != AnnouncementStatus.Supprimee, ct) ?? throw NotFound();
        if (a.AuthorId == caller.UserId || caller.IsAdmin)
        {
            return a;
        }

        return a.Status == AnnouncementStatus.Visible && await VisibleTo(caller).AnyAsync(x => x.Id == id, ct) ? a : throw NotFound();
    }

    // ======================= Consultation =======================

    public async Task<PublishOptions> OptionsAsync(Caller caller, CancellationToken ct)
    {
        var activePins = await ActivePinsAsync(caller.UserId, null, ct);
        if (!PublishPolicy.CanPublish(caller.Role))
        {
            return new PublishOptions(false, false, false, [], 0, null);
        }

        if (!caller.IsDelegate)
        {
            return new PublishOptions(true, true, caller.IsAdmin, [], activePins, null);
        }

        // Délégué : les cibles qui contiennent sa classe, de la plus précise à la plus large.
        var c = caller.Class;
        var suggested = new List<TargetDto>();
        if (c.GroupId is { } groupId && c.Program is not null)
        {
            var group = await groups.FindAsync(groupId, ct);
            suggested.Add(Dto(new TargetSpec(TargetKind.Classe, c.Program, c.Level, c.Section, c.Td, groupId), group?.FullName));
            if (c.Td is not null) suggested.Add(Dto(new TargetSpec(TargetKind.Td, c.Program, c.Level, c.Section, c.Td, null)));
            if (c.Section is not null) suggested.Add(Dto(new TargetSpec(TargetKind.Section, c.Program, c.Level, c.Section, null, null)));
            suggested.Add(Dto(new TargetSpec(TargetKind.Niveau, c.Program, c.Level, null, null, null)));
        }

        return new PublishOptions(suggested.Count > 0, false, false, suggested, activePins, AnnouncementLimits.MaxActivePinsForDelegate);
    }

    public async Task<AnnouncementDetail> GetAsync(Caller caller, Guid id, CancellationToken ct)
    {
        var a = await LoadReadableAsync(caller, id, ct);
        var now = clock.GetUtcNow();
        var isMine = a.AuthorId == caller.UserId;
        var reportedByMe = await db.Reports.AnyAsync(
            r => r.TargetType == ReportedContent.Annonce && r.TargetId == id && r.ReporterId == caller.UserId && r.Active, ct);
        string? removal = null;
        if (a.Status == AnnouncementStatus.Retiree)
        {
            removal = await db.Moderation.AsNoTracking()
                .Where(m => m.TargetType == ReportedContent.Annonce && m.TargetId == id && m.Action == ModerationActionType.Retrait)
                .OrderByDescending(m => m.CreatedAt).Select(m => m.Note).FirstOrDefaultAsync(ct);
        }

        var online = a.Status == AnnouncementStatus.Visible;
        return new AnnouncementDetail(
            Summary(a, caller, now, DateTimeOffset.MaxValue),
            a.Body,
            a.Targets.Select(t => new TargetDto(t.Kind, t.Program, t.Level, t.Section, t.Td, t.GroupId, t.Label)).ToList(),
            a.Files.Where(f => !f.BlobDeleted).OrderBy(f => f.Position)
                .Select(f => new AttachmentDto(f.Id, f.OriginalName, f.Kind, f.SizeBytes, f.PageCount, FileSniffer.IsPreviewable(f.Kind))).ToList(),
            a.CommentsEnabled,
            online && a.CommentsEnabled,
            isMine && online,
            caller.IsAdmin,
            isMine || caller.IsAdmin ? a.ReportCount : 0,
            reportedByMe,
            removal);
    }

    public async Task<IReadOnlyList<RevisionDto>> RevisionsAsync(Caller caller, Guid id, CancellationToken ct)
    {
        await LoadReadableAsync(caller, id, ct);
        return await db.Revisions.AsNoTracking().Where(r => r.AnnouncementId == id).OrderByDescending(r => r.ReplacedAt)
            .Select(r => new RevisionDto(r.Title, r.Body, r.Category, r.PublishedAt, r.ReplacedAt)).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<AnnouncementSummary>> MineAsync(Caller caller, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var mine = await db.Announcements.AsNoTracking().Include(a => a.Targets).Include(a => a.Files)
            .Where(a => a.AuthorId == caller.UserId && a.Status != AnnouncementStatus.Supprimee)
            .OrderByDescending(a => a.CreatedAt).Take(200).ToListAsync(ct);
        return mine.Select(a => Summary(a, caller, now, DateTimeOffset.MaxValue)).ToList();
    }

    /// <summary>Annonces expirées qui me concernent (sorties du fil, toujours consultables).</summary>
    public async Task<IReadOnlyList<AnnouncementSummary>> ExpiredAsync(Caller caller, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var items = await VisibleTo(caller).AsNoTracking().Include(a => a.Targets).Include(a => a.Files)
            .Where(a => a.ExpiresAt != null && a.ExpiresAt <= now)
            .OrderByDescending(a => a.ExpiresAt).Take(100).ToListAsync(ct);
        return items.Select(a => Summary(a, caller, now, DateTimeOffset.MaxValue)).ToList();
    }

    public async Task<AttachmentUrlResponse> FileUrlAsync(Caller caller, Guid id, Guid fileId, bool download, CancellationToken ct)
    {
        var a = await LoadReadableAsync(caller, id, ct);
        var file = a.Files.FirstOrDefault(f => f.Id == fileId && !f.BlobDeleted)
            ?? throw new AnnouncementException(404, "file_not_found", "Pièce jointe introuvable.");
        if (!download && !FileSniffer.IsPreviewable(file.Kind))
        {
            throw new AnnouncementException(400, "preview_unavailable", "Aperçu disponible pour les PDF et les images seulement.");
        }

        if (!await urlLimiter.TryAcquireAsync(caller.UserId))
        {
            throw new AnnouncementException(429, "file_rate_limited",
                $"Trop de demandes : au plus {FileLimits.HourlyFileUrls} aperçus ou téléchargements par heure. Réessaie plus tard.");
        }

        var url = await storage.GetPresignedDownloadUrlAsync(
            file.StorageKey, FileLimits.UrlValidity, download ? file.OriginalName : null, inline: !download, file.ContentType);
        return new AttachmentUrlResponse(url, file.OriginalName, file.ContentType, clock.GetUtcNow() + FileLimits.UrlValidity);
    }

    // ======================= Publication =======================

    public async Task<UploadedAttachmentResponse> UploadAsync(Caller caller, string name, byte[] content, CancellationToken ct)
    {
        EnsurePublisher(caller);
        if (content.LongLength == 0)
        {
            throw new AnnouncementException(400, "no_file", "Aucun fichier reçu.");
        }

        if (content.LongLength > FileLimits.MaxFileBytes)
        {
            throw TooLarge();
        }

        var dayStart = StartOfDay();
        if (await db.Files.CountAsync(f => f.UploadedBy == caller.UserId && f.CreatedAt >= dayStart, ct) >= AnnouncementLimits.DailyFileUploads)
        {
            throw new AnnouncementException(429, "upload_quota", "Trop d'envois aujourd'hui. Réessaie demain.");
        }

        var kind = FileSniffer.Detect(content)
            ?? throw new AnnouncementException(415, "unsupported_file_type", $"Formats acceptés : {FileLimits.AcceptedFormats}.");
        var processed = processor.Prepare(content, kind);
        if (processed.Content.LongLength > FileLimits.MaxFileBytes)
        {
            throw TooLarge();
        }

        var now = clock.GetUtcNow();
        var id = Guid.CreateVersion7(now);
        var file = new AnnouncementFile
        {
            Id = id,
            Kind = processed.Kind,
            ContentType = FileSniffer.ContentType(processed.Kind),
            SizeBytes = processed.Content.LongLength,
            StorageKey = $"announcements/{now:yyyy/MM}/{id:N}{FileSniffer.Extension(processed.Kind)}",
            OriginalName = SafeFileName(name, processed.Kind),
            PageCount = processed.PageCount,
            UploadedBy = caller.UserId,
            CreatedAt = now,
        };
        await storage.UploadAsync(file.StorageKey, new MemoryStream(processed.Content), file.ContentType, ct);
        db.Files.Add(file);
        await db.SaveChangesAsync(ct);
        return new UploadedAttachmentResponse(file.Id, file.OriginalName, file.Kind, file.SizeBytes, file.PageCount);
    }

    public async Task<AnnouncementDetail> CreateAsync(Caller caller, AnnouncementRequest request, CancellationToken ct)
    {
        EnsurePublisher(caller);
        var (title, body) = ValidateText(request.Title, request.Body);
        var targets = await ResolveTargetsAsync(caller, request.Targets, ct);
        var now = clock.GetUtcNow();
        var (pinnedUntil, expiresAt) = ValidateDates(request, now);
        if (request.IsImportant)
        {
            await EnsurePinAllowedAsync(caller, null, ct);
        }

        var me = await users.FindAsync(caller.UserId, ct);
        var a = new Announcement
        {
            Id = Guid.CreateVersion7(now),
            AuthorId = caller.UserId,
            AuthorFirstName = me?.FirstName ?? "?",
            AuthorLastName = me?.LastName ?? string.Empty,
            AuthorRole = PublishPolicy.RoleOf(caller.Role)!.Value,
            Title = title,
            Body = body,
            Category = request.Category,
            IsImportant = request.IsImportant,
            PinnedUntil = pinnedUntil,
            ExpiresAt = expiresAt,
            CommentsEnabled = request.CommentsEnabled,
            Status = AnnouncementStatus.Visible,
            CreatedAt = now,
            UpdatedAt = now,
        };
        a.Targets = targets.Select(t => ToEntity(a.Id, t.Spec, t.Label, now)).ToList();
        db.Announcements.Add(a);
        await AttachFilesAsync(caller, a, request.FileIds ?? [], ct);
        await db.SaveChangesAsync(ct);
        LogPublished(a.Id, caller.UserId, a.Targets.Count);
        // Destinataires résolus en arrière-plan, par lots : la publication répond tout de suite.
        await notifications.PublishedAsync(a, targets.Select(t => t.Spec).ToList(), ct);
        return await GetAsync(caller, a.Id, ct);
    }

    public async Task<AnnouncementDetail> UpdateAsync(Caller caller, Guid id, AnnouncementRequest request, CancellationToken ct)
    {
        var a = await LoadOwnAsync(caller, id, ct);
        var (title, body) = ValidateText(request.Title, request.Body);
        var targets = await ResolveTargetsAsync(caller, request.Targets, ct);
        var now = clock.GetUtcNow();
        var (pinnedUntil, expiresAt) = ValidateDates(request, now);
        if (request.IsImportant)
        {
            await EnsurePinAllowedAsync(caller, a.Id, ct);
        }

        // Historique : la version précédente est gardée si le contenu change.
        if (title != a.Title || body != a.Body || request.Category != a.Category)
        {
            db.Revisions.Add(new AnnouncementRevision
            {
                Id = Guid.CreateVersion7(now),
                AnnouncementId = a.Id,
                Title = a.Title,
                Body = a.Body,
                Category = a.Category,
                PublishedAt = a.EditedAt ?? a.CreatedAt,
                ReplacedAt = now,
            });
            a.EditedAt = now;
        }

        a.Title = title;
        a.Body = body;
        a.Category = request.Category;
        a.IsImportant = request.IsImportant;
        a.PinnedUntil = pinnedUntil;
        a.ExpiresAt = expiresAt;
        a.CommentsEnabled = request.CommentsEnabled;
        a.UpdatedAt = now;

        db.Targets.RemoveRange(a.Targets);
        a.Targets = targets.Select(t => ToEntity(a.Id, t.Spec, t.Label, now)).ToList();
        db.Targets.AddRange(a.Targets);

        var keep = (request.FileIds ?? []).ToHashSet();
        foreach (var removed in a.Files.Where(f => !f.BlobDeleted && !keep.Contains(f.Id)).ToList())
        {
            await storage.DeleteAsync(removed.StorageKey, ct);
            removed.BlobDeleted = true;
        }

        await AttachFilesAsync(caller, a, request.FileIds ?? [], ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(caller, id, ct);
    }

    public async Task<AnnouncementDetail> SetCommentsEnabledAsync(Caller caller, Guid id, bool enabled, CancellationToken ct)
    {
        var a = await LoadOwnAsync(caller, id, ct);
        a.CommentsEnabled = enabled;
        a.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return await GetAsync(caller, id, ct);
    }

    public async Task DeleteAsync(Caller caller, Guid id, CancellationToken ct)
    {
        var a = await LoadOwnAsync(caller, id, ct);
        a.Status = AnnouncementStatus.Supprimee;
        a.UpdatedAt = clock.GetUtcNow();
        await DeleteBlobsAsync(a, ct);
        await db.SaveChangesAsync(ct);
    }

    // ======================= Signalements (file de l'administration) =======================

    /// <summary>Pas de masquage automatique pour une annonce : les signalements vont dans la file de l'admin.</summary>
    public async Task ReportAsync(Caller caller, Guid id, ContentReportRequest request, CancellationToken ct)
    {
        var a = await LoadReadableAsync(caller, id, ct);
        if (a.Status != AnnouncementStatus.Visible)
        {
            throw NotFound();
        }

        if (a.AuthorId == caller.UserId)
        {
            throw new AnnouncementException(400, "own_content", "Tu ne peux pas signaler ta propre annonce.");
        }

        if (await db.Reports.AnyAsync(r => r.TargetType == ReportedContent.Annonce && r.TargetId == id && r.ReporterId == caller.UserId && r.Active, ct))
        {
            throw new AnnouncementException(409, "already_reported", "Tu as déjà signalé cette annonce.");
        }

        db.Reports.Add(NewReport(ReportedContent.Annonce, id, caller, request));
        a.ReportCount++;
        await db.SaveChangesAsync(ct);
        await notifications.AnnouncementQueueAsync(ct);
    }

    public async Task<IReadOnlyList<ReportedAnnouncementItem>> ReportedAsync(Caller caller, CancellationToken ct)
    {
        EnsureAdmin(caller);
        var now = clock.GetUtcNow();
        var items = await db.Announcements.AsNoTracking().Include(a => a.Targets).Include(a => a.Files)
            .Where(a => a.Status == AnnouncementStatus.Visible && a.ReportCount > 0)
            .OrderByDescending(a => a.ReportCount).ThenByDescending(a => a.CreatedAt).Take(100).ToListAsync(ct);
        var ids = items.Select(a => a.Id).ToList();
        var reports = await db.Reports.AsNoTracking()
            .Where(r => r.TargetType == ReportedContent.Annonce && ids.Contains(r.TargetId) && r.Active).ToListAsync(ct);
        return items.Select(a =>
        {
            var mine = reports.Where(r => r.TargetId == a.Id).ToList();
            return new ReportedAnnouncementItem(Summary(a, caller, now, DateTimeOffset.MaxValue), mine.Count,
                mine.GroupBy(r => r.Reason).ToDictionary(g => g.Key, g => g.Count()),
                mine.Where(r => r.Comment is not null).Select(r => r.Comment!).ToList());
        }).ToList();
    }

    public async Task<AnnouncementDetail> RemoveAsync(Caller caller, Guid id, ContentModerationRequest request, CancellationToken ct)
    {
        EnsureAdmin(caller);
        if (string.IsNullOrWhiteSpace(request.Note))
        {
            throw new AnnouncementException(400, "note_required", "Indique pourquoi l'annonce est retirée.");
        }

        var a = await db.Announcements.Include(x => x.Files).FirstOrDefaultAsync(x => x.Id == id && x.Status == AnnouncementStatus.Visible, ct)
            ?? throw NotFound();
        a.Status = AnnouncementStatus.Retiree;
        a.ReportCount = 0;
        a.UpdatedAt = clock.GetUtcNow();
        await DeleteBlobsAsync(a, ct);
        await LogAsync(caller, ReportedContent.Annonce, id, ModerationActionType.Retrait, request, ct);
        await DeactivateReportsAsync(ReportedContent.Annonce, id, ct);
        await db.SaveChangesAsync(ct);
        LogRemoved(id, caller.UserId);
        await notifications.RemovedAsync(a.AuthorId, "annonce", request.Note, ct);
        return await GetAsync(caller, id, ct);
    }

    /// <summary>Signalements classés sans suite : l'annonce reste en ligne.</summary>
    public async Task<AnnouncementDetail> DismissAsync(Caller caller, Guid id, ContentModerationRequest request, CancellationToken ct)
    {
        EnsureAdmin(caller);
        var a = await db.Announcements.FirstOrDefaultAsync(x => x.Id == id && x.Status == AnnouncementStatus.Visible, ct) ?? throw NotFound();
        a.ReportCount = 0;
        await LogAsync(caller, ReportedContent.Annonce, id, ModerationActionType.Restauration, request, ct);
        await DeactivateReportsAsync(ReportedContent.Annonce, id, ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(caller, id, ct);
    }

    public async Task<IReadOnlyList<ModerationLogDto>> HistoryAsync(Caller caller, ReportedContent type, Guid id, CancellationToken ct)
    {
        if (type == ReportedContent.Annonce)
        {
            EnsureAdmin(caller);
        }

        return await db.Moderation.AsNoTracking().Where(m => m.TargetType == type && m.TargetId == id).OrderByDescending(m => m.CreatedAt)
            .Select(m => new ModerationLogDto(m.Action, m.ModeratorName, m.Reason, m.Note, m.CreatedAt)).ToListAsync(ct);
    }

    // ======================= Administration =======================

    public async Task<AnnouncementStatsResponse> StatsAsync(Caller caller, CancellationToken ct)
    {
        EnsureAdmin(caller);
        var now = clock.GetUtcNow();
        var weekAgo = now.AddDays(-7);
        var online = db.Announcements.AsNoTracking().Where(a => a.Status == AnnouncementStatus.Visible);
        var byRole = await online.Where(a => a.CreatedAt >= weekAgo).GroupBy(a => a.AuthorRole)
            .Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        return new AnnouncementStatsResponse(
            await online.CountAsync(a => a.ExpiresAt == null || a.ExpiresAt > now, ct),
            byRole.Sum(r => r.Count),
            await db.Comments.CountAsync(c => c.CreatedAt >= weekAgo && c.Status == CommentStatus.Visible, ct),
            await online.CountAsync(a => a.IsImportant && a.PinnedUntil > now && (a.ExpiresAt == null || a.ExpiresAt > now), ct),
            await online.CountAsync(a => a.ReportCount > 0, ct),
            await db.Comments.CountAsync(c => c.Status == CommentStatus.Masque || (c.Status == CommentStatus.Visible && c.ReportCount > 0), ct),
            byRole.ToDictionary(r => r.Key, r => r.Count));
    }

    /// <summary>Toutes les annonces de la plateforme, avec filtres (admin).</summary>
    public async Task<AdminAnnouncementPage> ListAllAsync(
        Caller caller, AnnouncementStatus? status, AnnouncementCategory? category, bool? expired, string? q, int page, CancellationToken ct)
    {
        EnsureAdmin(caller);
        var now = clock.GetUtcNow();
        const int size = 20;
        page = Math.Max(1, page);
        var query = db.Announcements.AsNoTracking().Where(a => a.Status != AnnouncementStatus.Supprimee);
        if (status is { } s) query = query.Where(a => a.Status == s);
        if (category is { } c) query = query.Where(a => a.Category == c);
        if (expired is { } e) query = e ? query.Where(a => a.ExpiresAt != null && a.ExpiresAt <= now) : query.Where(a => a.ExpiresAt == null || a.ExpiresAt > now);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var pattern = $"%{q.Trim().Replace("%", "\\%").Replace("_", "\\_")}%";
            query = query.Where(a => EF.Functions.ILike(a.Title, pattern) || EF.Functions.ILike(a.AuthorLastName, pattern) || EF.Functions.ILike(a.AuthorFirstName, pattern));
        }

        var total = await query.CountAsync(ct);
        var items = await query.Include(a => a.Targets).Include(a => a.Files)
            .OrderByDescending(a => a.CreatedAt).Skip((page - 1) * size).Take(size).ToListAsync(ct);
        return new AdminAnnouncementPage(items.Select(a => Summary(a, caller, now, DateTimeOffset.MaxValue)).ToList(), total, page, size);
    }

    // ======================= Utilitaires (partagés avec les commentaires et le fil) =======================

    internal AnnouncementSummary Summary(Announcement a, Caller caller, DateTimeOffset now, DateTimeOffset since) =>
        new(a.Id, a.Title, Excerpt(a.Body), a.Category, AuthorNames.Display(a.AuthorFirstName, a.AuthorLastName, a.AuthorRole.ToString()),
            a.AuthorRole, a.Targets.Select(t => t.Label).ToList(), a.IsImportant, a.Status == AnnouncementStatus.Visible && a.IsPinnedAt(now),
            a.PinnedUntil, a.ExpiresAt, a.IsExpiredAt(now), a.CreatedAt, a.EditedAt, a.Files.Count(f => !f.BlobDeleted), a.CommentCount,
            a.Status, a.AuthorId == caller.UserId, a.AuthorId != caller.UserId && a.CreatedAt > since, a.LastCommentAt);

    internal static ContentReport NewReport(ReportedContent type, Guid id, Caller caller, ContentReportRequest request) => new()
    {
        Id = Guid.CreateVersion7(),
        TargetType = type,
        TargetId = id,
        ReporterId = caller.UserId,
        Reason = request.Reason,
        Comment = string.IsNullOrWhiteSpace(request.Comment) ? null : Truncate(request.Comment.Trim(), AnnouncementLimits.ReportCommentMax),
        CreatedAt = DateTimeOffset.UtcNow,
    };

    internal async Task LogAsync(Caller caller, ReportedContent type, Guid id, ModerationActionType action, ContentModerationRequest request, CancellationToken ct)
    {
        var me = await users.FindAsync(caller.UserId, ct);
        var role = caller.IsAdmin ? "admin" : caller.IsDelegate ? "délégué" : "auteur de l'annonce";
        db.Moderation.Add(new ModerationLog
        {
            Id = Guid.CreateVersion7(clock.GetUtcNow()),
            TargetType = type,
            TargetId = id,
            ModeratorId = caller.UserId,
            ModeratorName = me is null ? caller.Role : $"{me.FirstName} {me.LastName} ({role})",
            Action = action,
            Reason = request.Reason,
            Note = string.IsNullOrWhiteSpace(request.Note) ? null : Truncate(request.Note.Trim(), 500),
            CreatedAt = clock.GetUtcNow(),
        });
    }

    internal async Task DeactivateReportsAsync(ReportedContent type, Guid id, CancellationToken ct)
    {
        foreach (var report in await db.Reports.Where(r => r.TargetType == type && r.TargetId == id && r.Active).ToListAsync(ct))
        {
            report.Active = false;
        }
    }

    internal static AnnouncementException NotFound() => new(404, "announcement_not_found", "Annonce introuvable.");

    internal static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];

    private async Task<Announcement> LoadOwnAsync(Caller caller, Guid id, CancellationToken ct)
    {
        var a = await db.Announcements.Include(x => x.Targets).Include(x => x.Files)
            .FirstOrDefaultAsync(x => x.Id == id && x.AuthorId == caller.UserId && x.Status != AnnouncementStatus.Supprimee, ct)
            ?? throw NotFound();
        return a.Status == AnnouncementStatus.Visible
            ? a
            : throw new AnnouncementException(409, "not_editable", "Cette annonce a été retirée : elle ne peut plus être modifiée.");
    }

    private async Task<List<(TargetSpec Spec, string Label)>> ResolveTargetsAsync(Caller caller, IReadOnlyList<TargetRequest>? requested, CancellationToken ct)
    {
        if (requested is null || requested.Count == 0)
        {
            throw new AnnouncementException(400, "targets_required", "Choisis au moins une cible.");
        }

        if (requested.Count > AnnouncementLimits.MaxTargets)
        {
            throw new AnnouncementException(400, "too_many_targets", $"{AnnouncementLimits.MaxTargets} cibles au maximum.");
        }

        var classes = await groups.ListSelectableAsync(ct);
        var result = new List<(TargetSpec Spec, string Label)>();
        foreach (var r in requested)
        {
            var spec = Normalize(r, classes);
            if (!PublishPolicy.CanTarget(caller.Role, caller.Class, spec))
            {
                throw new AnnouncementException(403, "target_not_allowed", caller.IsDelegate
                    ? "Un délégué ne peut viser que sa classe, son TD, sa section ou son niveau."
                    : "« Toute la fac » est réservé à l'administration.");
            }

            if (!result.Any(x => x.Spec == spec))
            {
                result.Add((spec, TargetRules.Label(spec, classes.FirstOrDefault(g => g.Id == spec.GroupId)?.FullName)));
            }
        }

        return result;
    }

    /// <summary>Vérifie qu'au moins une classe active correspond, et ne garde que les champs utiles à la portée.</summary>
    private static TargetSpec Normalize(TargetRequest r, IReadOnlyList<GroupInfo> classes)
    {
        var program = string.IsNullOrWhiteSpace(r.Program) ? null : r.Program.Trim().ToUpperInvariant();
        var section = string.IsNullOrWhiteSpace(r.Section) ? null : r.Section.Trim();
        IEnumerable<GroupInfo> matches = classes;
        TargetSpec spec;
        switch (r.Kind)
        {
            case TargetKind.Fac:
                return new TargetSpec(TargetKind.Fac, null, null, null, null, null);
            case TargetKind.Filiere:
                spec = new TargetSpec(r.Kind, program, null, null, null, null);
                matches = classes.Where(g => g.Program == program);
                break;
            case TargetKind.Niveau:
                spec = new TargetSpec(r.Kind, program, r.Level, null, null, null);
                matches = classes.Where(g => g.Program == program && g.Level == r.Level);
                break;
            case TargetKind.Section:
                spec = new TargetSpec(r.Kind, program, r.Level, section, null, null);
                matches = classes.Where(g => g.Program == program && g.Level == r.Level && section != null && g.Section == section);
                break;
            case TargetKind.Td:
                matches = classes.Where(g => g.Program == program && g.Level == r.Level && r.Td != null && g.Td == r.Td);
                spec = new TargetSpec(r.Kind, program, r.Level, matches.FirstOrDefault()?.Section, r.Td, null);
                break;
            case TargetKind.Classe:
                var group = classes.FirstOrDefault(g => g.Id == r.GroupId)
                    ?? throw new AnnouncementException(400, "unknown_target", "Classe introuvable.");
                return new TargetSpec(TargetKind.Classe, group.Program, group.Level, group.Section, group.Td, group.Id);
            default:
                throw new AnnouncementException(400, "unknown_target", "Cible inconnue.");
        }

        return matches.Any() ? spec : throw new AnnouncementException(400, "unknown_target", "Aucune classe ne correspond à cette cible.");
    }

    private static AnnouncementTarget ToEntity(Guid announcementId, TargetSpec t, string label, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        AnnouncementId = announcementId,
        Kind = t.Kind,
        Program = t.Program,
        Level = t.Level,
        Section = t.Section,
        Td = t.Td,
        GroupId = t.GroupId,
        Label = Truncate(label, 120),
    };

    private static TargetDto Dto(TargetSpec t, string? className = null) =>
        new(t.Kind, t.Program, t.Level, t.Section, t.Td, t.GroupId, TargetRules.Label(t, className));

    private (DateTimeOffset? PinnedUntil, DateTimeOffset? ExpiresAt) ValidateDates(AnnouncementRequest request, DateTimeOffset now)
    {
        // Dates reçues avec le fuseau du navigateur (ex : +01:00) : stockées en UTC (exigence de PostgreSQL).
        request = request with { PinnedUntil = request.PinnedUntil?.ToUniversalTime(), ExpiresAt = request.ExpiresAt?.ToUniversalTime() };
        if (request.ExpiresAt is { } expires && expires <= now)
        {
            throw new AnnouncementException(400, "invalid_expiry", "La date d'expiration doit être dans le futur.");
        }

        if (!request.IsImportant)
        {
            return (null, request.ExpiresAt);
        }

        if (request.PinnedUntil is not { } pin || pin <= now)
        {
            throw new AnnouncementException(400, "invalid_pin", "Une annonce importante doit être épinglée jusqu'à une date future.");
        }

        if (pin > now.AddDays(AnnouncementLimits.MaxPinDays).AddMinutes(5))
        {
            throw new AnnouncementException(400, "invalid_pin", $"Épinglage limité à {AnnouncementLimits.MaxPinDays} jours.");
        }

        if (request.ExpiresAt is { } e && pin > e)
        {
            throw new AnnouncementException(400, "invalid_pin", "L'épinglage doit se terminer avant l'expiration de l'annonce.");
        }

        return (pin, request.ExpiresAt);
    }

    /// <summary>Un délégué ne peut avoir qu'une seule annonce épinglée active à la fois.</summary>
    private async Task EnsurePinAllowedAsync(Caller caller, Guid? exceptId, CancellationToken ct)
    {
        if (caller.IsDelegate && await ActivePinsAsync(caller.UserId, exceptId, ct) >= AnnouncementLimits.MaxActivePinsForDelegate)
        {
            throw new AnnouncementException(409, "pin_limit",
                "Tu as déjà une annonce épinglée : retire l'option « Important » de l'autre annonce ou attends la fin de son épinglage.");
        }
    }

    private Task<int> ActivePinsAsync(Guid authorId, Guid? exceptId, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        return db.Announcements.CountAsync(a => a.AuthorId == authorId && a.Id != exceptId && a.Status == AnnouncementStatus.Visible
            && a.IsImportant && a.PinnedUntil > now && (a.ExpiresAt == null || a.ExpiresAt > now), ct);
    }

    private async Task AttachFilesAsync(Caller caller, Announcement a, IReadOnlyList<Guid> fileIds, CancellationToken ct)
    {
        var ids = fileIds.Distinct().ToList();
        if (ids.Count > AnnouncementLimits.MaxFiles)
        {
            throw new AnnouncementException(400, "too_many_files", $"{AnnouncementLimits.MaxFiles} pièces jointes au maximum.");
        }

        var files = await db.Files.Where(f => ids.Contains(f.Id) && !f.BlobDeleted).ToListAsync(ct);
        for (var i = 0; i < ids.Count; i++)
        {
            var file = files.FirstOrDefault(f => f.Id == ids[i]);
            if (file is null || file.UploadedBy != caller.UserId || (file.AnnouncementId is { } other && other != a.Id))
            {
                throw new AnnouncementException(404, "file_not_found", "Pièce jointe introuvable : renvoie-la.");
            }

            if (file.AnnouncementId is null)
            {
                file.AnnouncementId = a.Id;
                if (!a.Files.Contains(file)) a.Files.Add(file);
            }

            file.Position = i;
        }
    }

    private async Task DeleteBlobsAsync(Announcement a, CancellationToken ct)
    {
        foreach (var file in a.Files.Where(f => !f.BlobDeleted))
        {
            await storage.DeleteAsync(file.StorageKey, ct);
            file.BlobDeleted = true;
        }
    }

    private static (string Title, string Body) ValidateText(string? title, string? body)
    {
        var t = (title ?? string.Empty).Trim();
        if (t.Length is < AnnouncementLimits.TitleMin or > AnnouncementLimits.TitleMax)
        {
            throw new AnnouncementException(400, "invalid_title", $"Le titre doit faire entre {AnnouncementLimits.TitleMin} et {AnnouncementLimits.TitleMax} caractères.");
        }

        var b = AnnouncementText.Normalize(body);
        if (b.Length is 0 or > AnnouncementLimits.BodyMax)
        {
            throw new AnnouncementException(400, "invalid_body", $"Le texte est obligatoire et limité à {AnnouncementLimits.BodyMax} caractères.");
        }

        return (t, b);
    }

    private static void EnsurePublisher(Caller caller)
    {
        if (!PublishPolicy.CanPublish(caller.Role))
        {
            throw new AnnouncementException(403, "not_publisher", "Seuls l'administration, les enseignants et les délégués publient des annonces.");
        }
    }

    private static void EnsureAdmin(Caller caller)
    {
        if (!caller.IsAdmin)
        {
            throw new AnnouncementException(403, "admin_only", "Réservé à l'administration.");
        }
    }

    /// <summary>Extrait du texte sans la syntaxe Markdown (fil, listes).</summary>
    internal static string Excerpt(string body)
    {
        var plain = new StringBuilder();
        foreach (var line in body.Split('\n'))
        {
            var l = line.Trim().TrimStart('-', '*', '•').Trim();
            l = System.Text.RegularExpressions.Regex.Replace(l, @"^\d+[.)]\s*", string.Empty);
            l = System.Text.RegularExpressions.Regex.Replace(l, @"\[([^\]]*)\]\([^)]*\)", "$1").Replace("**", string.Empty);
            if (l.Length == 0) continue;
            if (plain.Length > 0) plain.Append(' ');
            plain.Append(l);
            if (plain.Length > 220) break;
        }

        var text = plain.ToString();
        return text.Length <= 200 ? text : text[..200].TrimEnd() + "…";
    }

    private static string SafeFileName(string name, FileKind kind)
    {
        var baseName = Path.GetFileNameWithoutExtension(Path.GetFileName(name ?? string.Empty));
        var builder = new StringBuilder();
        foreach (var c in baseName.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            builder.Append(char.IsLetterOrDigit(c) || c is ' ' or '-' or '_' or '.' ? c : ' ');
        }

        var clean = string.Join(' ', builder.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return Truncate(clean.Length == 0 ? "piece-jointe" : clean, 120) + FileSniffer.Extension(kind);
    }

    private DateTimeOffset StartOfDay()
    {
        var local = TimeZoneInfo.ConvertTime(clock.GetUtcNow(), Tunis);
        return new DateTimeOffset(local.Date, local.Offset).ToUniversalTime();
    }

    private static AnnouncementException TooLarge() =>
        new(413, "file_too_large", $"Fichier trop lourd : {FileLimits.MaxFileBytes / 1024 / 1024} Mo au maximum.");

    [LoggerMessage(Level = LogLevel.Information, Message = "Annonce {AnnouncementId} publiée par {AuthorId} ({Targets} cible(s)).")]
    private partial void LogPublished(Guid announcementId, Guid authorId, int targets);

    [LoggerMessage(Level = LogLevel.Information, Message = "Annonce {AnnouncementId} retirée par {ModeratorId}.")]
    private partial void LogRemoved(Guid announcementId, Guid moderatorId);
}
