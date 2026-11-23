using System.Text.RegularExpressions;
using FsmHub.Modules.Communities.Contracts;
using FsmHub.Modules.Communities.Domain;
using FsmHub.Modules.Network.Contracts;
using FsmHub.SharedKernel.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FsmHub.Modules.Communities.Application;

/// <summary>
/// Publications des clubs et des groupes : texte (Markdown limité), images, lien YouTube / Facebook, vidéo envoyée
/// (clubs validés), événements, commentaires, signalements et modération.
/// </summary>
internal sealed partial class PostService(
    ICommunitiesDb db,
    CommunityService communities,
    IDocumentProcessor processor,
    IFileStorage storage,
    IHourlyQuota quota,
    IBlockList blocks,
    IProfileDirectory profiles,
    IPostingSuspension suspensions,
    CommunityNotifications notifications,
    VideoQueueSignal videoQueue,
    TimeProvider clock,
    ILogger<PostService> logger)
{
    private const int PageSize = 20;

    // ======================= Fichiers =======================

    /// <summary>Image d'une publication ou logo (JPG, PNG ≤ 20 Mo) : compressée, sans EXIF.</summary>
    public async Task<UploadedImageResponse> UploadImageAsync(CommunityCaller caller, Guid? communityId, MediaKind kind, byte[] content, CancellationToken ct)
    {
        if (kind == MediaKind.Image)
        {
            var (c, me) = await communities.ReadableAsync(caller, communityId ?? Guid.Empty, ct);
            if (c.Status != CommunityStatus.Actif || !CommunityPolicy.CanPublish(c.Kind, me?.Role ?? CommunityRole.Aucun, me?.Membership ?? Membership.Aucun))
            {
                throw new CommunityException(403, "cannot_publish", "Tu ne peux pas publier ici.");
            }
        }

        if (!await quota.TryAcquireAsync("community-images", caller.UserId, 120))
        {
            throw new CommunityException(429, "upload_rate_limited", "Trop d'images envoyées en une heure : réessaie plus tard.");
        }

        if (content.LongLength is 0 or > FileLimits.MaxFileBytes)
        {
            throw new CommunityException(413, "file_too_large", "Image trop lourde : 20 Mo au maximum.");
        }

        var detected = FileSniffer.Detect(content);
        if (detected is not (FileKind.Jpeg or FileKind.Png))
        {
            throw new CommunityException(415, "images_only", "Formats acceptés : JPG et PNG.");
        }

        var processed = processor.Prepare(content, detected.Value);
        var now = clock.GetUtcNow();
        var id = Guid.CreateVersion7(now);
        var media = new PostMedia
        {
            Id = id,
            CommunityId = communityId ?? Guid.Empty,
            UploadedBy = caller.UserId,
            Kind = kind,
            StorageKey = $"communities/images/{now:yyyy/MM}/{id:N}{FileSniffer.Extension(processed.Kind)}",
            ContentType = FileSniffer.ContentType(processed.Kind),
            SizeBytes = processed.Content.LongLength,
            CreatedAt = now,
        };
        await storage.UploadAsync(media.StorageKey, new MemoryStream(processed.Content), media.ContentType, ct);
        db.Media.Add(media);
        await db.SaveChangesAsync(ct);
        return new UploadedImageResponse(id, await UrlAsync(media.StorageKey, media.ContentType), null, null);
    }

    /// <summary>
    /// Vidéo envoyée (clubs validés, équipe du club) : 200 Mo et 2 minutes au plus, quota du club respecté.
    /// L'original est stocké puis recompressé en arrière-plan (une vidéo à la fois).
    /// </summary>
    public async Task<UploadedVideoResponse> UploadVideoAsync(
        CommunityCaller caller, Guid communityId, string localPath, long size, string fileName, IVideoTranscoder probe, CancellationToken ct)
    {
        var (c, me) = await communities.ReadableAsync(caller, communityId, ct);
        if (!c.IsClub || c.Status != CommunityStatus.Actif || me is null || me.Role == CommunityRole.Aucun)
        {
            throw new CommunityException(403, "video_not_allowed", "L'envoi de vidéos est réservé à l'équipe des clubs validés.");
        }

        if (size is 0 or > CommunityLimits.VideoMaxBytes)
        {
            throw new CommunityException(413, "video_too_large", "Vidéo trop lourde : 200 Mo au maximum.");
        }

        var info = await probe.ProbeAsync(localPath, ct)
            ?? throw new CommunityException(415, "unreadable_video", "Vidéo illisible : envoie un fichier MP4, MOV ou WebM.");
        if (info.DurationSeconds > CommunityLimits.VideoMaxSeconds + 0.5)
        {
            throw new CommunityException(400, "video_too_long", "Vidéo trop longue : 2 minutes au maximum.");
        }

        // Quota : tailles finales des vidéos prêtes + originaux en attente (réservés jusqu'à la recompression).
        var reserved = await db.Media.Where(m => m.CommunityId == communityId && m.Kind == MediaKind.Video
                && (m.VideoState == VideoState.EnAttente || m.VideoState == VideoState.EnCours))
            .SumAsync(m => (long?)m.RawSizeBytes, ct) ?? 0;
        if (c.VideoUsedBytes + reserved + size > c.VideoQuotaBytes)
        {
            throw new CommunityException(409, "video_quota_exceeded",
                $"Quota vidéo du club atteint ({c.VideoUsedBytes / 1024 / 1024} Mo utilisés sur {c.VideoQuotaBytes / 1024 / 1024} Mo).");
        }

        var now = clock.GetUtcNow();
        var id = Guid.CreateVersion7(now);
        var extension = Path.GetExtension(fileName) is { Length: > 1 and <= 5 } e && Regex.IsMatch(e, @"^\.[A-Za-z0-9]+$") ? e.ToLowerInvariant() : ".mp4";
        var media = new PostMedia
        {
            Id = id,
            CommunityId = communityId,
            UploadedBy = caller.UserId,
            Kind = MediaKind.Video,
            RawKey = $"communities/videos/raw/{id:N}{extension}",
            ContentType = "video/mp4",
            RawSizeBytes = size,
            DurationSeconds = (int)Math.Ceiling(info.DurationSeconds),
            Width = info.Width,
            Height = info.Height,
            VideoState = VideoState.EnAttente,
            CreatedAt = now,
        };
        await using (var stream = File.OpenRead(localPath))
        {
            await storage.UploadAsync(media.RawKey, stream, "application/octet-stream", ct);
        }

        db.Media.Add(media);
        await db.SaveChangesAsync(ct);
        videoQueue.Notify();
        LogVideoQueued(id, communityId, size);
        return new UploadedVideoResponse(id, size, media.DurationSeconds ?? 0, VideoState.EnAttente);
    }

    // ======================= Publications =======================

    public async Task<PostPage> ListAsync(CommunityCaller caller, Guid communityId, DateTimeOffset? cursor, CancellationToken ct)
    {
        var (c, me) = await communities.ReadableAsync(caller, communityId, ct);
        var manager = me is not null && CommunityPolicy.CanManage(me.Role);
        if (c.Status != CommunityStatus.Actif && !manager && !caller.IsPlatformAdmin)
        {
            return new PostPage([], null);
        }

        if (!CommunityPolicy.CanSeeContent(c.Kind, me?.Membership ?? Membership.Aucun))
        {
            throw new CommunityException(403, "members_only", "Seuls les membres voient les publications de ce groupe.");
        }

        var userId = caller.UserId;
        var query = db.Posts.AsNoTracking().Include(p => p.Media).Where(p => p.CommunityId == communityId
            && (p.Status == PostStatus.Visible
                || (p.AuthorId == userId && (p.Status == PostStatus.EnTraitement || p.Status == PostStatus.Echec || p.Status == PostStatus.Masquee))
                || (manager && p.Status == PostStatus.Masquee)));
        if (cursor is { } before) query = query.Where(p => p.CreatedAt < before.ToUniversalTime());
        var posts = await query.OrderByDescending(p => p.CreatedAt).Take(PageSize).ToListAsync(ct);
        var next = posts.Count == PageSize ? posts[^1].CreatedAt : (DateTimeOffset?)null;
        if (!c.IsClub)
        {
            var hidden = await blocks.HiddenForAsync(caller.UserId, ct);
            posts = posts.Where(p => !hidden.Contains(p.AuthorId)).ToList();
        }

        var items = await DtosAsync(caller, c, me, posts, DateTimeOffset.MaxValue, ct);
        return new PostPage(items, next);
    }

    public async Task<PostDto> GetAsync(CommunityCaller caller, Guid postId, CancellationToken ct)
    {
        var (post, c, me) = await LoadReadableAsync(caller, postId, ct);
        return (await DtosAsync(caller, c, me, [post], DateTimeOffset.MaxValue, ct))[0];
    }

    public async Task<PostDto> CreateAsync(CommunityCaller caller, Guid communityId, PostRequest request, CancellationToken ct)
    {
        var (c, me) = await communities.ReadableAsync(caller, communityId, ct);
        if (c.Status != CommunityStatus.Actif || !CommunityPolicy.CanPublish(c.Kind, me?.Role ?? CommunityRole.Aucun, me?.Membership ?? Membership.Aucun))
        {
            throw new CommunityException(403, "cannot_publish", c.IsClub ? "Seule l'équipe du club publie." : "Seuls les membres du groupe publient.");
        }

        await EnsureNotSuspendedAsync(caller, ct);
        var now = clock.GetUtcNow();
        var hourAgo = now.AddHours(-1);
        if (await db.Posts.CountAsync(p => p.AuthorId == caller.UserId && p.CreatedAt > hourAgo, ct) >= CommunityLimits.HourlyPosts)
        {
            throw new CommunityException(429, "post_rate_limited", $"Au plus {CommunityLimits.HourlyPosts} publications par heure.");
        }

        var post = new Post
        {
            Id = Guid.CreateVersion7(now),
            CommunityId = communityId,
            AuthorId = caller.UserId,
            AuthorFirstName = caller.FirstName,
            AuthorLastName = caller.LastName,
            AuthorRole = caller.Role,
            Status = PostStatus.Visible,
            CreatedAt = now,
            UpdatedAt = now,
        };
        await ApplyAsync(caller, c, post, request, isNew: true, ct);
        db.Posts.Add(post);
        await db.SaveChangesAsync(ct);
        await SyncWithVideoAsync(post, ct);
        if (post.Status == PostStatus.Visible)
        {
            await notifications.NewPostAsync(c, post, ct); // vidéo : à la fin de la recompression
        }

        await notifications.ScheduleReminderAsync(c, post, now, ct);
        return (await DtosAsync(caller, c, me, [post], DateTimeOffset.MaxValue, ct))[0];
    }

    /// <summary>
    /// La vidéo a pu finir (ou échouer) pendant la création de la publication : le traitement ne connaissait pas encore
    /// la publication. On relit l'état enregistré de la vidéo pour ne pas laisser la publication « en traitement ».
    /// (Le traitement fait la vérification inverse : à eux deux, tous les ordres d'exécution sont couverts.)
    /// </summary>
    private async Task SyncWithVideoAsync(Post post, CancellationToken ct)
    {
        if (post.Status != PostStatus.EnTraitement)
        {
            return;
        }

        var state = await db.Media.AsNoTracking().Where(m => m.PostId == post.Id && m.Kind == MediaKind.Video)
            .Select(m => (VideoState?)m.VideoState).FirstOrDefaultAsync(ct);
        var next = state switch { VideoState.Prete => PostStatus.Visible, VideoState.Echec => PostStatus.Echec, _ => (PostStatus?)null };
        if (next is { } status)
        {
            await db.Posts.Where(p => p.Id == post.Id && p.Status == PostStatus.EnTraitement)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, status), ct);
            post.Status = status;
        }
    }

    public async Task<PostDto> UpdateAsync(CommunityCaller caller, Guid postId, PostRequest request, CancellationToken ct)
    {
        var (post, c, me) = await LoadReadableAsync(caller, postId, ct, tracked: true);
        if (post.AuthorId != caller.UserId || post.Status is PostStatus.Retiree or PostStatus.Supprimee || c.Status != CommunityStatus.Actif)
        {
            throw new CommunityException(403, "not_author", "Seul l'auteur peut modifier sa publication.");
        }

        await ApplyAsync(caller, c, post, request, isNew: false, ct);
        post.EditedAt = clock.GetUtcNow();
        post.UpdatedAt = post.EditedAt.Value;
        await db.SaveChangesAsync(ct);
        await notifications.ScheduleReminderAsync(c, post, post.UpdatedAt, ct); // événement déplacé : rappel recalculé
        return (await DtosAsync(caller, c, me, [post], DateTimeOffset.MaxValue, ct))[0];
    }

    /// <summary>Par l'auteur, ou par un administrateur du club ou du groupe (tracé). Les fichiers sont effacés ensuite.</summary>
    public async Task DeleteAsync(CommunityCaller caller, Guid postId, CancellationToken ct)
    {
        var (post, c, me) = await LoadReadableAsync(caller, postId, ct, tracked: true);
        var manager = me is not null && CommunityPolicy.CanManage(me.Role);
        if (post.AuthorId != caller.UserId && !manager)
        {
            throw new CommunityException(403, "not_allowed", "Seul l'auteur ou un administrateur peut supprimer cette publication.");
        }

        if (post.AuthorId != caller.UserId)
        {
            communities.Log(c.Id, post.Id, caller, CommunityAction.Suppression, "Publication supprimée par un administrateur");
        }

        ReleaseVideo(c, post);
        post.Status = PostStatus.Supprimee;
        post.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        await notifications.CancelReminderAsync(post.Id, ct);
    }

    /// <summary>« Ça m'intéresse » sur un événement (idempotent).</summary>
    public async Task<PostDto> SetInterestAsync(CommunityCaller caller, Guid postId, bool interested, CancellationToken ct)
    {
        var (post, c, me) = await LoadReadableAsync(caller, postId, ct, tracked: true);
        if (post.Kind != PostKind.Evenement || post.Status != PostStatus.Visible)
        {
            throw new CommunityException(400, "not_an_event", "Ce n'est pas un événement.");
        }

        var existing = await db.Interests.FirstOrDefaultAsync(i => i.PostId == postId && i.UserId == caller.UserId, ct);
        if (interested && existing is null)
        {
            db.Interests.Add(new EventInterest { PostId = postId, UserId = caller.UserId, CreatedAt = clock.GetUtcNow() });
            post.InterestedCount++;
        }
        else if (!interested && existing is not null)
        {
            db.Interests.Remove(existing);
            post.InterestedCount = Math.Max(0, post.InterestedCount - 1);
        }

        await db.SaveChangesAsync(ct);
        return (await DtosAsync(caller, c, me, [post], DateTimeOffset.MaxValue, ct))[0];
    }

    // ======================= Commentaires =======================

    public async Task<IReadOnlyList<PostCommentDto>> CommentsAsync(CommunityCaller caller, Guid postId, CancellationToken ct)
    {
        var (post, c, me) = await LoadReadableAsync(caller, postId, ct);
        var manager = me is not null && CommunityPolicy.CanManage(me.Role);
        var rows = await db.Comments.AsNoTracking()
            .Where(x => x.PostId == postId && (x.Status == PostCommentStatus.Visible || (x.Status == PostCommentStatus.Masque && (x.AuthorId == caller.UserId || manager))))
            .OrderBy(x => x.CreatedAt).Take(500).ToListAsync(ct);
        // Blocage : commentaires masqués dans les deux sens (y compris sous les publications d'un club).
        var hidden = await blocks.HiddenForAsync(caller.UserId, ct);
        rows = rows.Where(x => !hidden.Contains(x.AuthorId)).ToList();
        var cards = await profiles.CardsAsync(caller.UserId, rows.Select(x => x.AuthorId), ct);
        var ids = rows.Select(r => r.Id).ToList();
        var reported = (await db.Reports.AsNoTracking()
            .Where(r => r.TargetType == ReportTarget.Commentaire && ids.Contains(r.TargetId) && r.ReporterId == caller.UserId && r.Active)
            .Select(r => r.TargetId).ToListAsync(ct)).ToHashSet();
        return rows.Select(x => CommentDto(x, caller, post, manager, reported.Contains(x.Id), cards.GetValueOrDefault(x.AuthorId))).ToList();
    }

    public async Task<PostCommentDto> CommentAsync(CommunityCaller caller, Guid postId, PostCommentRequest request, CancellationToken ct)
    {
        var (post, c, me) = await LoadReadableAsync(caller, postId, ct, tracked: true);
        if (post.Status != PostStatus.Visible || c.Status != CommunityStatus.Actif)
        {
            throw new CommunityException(409, "comments_closed", "On ne peut pas commenter cette publication.");
        }

        await EnsureNotSuspendedAsync(caller, ct);
        var body = (request.Body ?? string.Empty).Replace("\r\n", "\n").Trim();
        if (body.Length is 0 or > CommunityLimits.CommentMax)
        {
            throw new CommunityException(400, "invalid_comment", $"Le commentaire est limité à {CommunityLimits.CommentMax} caractères.");
        }

        var now = clock.GetUtcNow();
        var hourAgo = now.AddHours(-1);
        if (await db.Comments.CountAsync(x => x.AuthorId == caller.UserId && x.CreatedAt > hourAgo, ct) >= CommunityLimits.HourlyComments)
        {
            throw new CommunityException(429, "comment_rate_limited", $"Tu as écrit {CommunityLimits.HourlyComments} commentaires en une heure : réessaie un peu plus tard.");
        }

        Guid? parentId = null;
        if (request.ParentId is { } requested)
        {
            var parent = await db.Comments.AsNoTracking()
                .Where(x => x.Id == requested && x.PostId == postId && x.Status == PostCommentStatus.Visible)
                .Select(x => new { x.Id, x.ParentId }).FirstOrDefaultAsync(ct)
                ?? throw new CommunityException(404, "parent_comment_not_found", "Le commentaire auquel tu réponds n'existe plus.");
            parentId = parent.ParentId ?? parent.Id; // un seul niveau de réponses
        }

        var comment = new PostComment
        {
            Id = Guid.CreateVersion7(now), PostId = postId, ParentId = parentId, CommunityId = c.Id, AuthorId = caller.UserId,
            AuthorFirstName = caller.FirstName, AuthorLastName = caller.LastName, AuthorRole = caller.Role,
            Body = body, Status = PostCommentStatus.Visible, CreatedAt = now, UpdatedAt = now,
        };
        db.Comments.Add(comment);
        post.CommentCount++;
        await db.SaveChangesAsync(ct);
        var parentAuthor = parentId is { } pid ? await db.Comments.Where(x => x.Id == pid).Select(x => (Guid?)x.AuthorId).FirstOrDefaultAsync(ct) : null;
        if (parentAuthor is { } pa && parentId is { } replied)
        {
            await notifications.RepliedAsync(c, post, replied, pa, caller.UserId, ct);
        }

        if (parentAuthor != post.AuthorId)
        {
            await notifications.CommentedAsync(c, post, caller.UserId, ct);
        }
        var myCard = (await profiles.CardsAsync(caller.UserId, [caller.UserId], ct)).GetValueOrDefault(caller.UserId);
        return CommentDto(comment, caller, post, me is not null && CommunityPolicy.CanManage(me.Role), false, myCard);
    }

    /// <summary>Par son auteur, l'auteur de la publication ou un administrateur du club / groupe (tracé).</summary>
    public async Task DeleteCommentAsync(CommunityCaller caller, Guid commentId, CancellationToken ct)
    {
        var comment = await db.Comments.FirstOrDefaultAsync(x => x.Id == commentId && (x.Status == PostCommentStatus.Visible || x.Status == PostCommentStatus.Masque), ct)
            ?? throw new CommunityException(404, "comment_not_found", "Commentaire introuvable.");
        var (post, c, me) = await LoadReadableAsync(caller, comment.PostId, ct, tracked: true);
        var manager = me is not null && CommunityPolicy.CanManage(me.Role);
        if (comment.AuthorId != caller.UserId && post.AuthorId != caller.UserId && !manager)
        {
            throw new CommunityException(403, "not_allowed", "Tu ne peux pas supprimer ce commentaire.");
        }

        if (comment.AuthorId != caller.UserId)
        {
            communities.Log(c.Id, comment.Id, caller, CommunityAction.Suppression, "Commentaire supprimé");
        }

        if (comment.Status == PostCommentStatus.Visible) post.CommentCount = Math.Max(0, post.CommentCount - 1);
        comment.Status = PostCommentStatus.Supprime;
        comment.UpdatedAt = clock.GetUtcNow();
        await DeactivateReportsAsync(ReportTarget.Commentaire, comment.Id, ct);
        await db.SaveChangesAsync(ct);
    }

    // ======================= Signalements et modération =======================

    /// <summary>Signaler une publication ou un commentaire. Masquage automatique à 3 comptes différents.</summary>
    public async Task ReportAsync(CommunityCaller caller, ReportTarget type, Guid targetId, CommunityReportRequest request, CancellationToken ct)
    {
        Guid postId, authorId;
        PostComment? comment = null;
        if (type == ReportTarget.Commentaire)
        {
            comment = await db.Comments.FirstOrDefaultAsync(x => x.Id == targetId && x.Status == PostCommentStatus.Visible, ct)
                ?? throw new CommunityException(404, "comment_not_found", "Commentaire introuvable.");
            postId = comment.PostId;
            authorId = comment.AuthorId;
        }
        else
        {
            postId = targetId;
            authorId = Guid.Empty;
        }

        var (post, c, _) = await LoadReadableAsync(caller, postId, ct, tracked: true);
        if (type == ReportTarget.Publication)
        {
            if (post.Status != PostStatus.Visible) throw new CommunityException(404, "post_not_found", "Publication introuvable.");
            authorId = post.AuthorId;
        }

        if (authorId == caller.UserId)
        {
            throw new CommunityException(400, "own_content", "Tu ne peux pas signaler ton propre contenu.");
        }

        if (await db.Reports.AnyAsync(r => r.TargetType == type && r.TargetId == targetId && r.ReporterId == caller.UserId && r.Active, ct))
        {
            throw new CommunityException(409, "already_reported", "Tu as déjà signalé ce contenu.");
        }

        var now = clock.GetUtcNow();
        db.Reports.Add(new CommunityReport
        {
            Id = Guid.CreateVersion7(now), CommunityId = c.Id, TargetType = type, TargetId = targetId, ReporterId = caller.UserId,
            Reason = request.Reason, Comment = CommunityService.Trim(request.Comment, 500), CreatedAt = now,
        });

        var count = type == ReportTarget.Commentaire ? ++comment!.ReportCount : ++post.ReportCount;
        if (count >= ModerationRules.ReportsToHide)
        {
            if (type == ReportTarget.Commentaire && comment!.Status == PostCommentStatus.Visible)
            {
                comment.Status = PostCommentStatus.Masque;
                post.CommentCount = Math.Max(0, post.CommentCount - 1);
            }
            else if (type == ReportTarget.Publication)
            {
                post.Status = PostStatus.Masquee;
            }

            db.Logs.Add(new CommunityLog
            {
                Id = Guid.CreateVersion7(now), CommunityId = c.Id, TargetId = targetId, ActorName = "Automatique",
                Action = CommunityAction.MasquageAutomatique, Note = $"{count} signalements", CreatedAt = now,
            });
        }

        await db.SaveChangesAsync(ct);
        if (count == ModerationRules.ReportsToHide)
        {
            await notifications.HiddenAsync(type == ReportTarget.Commentaire ? comment!.AuthorId : post.AuthorId,
                type == ReportTarget.Commentaire ? "commentaire" : "publication", ct);
            if (type == ReportTarget.Publication)
            {
                await notifications.CancelReminderAsync(post.Id, ct);
            }
        }

        // File de modération : publication de club → administration ; le reste → administrateurs du club / groupe.
        await (c.IsClub && type == ReportTarget.Publication ? notifications.PlatformQueueAsync(ct) : notifications.CommunityQueueAsync(c, ct));
    }

    /// <summary>
    /// File de modération d'un club ou d'un groupe (ses administrateurs) : groupe = publications et commentaires ;
    /// club = commentaires (les publications de club signalées vont à l'administration de la plateforme).
    /// </summary>
    public async Task<IReadOnlyList<ReportedItem>> CommunityQueueAsync(CommunityCaller caller, Guid communityId, CancellationToken ct)
    {
        var (c, _) = await communities.ManagedAsync(caller, communityId, ct);
        var reports = await db.Reports.AsNoTracking()
            .Where(r => r.CommunityId == communityId && r.Active && (!c.IsClub || r.TargetType == ReportTarget.Commentaire))
            .ToListAsync(ct);
        return await ItemsAsync(reports, ct);
    }

    /// <summary>Groupe : transmettre un contenu signalé à l'administration de la plateforme.</summary>
    public async Task EscalateAsync(CommunityCaller caller, ReportTarget type, Guid targetId, CancellationToken ct)
    {
        var reports = await db.Reports.Where(r => r.TargetType == type && r.TargetId == targetId && r.Active).ToListAsync(ct);
        if (reports.Count == 0) throw new CommunityException(404, "report_not_found", "Aucun signalement actif.");
        var (c, _) = await communities.ManagedAsync(caller, reports[0].CommunityId, ct);
        var now = clock.GetUtcNow();
        foreach (var r in reports.Where(r => r.EscalatedAt is null)) r.EscalatedAt = now;
        communities.Log(c.Id, targetId, caller, CommunityAction.Escalade, "Transmis à l'administration");
        await db.SaveChangesAsync(ct);
        await notifications.PlatformQueueAsync(ct);
    }

    /// <summary>
    /// File de l'administration : publications de club signalées, et contenus de groupe transmis (manuellement ou
    /// après 72 h sans traitement). Seuls les éléments signalés sont visibles, même dans un groupe secret.
    /// </summary>
    public async Task<IReadOnlyList<ReportedItem>> PlatformQueueAsync(CommunityCaller caller, CancellationToken ct)
    {
        CommunityService.EnsurePlatformAdmin(caller);
        var clubs = db.Communities.Where(c => c.Kind == CommunityKind.Club).Select(c => c.Id);
        var reports = await db.Reports.AsNoTracking()
            .Where(r => r.Active && (r.EscalatedAt != null || (r.TargetType == ReportTarget.Publication && clubs.Contains(r.CommunityId))))
            .ToListAsync(ct);
        return await ItemsAsync(reports, ct);
    }

    /// <summary>
    /// Retirer ou remettre en ligne (avec trace). Commentaire : administrateurs du club / groupe, ou administration.
    /// Publication de groupe : administrateurs du groupe, ou administration. Publication de club : administration.
    /// </summary>
    public async Task ModerateAsync(CommunityCaller caller, ReportTarget type, Guid targetId, bool remove, CommunityModerationRequest request, CancellationToken ct)
    {
        var comment = type == ReportTarget.Commentaire ? await db.Comments.FirstOrDefaultAsync(x => x.Id == targetId, ct) : null;
        var post = await db.Posts.FirstOrDefaultAsync(p => p.Id == (comment != null ? comment.PostId : targetId), ct)
            ?? throw new CommunityException(404, "post_not_found", "Contenu introuvable.");
        var c = await db.Communities.FirstAsync(x => x.Id == post.CommunityId, ct);
        var me = await communities.PersonAsync(c.Id, caller.UserId, ct);
        var communityManager = me is not null && CommunityPolicy.CanManage(me.Role);
        var allowed = caller.IsPlatformAdmin || (communityManager && (type == ReportTarget.Commentaire || !c.IsClub));
        if (!allowed)
        {
            throw new CommunityException(403, "not_moderator", c.IsClub && type == ReportTarget.Publication
                ? "Les publications de club signalées sont modérées par l'administration."
                : "Réservé aux administrateurs de ce club ou de ce groupe.");
        }

        if (remove && string.IsNullOrWhiteSpace(request.Note))
        {
            throw new CommunityException(400, "note_required", "Indique pourquoi ce contenu est retiré.");
        }

        if (type == ReportTarget.Commentaire)
        {
            var wasVisible = comment!.Status == PostCommentStatus.Visible;
            comment.Status = remove ? PostCommentStatus.Retire : PostCommentStatus.Visible;
            comment.ReportCount = 0;
            if (wasVisible && remove) post.CommentCount = Math.Max(0, post.CommentCount - 1);
            if (!wasVisible && !remove) post.CommentCount++;
        }
        else
        {
            if (remove) ReleaseVideo(c, post);
            post.Status = remove ? PostStatus.Retiree : PostStatus.Visible;
            post.ReportCount = 0;
        }

        communities.Log(c.Id, targetId, caller, remove ? CommunityAction.Retrait : CommunityAction.Restauration,
            string.Join(" — ", new[] { request.Reason?.ToString(), CommunityService.Trim(request.Note, 500) }.Where(s => s is not null)));
        await DeactivateReportsAsync(type, targetId, ct);
        await db.SaveChangesAsync(ct);
        if (remove)
        {
            await notifications.RemovedAsync(type == ReportTarget.Commentaire ? comment!.AuthorId : post.AuthorId,
                type == ReportTarget.Commentaire ? "commentaire" : "publication", CommunityService.Trim(request.Note, 500), ct);
        }

        if (type == ReportTarget.Publication)
        {
            await notifications.ScheduleReminderAsync(c, post, clock.GetUtcNow(), ct); // retiré : annulé ; remis : reprogrammé
        }
    }

    // ======================= Fil =======================

    internal async Task<IReadOnlyList<FeedPost>> FeedAsync(Guid userId, DateTimeOffset since, DateTimeOffset? before, int take, CancellationToken ct)
    {
        var caller = await communities.CallerAsync(userId, ct);
        var query = FeedQuery(userId);
        if (before is { } b) query = query.Where(p => p.CreatedAt < b.ToUniversalTime());
        var posts = await query.Include(p => p.Media).OrderByDescending(p => p.CreatedAt).Take(take).ToListAsync(ct);
        var ids = posts.Select(p => p.CommunityId).Distinct().ToList();
        var byId = await db.Communities.AsNoTracking().Where(c => ids.Contains(c.Id)).ToDictionaryAsync(c => c.Id, ct);
        // Blocage : publications de groupe des comptes bloqués masquées ; celles au nom d'un club restent visibles.
        var hidden = await blocks.HiddenForAsync(userId, ct);
        posts = posts.Where(p => byId[p.CommunityId].IsClub || !hidden.Contains(p.AuthorId)).ToList();
        var result = new List<FeedPost>();
        foreach (var group in posts.GroupBy(p => p.CommunityId))
        {
            var dtos = await DtosAsync(caller, byId[group.Key], null, group.ToList(), since, ct);
            result.AddRange(dtos.Select(d => d.Post));
        }

        return result.OrderByDescending(p => p.CreatedAt).ToList();
    }

    internal async Task<int> CountNewAsync(Guid userId, DateTimeOffset since, CancellationToken ct)
    {
        var hidden = (await blocks.HiddenForAsync(userId, ct)).ToList();
        return await FeedQuery(userId).CountAsync(p => p.CreatedAt > since && p.AuthorId != userId
            && (!hidden.Contains(p.AuthorId) || db.Communities.Any(c => c.Id == p.CommunityId && c.Kind == CommunityKind.Club)), ct);
    }

    /// <summary>Publication suspendue par l'administration : lecture possible, publication et commentaires refusés.</summary>
    private async Task EnsureNotSuspendedAsync(CommunityCaller caller, CancellationToken ct)
    {
        if (await suspensions.ActiveAsync(caller.UserId, ct) is { } ban)
        {
            throw new CommunityException(403, "posting_suspended",
                $"Publication suspendue jusqu'au {ban.Until.ToOffset(TimeSpan.FromHours(1)):dd/MM/yyyy à HH:mm}" + (ban.Reason is { } r ? $" : {r}" : "."));
        }
    }

    /// <summary>Clubs suivis (ou dont je fais partie) et groupes dont je suis membre, actifs, publications en ligne.</summary>
    private IQueryable<Post> FeedQuery(Guid userId) =>
        db.Posts.AsNoTracking().Where(p => p.Status == PostStatus.Visible
            && db.Communities.Any(c => c.Id == p.CommunityId && c.Status == CommunityStatus.Actif
                && ((c.Kind == CommunityKind.Club && (db.Followers.Any(f => f.CommunityId == c.Id && f.UserId == userId)
                        || db.People.Any(x => x.CommunityId == c.Id && x.UserId == userId && (x.Membership == Membership.Confirme || x.Role != CommunityRole.Aucun))))
                    || (c.Kind == CommunityKind.Groupe && db.People.Any(x => x.CommunityId == c.Id && x.UserId == userId && x.Membership == Membership.Confirme)))));

    // ======================= Utilitaires =======================

    private async Task ApplyAsync(CommunityCaller caller, Community c, Post post, PostRequest request, bool isNew, CancellationToken ct)
    {
        post.Body = (request.Body ?? string.Empty).Replace("\r\n", "\n").Trim();
        if (post.Body.Length > CommunityLimits.PostBodyMax)
        {
            throw new CommunityException(400, "invalid_body", $"Le texte est limité à {CommunityLimits.PostBodyMax} caractères.");
        }

        // Lien vidéo : domaines officiels seulement.
        post.VideoProvider = null;
        post.VideoRef = null;
        if (!string.IsNullOrWhiteSpace(request.VideoLink))
        {
            var parsed = VideoLinks.Parse(request.VideoLink)
                ?? throw new CommunityException(400, "invalid_video_link", "Lien vidéo non accepté : seuls les liens YouTube et Facebook sont pris en charge.");
            (post.VideoProvider, post.VideoRef) = parsed;
        }

        // Événement : clubs seulement.
        post.Kind = request.Kind;
        if (request.Kind == PostKind.Evenement)
        {
            if (!c.IsClub) throw new CommunityException(400, "events_clubs_only", "Les événements sont réservés aux clubs.");
            if (request.EventStartsAt is not { } start || (isNew && start < clock.GetUtcNow().AddHours(-1)))
            {
                throw new CommunityException(400, "invalid_event", "Indique la date et l'heure de l'événement (à venir).");
            }

            post.EventStartsAt = start.ToUniversalTime();
            post.EventPlace = CommunityService.Trim(request.EventPlace, CommunityLimits.EventPlaceMax);
        }
        else
        {
            post.EventStartsAt = null;
            post.EventPlace = null;
        }

        // Images (10 au plus), envoyées avant par l'auteur dans cette communauté.
        var imageIds = (request.ImageIds ?? []).Distinct().ToList();
        if (imageIds.Count > CommunityLimits.MaxImages)
        {
            throw new CommunityException(400, "too_many_images", $"{CommunityLimits.MaxImages} images au maximum.");
        }

        var images = await db.Media.Where(m => imageIds.Contains(m.Id) && m.Kind == MediaKind.Image && !m.BlobDeleted).ToListAsync(ct);
        foreach (var current in post.Media.Where(m => m.Kind == MediaKind.Image && !imageIds.Contains(m.Id)).ToList())
        {
            current.Attached = false; // détachée : effacée par le nettoyage
            current.PostId = null;
            post.Media.Remove(current);
        }

        for (var i = 0; i < imageIds.Count; i++)
        {
            var m = images.FirstOrDefault(x => x.Id == imageIds[i]);
            if (m is null || m.CommunityId != c.Id || (m.PostId is { } other && other != post.Id) || (m.PostId is null && m.UploadedBy != caller.UserId))
            {
                throw new CommunityException(404, "image_not_found", "Image introuvable : renvoie-la.");
            }

            m.Position = i;
            m.Attached = true;
            if (!post.Media.Contains(m)) post.Media.Add(m);
        }

        // Vidéo envoyée (création seulement) : publication visible quand la vidéo est prête.
        if (isNew && request.VideoId is { } videoId)
        {
            if (post.VideoProvider is not null)
            {
                throw new CommunityException(400, "one_video", "Choisis soit un lien vidéo, soit une vidéo envoyée.");
            }

            var video = await db.Media.FirstOrDefaultAsync(m => m.Id == videoId && m.Kind == MediaKind.Video && m.CommunityId == c.Id
                && m.UploadedBy == caller.UserId && m.PostId == null, ct) ?? throw new CommunityException(404, "video_not_found", "Vidéo introuvable : renvoie-la.");
            if (video.VideoState == VideoState.Echec)
            {
                throw new CommunityException(409, "video_failed", $"La vidéo n'a pas pu être traitée : {video.Error}");
            }

            video.Attached = true;
            post.Media.Add(video);
            post.Status = video.VideoState == VideoState.Prete ? PostStatus.Visible : PostStatus.EnTraitement;
        }

        if (post.Body.Length == 0 && post.Media.Count == 0 && post.VideoProvider is null)
        {
            throw new CommunityException(400, "empty_post", "Écris un texte ou ajoute une image ou une vidéo.");
        }
    }

    /// <summary>Publication retirée ou supprimée : la place de sa vidéo est rendue au quota du club.</summary>
    private static void ReleaseVideo(Community c, Post post)
    {
        foreach (var video in post.Media.Where(m => m.Kind == MediaKind.Video && m.VideoState == VideoState.Prete && m.SizeBytes > 0))
        {
            c.VideoUsedBytes = Math.Max(0, c.VideoUsedBytes - video.SizeBytes);
            video.Attached = false;
        }
    }

    /// <summary>Notifications : la publication est-elle encore lisible (et visible) pour ce compte ?</summary>
    internal async Task<bool> CanReadAsync(CommunityCaller caller, Guid postId, CancellationToken ct)
    {
        try
        {
            var (post, _, _) = await LoadReadableAsync(caller, postId, ct);
            return post.Status == PostStatus.Visible || post.AuthorId == caller.UserId;
        }
        catch (CommunityException)
        {
            return false;
        }
    }

    private async Task<(Post Post, Community Community, CommunityPerson? Me)> LoadReadableAsync(CommunityCaller caller, Guid postId, CancellationToken ct, bool tracked = false)
    {
        var posts = tracked ? db.Posts : db.Posts.AsNoTracking();
        var post = await posts.Include(p => p.Media).FirstOrDefaultAsync(p => p.Id == postId && p.Status != PostStatus.Supprimee, ct)
            ?? throw new CommunityException(404, "post_not_found", "Publication introuvable.");
        var c = tracked
            ? await db.Communities.FirstAsync(x => x.Id == post.CommunityId, ct)
            : await db.Communities.AsNoTracking().FirstAsync(x => x.Id == post.CommunityId, ct);
        var me = await communities.PersonAsync(c.Id, caller.UserId, ct);
        var manager = me is not null && CommunityPolicy.CanManage(me.Role);
        var reported = caller.IsPlatformAdmin && await db.Reports.AnyAsync(r => r.Active && (r.TargetId == postId || (r.TargetType == ReportTarget.Commentaire
            && db.Comments.Any(x => x.Id == r.TargetId && x.PostId == postId))), ct);

        // Groupe : contenu réservé aux membres (un membre retiré d'un groupe secret obtient 404, même par lien direct).
        var canSee = c.Status == CommunityStatus.Actif && c.Status != CommunityStatus.Supprime
            && (CommunityPolicy.CanSeeContent(c.Kind, me?.Membership ?? Membership.Aucun) || manager);
        var visible = post.Status == PostStatus.Visible
            || (post.AuthorId == caller.UserId && post.Status is PostStatus.EnTraitement or PostStatus.Echec or PostStatus.Masquee)
            || (manager && post.Status == PostStatus.Masquee);
        // Blocage : une publication de groupe d'un compte bloqué (dans un sens ou l'autre) est introuvable.
        if (!c.IsClub && post.AuthorId != caller.UserId && !caller.IsPlatformAdmin && (await blocks.HiddenForAsync(caller.UserId, ct)).Contains(post.AuthorId))
        {
            throw new CommunityException(404, "post_not_found", "Publication introuvable.");
        }

        if ((canSee && visible) || reported || (caller.IsPlatformAdmin && c.IsClub && c.Status != CommunityStatus.Supprime))
        {
            return (post, c, me);
        }

        throw new CommunityException(404, "post_not_found", "Publication introuvable.");
    }

    private async Task<IReadOnlyList<ReportedItem>> ItemsAsync(List<CommunityReport> reports, CancellationToken ct)
    {
        var result = new List<ReportedItem>();
        var communityIds = reports.Select(r => r.CommunityId).Distinct().ToList();
        var byId = await db.Communities.AsNoTracking().Where(c => communityIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, ct);
        foreach (var target in reports.GroupBy(r => (r.TargetType, r.TargetId)))
        {
            var list = target.ToList();
            var c = byId[list[0].CommunityId];
            string author, excerpt, status;
            Guid postId;
            if (target.Key.TargetType == ReportTarget.Commentaire)
            {
                var x = await db.Comments.AsNoTracking().FirstOrDefaultAsync(y => y.Id == target.Key.TargetId, ct);
                if (x is null) continue;
                (author, excerpt, status, postId) = ($"{x.AuthorFirstName} {x.AuthorLastName}", x.Body, x.Status.ToString(), x.PostId);
            }
            else
            {
                var p = await db.Posts.AsNoTracking().FirstOrDefaultAsync(y => y.Id == target.Key.TargetId, ct);
                if (p is null) continue;
                (author, excerpt, status, postId) = ($"{p.AuthorFirstName} {p.AuthorLastName}", p.Body, p.Status.ToString(), p.Id);
            }

            result.Add(new ReportedItem(target.Key.TargetType, target.Key.TargetId, postId, c.Id, c.Name, c.Kind, author,
                excerpt.Length <= 280 ? excerpt : excerpt[..280] + "…", status, list.Count,
                list.GroupBy(r => r.Reason).ToDictionary(g => g.Key, g => g.Count()),
                list.Where(r => r.Comment is not null).Select(r => r.Comment!).ToList(),
                list.Any(r => r.EscalatedAt is not null), list.Min(r => r.CreatedAt)));
        }

        return result.OrderByDescending(r => r.Status is "Masquee" or "Masque").ThenByDescending(r => r.ReportCount).ToList();
    }

    private async Task DeactivateReportsAsync(ReportTarget type, Guid id, CancellationToken ct)
    {
        foreach (var r in await db.Reports.Where(r => r.TargetType == type && r.TargetId == id && r.Active).ToListAsync(ct)) r.Active = false;
    }

    private async Task<List<PostDto>> DtosAsync(CommunityCaller caller, Community c, CommunityPerson? me, IReadOnlyList<Post> posts, DateTimeOffset since, CancellationToken ct)
    {
        var ids = posts.Select(p => p.Id).ToList();
        var interested = (await db.Interests.AsNoTracking().Where(i => ids.Contains(i.PostId) && i.UserId == caller.UserId).Select(i => i.PostId).ToListAsync(ct)).ToHashSet();
        var reported = (await db.Reports.AsNoTracking().Where(r => r.TargetType == ReportTarget.Publication && ids.Contains(r.TargetId) && r.ReporterId == caller.UserId && r.Active)
            .Select(r => r.TargetId).ToListAsync(ct)).ToHashSet();
        var logo = await communities.ImageUrlAsync(c.ImageId, ct);
        var manager = me is not null && CommunityPolicy.CanManage(me.Role);
        var result = new List<PostDto>();
        foreach (var p in posts)
        {
            var images = new List<FeedPostImage>();
            foreach (var m in p.Media.Where(m => m.Kind == MediaKind.Image && !m.BlobDeleted && m.StorageKey is not null).OrderBy(m => m.Position))
            {
                images.Add(new FeedPostImage(m.Id, await UrlAsync(m.StorageKey!, m.ContentType), m.Width, m.Height));
            }

            FeedPostVideo? video = null;
            var file = p.Media.FirstOrDefault(m => m.Kind == MediaKind.Video);
            if (p.VideoProvider is { } provider)
            {
                video = new FeedPostVideo(provider.ToString(), p.VideoRef,
                    null, provider == VideoProvider.YouTube ? $"https://i.ytimg.com/vi/{p.VideoRef}/hqdefault.jpg" : null, null);
            }
            else if (file is { VideoState: VideoState.Prete, StorageKey: not null, BlobDeleted: false })
            {
                video = new FeedPostVideo("Fichier", null, await UrlAsync(file.StorageKey, "video/mp4"),
                    file.ThumbnailKey is null ? null : await UrlAsync(file.ThumbnailKey, "image/jpeg"), file.DurationSeconds);
            }

            var mine = p.AuthorId == caller.UserId;
            var feed = new FeedPost(p.Id, c.Id, c.Kind.ToString(), c.Name, c.Slug, logo,
                PersonNames.Display(p.AuthorFirstName, p.AuthorLastName, p.AuthorRole), p.Kind.ToString(), p.Body, images, video,
                p.EventStartsAt is { } start ? new FeedPostEvent(start, p.EventPlace, p.InterestedCount, interested.Contains(p.Id)) : null,
                p.CommentCount, p.CreatedAt, p.EditedAt, !mine && p.CreatedAt > since);
            result.Add(new PostDto(feed, p.Status, file?.VideoState, mine ? file?.Error : null, mine,
                mine && p.Status is not (PostStatus.Retiree or PostStatus.Supprimee), mine || manager,
                !mine && p.Status == PostStatus.Visible && !reported.Contains(p.Id), reported.Contains(p.Id),
                caller.IsPlatformAdmin || (manager && !c.IsClub)));
        }

        return result;
    }

    private static PostCommentDto CommentDto(PostComment x, CommunityCaller caller, Post post, bool manager, bool reportedByMe, ProfileCard? card = null)
    {
        var mine = x.AuthorId == caller.UserId;
        return new PostCommentDto(x.Id, PersonNames.Display(x.AuthorFirstName, x.AuthorLastName, x.AuthorRole), x.AuthorRole, x.Body, x.CreatedAt, x.Status,
            mine, mine || post.AuthorId == caller.UserId || manager, !mine && x.Status == PostCommentStatus.Visible && !reportedByMe, reportedByMe, x.ParentId,
            card?.Handle, card?.AvatarUrl);
    }

    private Task<string> UrlAsync(string key, string contentType) =>
        storage.GetPresignedDownloadUrlAsync(key, CommunityLimits.MediaUrlValidity, inline: true, contentType: contentType);

    [LoggerMessage(Level = LogLevel.Information, Message = "Vidéo {MediaId} du club {CommunityId} en file de traitement ({Size} octets).")]
    private partial void LogVideoQueued(Guid mediaId, Guid communityId, long size);
}
