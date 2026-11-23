using FsmHub.Modules.Announcements.Domain;
using FsmHub.Modules.Identity.Contracts;
using FsmHub.Modules.Network.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FsmHub.Modules.Announcements.Application;

/// <summary>
/// Commentaires sous les annonces : comptes vérifiés, 30 par heure et par compte. Même modération que les
/// ressources : masquage à 3 signalements, retrait par le délégué du niveau de l'auteur ou l'admin, trace.
/// L'auteur de l'annonce peut supprimer les commentaires sous son annonce.
/// </summary>
internal sealed partial class CommentService(
    IAnnouncementsDb db,
    AnnouncementService announcements,
    IUserDirectory users,
    IBlockList blocks,
    IProfileDirectory profiles,
    IPostingSuspension suspensions,
    AnnouncementNotifications notifications,
    TimeProvider clock,
    ILogger<CommentService> logger)
{
    public async Task<IReadOnlyList<CommentDto>> ListAsync(Caller caller, Guid announcementId, CancellationToken ct)
    {
        var a = await announcements.LoadReadableAsync(caller, announcementId, ct);
        var comments = await db.Comments.AsNoTracking()
            .Where(c => c.AnnouncementId == announcementId
                && (c.Status == CommentStatus.Visible || (c.Status == CommentStatus.Masque && c.AuthorId == caller.UserId)))
            .OrderBy(c => c.CreatedAt).Take(500).ToListAsync(ct);
        // Blocage : les commentaires des comptes bloqués (dans un sens ou l'autre) sont masqués ; l'annonce reste visible.
        var hidden = await blocks.HiddenForAsync(caller.UserId, ct);
        comments = comments.Where(c => !hidden.Contains(c.AuthorId)).ToList();
        var cards = await profiles.CardsAsync(caller.UserId, comments.Select(c => c.AuthorId), ct);
        var ids = comments.Select(c => c.Id).ToList();
        var reported = await db.Reports.AsNoTracking()
            .Where(r => r.TargetType == ReportedContent.Commentaire && ids.Contains(r.TargetId) && r.ReporterId == caller.UserId && r.Active)
            .Select(r => r.TargetId).ToListAsync(ct);
        return comments.Select(c => ToDto(c, a, caller, reported.Contains(c.Id), cards.GetValueOrDefault(c.AuthorId))).ToList();
    }

    public async Task<CommentDto> CreateAsync(Caller caller, Guid announcementId, CommentRequest request, CancellationToken ct)
    {
        var a = await announcements.LoadReadableAsync(caller, announcementId, ct);
        if (a.Status != AnnouncementStatus.Visible)
        {
            throw AnnouncementService.NotFound();
        }

        if (!a.CommentsEnabled)
        {
            throw new AnnouncementException(409, "comments_disabled", "L'auteur a désactivé les commentaires sur cette annonce.");
        }

        if (await suspensions.ActiveAsync(caller.UserId, ct) is { } ban)
        {
            throw new AnnouncementException(403, "posting_suspended",
                $"Publication suspendue jusqu'au {ban.Until.ToOffset(TimeSpan.FromHours(1)):dd/MM/yyyy à HH:mm}" + (ban.Reason is { } r ? $" : {r}" : "."));
        }

        var body = AnnouncementText.Normalize(request.Body);
        if (body.Length is 0 or > AnnouncementLimits.CommentMax)
        {
            throw new AnnouncementException(400, "invalid_comment", $"Le commentaire est limité à {AnnouncementLimits.CommentMax} caractères.");
        }

        // Anti-spam : comptés en base sur une heure glissante, commentaires supprimés compris.
        var now = clock.GetUtcNow();
        var since = now.AddHours(-1);
        if (await db.Comments.CountAsync(c => c.AuthorId == caller.UserId && c.CreatedAt > since, ct) >= AnnouncementLimits.HourlyComments)
        {
            LogRateLimited(caller.UserId);
            throw new AnnouncementException(429, "comment_rate_limited",
                $"Tu as écrit {AnnouncementLimits.HourlyComments} commentaires en une heure : réessaie un peu plus tard.");
        }

        Guid? parentId = null;
        if (request.ParentId is { } requested)
        {
            var parent = await db.Comments.AsNoTracking()
                .Where(c => c.Id == requested && c.AnnouncementId == announcementId && c.Status == CommentStatus.Visible)
                .Select(c => new { c.Id, c.ParentId }).FirstOrDefaultAsync(ct)
                ?? throw new AnnouncementException(404, "parent_comment_not_found", "Le commentaire auquel tu réponds n'existe plus.");
            parentId = parent.ParentId ?? parent.Id; // un seul niveau de réponses
        }

        var me = await users.FindAsync(caller.UserId, ct);
        var comment = new Comment
        {
            Id = Guid.CreateVersion7(now),
            AnnouncementId = announcementId,
            ParentId = parentId,
            AuthorId = caller.UserId,
            AuthorFirstName = me?.FirstName ?? "?",
            AuthorLastName = me?.LastName ?? string.Empty,
            AuthorRole = caller.Role,
            AuthorProgram = caller.Class.Program,
            AuthorLevel = caller.Class.Level,
            Body = body,
            Status = CommentStatus.Visible,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.Comments.Add(comment);
        a.CommentCount++;
        a.LastCommentAt = now;
        await db.SaveChangesAsync(ct);
        var parentAuthor = parentId is { } pid ? await db.Comments.Where(x => x.Id == pid).Select(x => (Guid?)x.AuthorId).FirstOrDefaultAsync(ct) : null;
        if (parentAuthor is { } pa && parentId is { } replied)
        {
            await notifications.RepliedAsync(a, replied, pa, caller.UserId, ct);
        }

        if (parentAuthor != a.AuthorId)
        {
            await notifications.CommentedAsync(a, caller.UserId, ct);
        }
        var card = (await profiles.CardsAsync(caller.UserId, [caller.UserId], ct)).GetValueOrDefault(caller.UserId);
        return ToDto(comment, a, caller, reportedByMe: false, card);
    }

    /// <summary>Par son auteur, ou par l'auteur de l'annonce (tracé).</summary>
    public async Task DeleteAsync(Caller caller, Guid commentId, CancellationToken ct)
    {
        var c = await db.Comments.FirstOrDefaultAsync(x => x.Id == commentId && (x.Status == CommentStatus.Visible || x.Status == CommentStatus.Masque), ct)
            ?? throw NotFound();
        var a = await db.Announcements.FirstAsync(x => x.Id == c.AnnouncementId, ct);
        var counted = WasCounted(c);
        if (c.AuthorId == caller.UserId)
        {
            c.Status = CommentStatus.Supprime;
        }
        else if (a.AuthorId == caller.UserId)
        {
            c.Status = CommentStatus.SupprimeParAuteurAnnonce;
            await announcements.LogAsync(caller, ReportedContent.Commentaire, c.Id, ModerationActionType.SuppressionParAuteur,
                new ContentModerationRequest(null, "Supprimé par l'auteur de l'annonce"), ct);
        }
        else
        {
            throw new AnnouncementException(403, "not_allowed", "Seul l'auteur du commentaire ou de l'annonce peut le supprimer.");
        }

        if (counted) a.CommentCount = Math.Max(0, a.CommentCount - 1);
        c.UpdatedAt = clock.GetUtcNow();
        await announcements.DeactivateReportsAsync(ReportedContent.Commentaire, c.Id, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task ReportAsync(Caller caller, Guid commentId, ContentReportRequest request, CancellationToken ct)
    {
        var c = await db.Comments.FirstOrDefaultAsync(x => x.Id == commentId && x.Status == CommentStatus.Visible, ct) ?? throw NotFound();
        var a = await announcements.LoadReadableAsync(caller, c.AnnouncementId, ct);
        if (c.AuthorId == caller.UserId)
        {
            throw new AnnouncementException(400, "own_content", "Tu ne peux pas signaler ton propre commentaire.");
        }

        if (await db.Reports.AnyAsync(r => r.TargetType == ReportedContent.Commentaire && r.TargetId == commentId && r.ReporterId == caller.UserId && r.Active, ct))
        {
            throw new AnnouncementException(409, "already_reported", "Tu as déjà signalé ce commentaire.");
        }

        db.Reports.Add(AnnouncementService.NewReport(ReportedContent.Commentaire, commentId, caller, request));
        c.ReportCount++;
        if (c.ReportCount >= ModerationRules.ReportsToHide)
        {
            c.Status = CommentStatus.Masque;
            c.UpdatedAt = clock.GetUtcNow();
            a.CommentCount = Math.Max(0, a.CommentCount - 1);
            db.Moderation.Add(new ModerationLog
            {
                Id = Guid.CreateVersion7(),
                TargetType = ReportedContent.Commentaire,
                TargetId = commentId,
                ModeratorName = "Automatique",
                Action = ModerationActionType.MasquageAutomatique,
                Note = $"{c.ReportCount} signalements",
                CreatedAt = clock.GetUtcNow(),
            });
            LogAutoHidden(commentId, c.ReportCount);
        }

        await db.SaveChangesAsync(ct);
        if (c.Status == CommentStatus.Masque && c.ReportCount == ModerationRules.ReportsToHide)
        {
            await notifications.HiddenAsync(c.AuthorId, c.AnnouncementId, ct);
        }

        await notifications.CommentQueueAsync(c.AuthorProgram, c.AuthorLevel, ct);
    }

    public async Task<IReadOnlyList<ReportedCommentItem>> QueueAsync(Caller caller, CancellationToken ct)
    {
        if (!caller.IsAdmin && !(caller.IsDelegate && caller.Class.Program is not null))
        {
            throw new AnnouncementException(403, "not_moderator", "Réservé aux délégués et à l'administration.");
        }

        var query = db.Comments.AsNoTracking()
            .Where(c => c.Status == CommentStatus.Masque || (c.Status == CommentStatus.Visible && c.ReportCount > 0));
        if (!caller.IsAdmin)
        {
            query = query.Where(c => c.AuthorProgram == caller.Class.Program && c.AuthorLevel == caller.Class.Level);
        }

        var items = await query.OrderByDescending(c => c.Status == CommentStatus.Masque).ThenByDescending(c => c.ReportCount)
            .Take(100).ToListAsync(ct);
        var ids = items.Select(c => c.Id).ToList();
        var announcementIds = items.Select(c => c.AnnouncementId).Distinct().ToList();
        var titles = await db.Announcements.AsNoTracking().Where(a => announcementIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, a => a.Title, ct);
        var reports = await db.Reports.AsNoTracking()
            .Where(r => r.TargetType == ReportedContent.Commentaire && ids.Contains(r.TargetId) && r.Active).ToListAsync(ct);
        return items.Select(c =>
        {
            var mine = reports.Where(r => r.TargetId == c.Id).ToList();
            return new ReportedCommentItem(c.Id, c.AnnouncementId, titles.GetValueOrDefault(c.AnnouncementId, "?"),
                $"{c.AuthorFirstName} {c.AuthorLastName}".Trim(), c.AuthorProgram, c.AuthorLevel, c.Body, c.Status, c.CreatedAt, mine.Count,
                mine.GroupBy(r => r.Reason).ToDictionary(g => g.Key, g => g.Count()),
                mine.Where(r => r.Comment is not null).Select(r => r.Comment!).ToList());
        }).ToList();
    }

    public async Task RemoveAsync(Caller caller, Guid commentId, ContentModerationRequest request, CancellationToken ct)
    {
        var c = await LoadForModerationAsync(caller, commentId, ct);
        if (string.IsNullOrWhiteSpace(request.Note))
        {
            throw new AnnouncementException(400, "note_required", "Indique pourquoi le commentaire est retiré.");
        }

        var a = await db.Announcements.FirstAsync(x => x.Id == c.AnnouncementId, ct);
        if (WasCounted(c)) a.CommentCount = Math.Max(0, a.CommentCount - 1);
        c.Status = CommentStatus.Retire;
        c.ReportCount = 0;
        c.UpdatedAt = clock.GetUtcNow();
        await announcements.LogAsync(caller, ReportedContent.Commentaire, commentId, ModerationActionType.Retrait, request, ct);
        await announcements.DeactivateReportsAsync(ReportedContent.Commentaire, commentId, ct);
        await db.SaveChangesAsync(ct);
        await notifications.RemovedAsync(c.AuthorId, "commentaire", request.Note, ct);
    }

    public async Task RestoreAsync(Caller caller, Guid commentId, ContentModerationRequest request, CancellationToken ct)
    {
        var c = await LoadForModerationAsync(caller, commentId, ct);
        var a = await db.Announcements.FirstAsync(x => x.Id == c.AnnouncementId, ct);
        if (c.Status == CommentStatus.Masque) a.CommentCount++;
        c.Status = CommentStatus.Visible;
        c.ReportCount = 0;
        c.UpdatedAt = clock.GetUtcNow();
        await announcements.LogAsync(caller, ReportedContent.Commentaire, commentId, ModerationActionType.Restauration, request, ct);
        await announcements.DeactivateReportsAsync(ReportedContent.Commentaire, commentId, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<ModerationLogDto>> HistoryAsync(Caller caller, Guid commentId, CancellationToken ct)
    {
        await LoadForModerationAsync(caller, commentId, ct, anyStatus: true);
        return await announcements.HistoryAsync(caller, ReportedContent.Commentaire, commentId, ct);
    }

    private async Task<Comment> LoadForModerationAsync(Caller caller, Guid id, CancellationToken ct, bool anyStatus = false)
    {
        var c = await db.Comments.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw NotFound();
        if (!ModerationRules.CanModerateLevel(caller.IsAdmin, caller.IsDelegate, caller.Class.Program, caller.Class.Level, c.AuthorProgram, c.AuthorLevel))
        {
            throw new AnnouncementException(403, "not_moderator", "Tu ne modères pas les commentaires de ce niveau.");
        }

        return anyStatus || c.Status is CommentStatus.Visible or CommentStatus.Masque
            ? c
            : throw new AnnouncementException(409, "not_moderable", "Ce commentaire n'est plus en ligne.");
    }

    private static bool WasCounted(Comment c) => c.Status == CommentStatus.Visible;

    private static CommentDto ToDto(Comment c, Announcement a, Caller caller, bool reportedByMe, ProfileCard? card = null)
    {
        var mine = c.AuthorId == caller.UserId;
        return new CommentDto(c.Id, AuthorNames.Display(c.AuthorFirstName, c.AuthorLastName, c.AuthorRole), c.AuthorRole, c.Body, c.CreatedAt,
            c.Status, mine, mine || a.AuthorId == caller.UserId, !mine && c.Status == CommentStatus.Visible && !reportedByMe, reportedByMe, c.ParentId,
            card?.Handle, card?.AvatarUrl);
    }

    private static AnnouncementException NotFound() => new(404, "comment_not_found", "Commentaire introuvable.");

    [LoggerMessage(Level = LogLevel.Information, Message = "Commentaire {CommentId} masqué automatiquement ({Reports} signalements).")]
    private partial void LogAutoHidden(Guid commentId, int reports);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Anti-spam : le compte {UserId} a atteint la limite de commentaires par heure.")]
    private partial void LogRateLimited(Guid userId);
}
