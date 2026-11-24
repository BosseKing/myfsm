using System.Text.RegularExpressions;
using FsmHub.Modules.Communities.Contracts;
using FsmHub.Modules.Communities.Domain;
using FsmHub.Modules.Interactions.Contracts;
using FsmHub.Modules.Network.Contracts;
using FsmHub.SharedKernel.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FsmHub.Modules.Communities.Application;

/// <summary>
/// Publications des clubs et des groupes : texte (Markdown limité), images, lien YouTube / Facebook, vidéo envoyée
/// (clubs validés), événements, modération des publications. Commentaires et signalements : moteur d'interactions
/// (CommunityInteractions) ; restent ici les files des publications signalées et la transmission à l'administration.
/// </summary>
internal sealed partial class PostService(
    ICommunitiesDb db,
    CommunityService communities,
    IDocumentProcessor processor,
    IFileStorage storage,
    IHourlyQuota quota,
    IBlockList blocks,
    IPostingSuspension suspensions,
    CommunityNotifications notifications,
    IInteractions interactions,
    FsmHub.Modules.Resources.Contracts.IResourceLinks resourceLinks,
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

        // Redimensionnée à l'envoi (WebP, sans EXIF) : 1 280 px au plus sur le grand côté, 400 px pour un logo. Une photo
        // de téléphone (plusieurs Mo) n'est jamais servie telle quelle dans le fil.
        var processed = processor.ToWebp(content, kind == MediaKind.Logo ? CommunityLimits.LogoMax : CommunityLimits.ImageMax);
        var now = clock.GetUtcNow();
        var id = Guid.CreateVersion7(now);
        var media = new PostMedia
        {
            Id = id,
            CommunityId = communityId ?? Guid.Empty,
            UploadedBy = caller.UserId,
            Kind = kind,
            StorageKey = $"communities/images/{now:yyyy/MM}/{id:N}.webp",
            ContentType = "image/webp",
            SizeBytes = processed.Content.LongLength,
            Width = processed.Width,
            Height = processed.Height,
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

    // ======================= Signalements et modération =======================

    /// <summary>
    /// File d'un groupe (ses administrateurs) : publications signalées. Les commentaires signalés (clubs et groupes)
    /// sont dans la file du moteur d'interactions, filtrée sur la communauté.
    /// </summary>
    public async Task<IReadOnlyList<ReportedItem>> CommunityQueueAsync(CommunityCaller caller, Guid communityId, CancellationToken ct)
    {
        var (c, _) = await communities.ManagedAsync(caller, communityId, ct);
        if (c.IsClub)
        {
            return []; // publications de club signalées : administration
        }

        var open = (await OpenAsync(ct)).Where(x => x.Community.Id == communityId && x.Report.Content.Type == CommunityContent.PostType).ToList();
        return Items(open, await EscalatedAsync(open.Select(x => x.Report).ToList(), ct));
    }

    /// <summary>Transmettre une publication ou un commentaire signalé d'un groupe à l'administration (tracé).</summary>
    public async Task EscalateAsync(CommunityCaller caller, ReportTarget type, Guid targetId, CancellationToken ct)
    {
        var wanted = type == ReportTarget.Commentaire ? CommunityContent.CommentType : CommunityContent.PostType;
        var target = (await OpenAsync(ct)).FirstOrDefault(x => x.Report.Content.Id == targetId && x.Report.Content.Type == wanted);
        if (target.Report is null)
        {
            throw new CommunityException(404, "report_not_found", "Aucun signalement actif.");
        }

        var (c, _) = await communities.ManagedAsync(caller, target.Community.Id, ct);
        communities.Log(c.Id, targetId, caller, CommunityAction.Escalade, "Transmis à l'administration");
        await db.SaveChangesAsync(ct);
        await notifications.PlatformQueueAsync(ct);
    }

    /// <summary>
    /// File de l'administration : toutes les publications SIGNALÉES des clubs et des groupes (cas grave, équipe
    /// inactive), les transmises (manuellement ou après 72 h) en tête. Le contenu non signalé reste invisible. Les
    /// commentaires signalés sont dans la file du moteur d'interactions.
    /// </summary>
    public async Task<IReadOnlyList<ReportedItem>> PlatformQueueAsync(CommunityCaller caller, CancellationToken ct)
    {
        CommunityService.EnsurePlatformAdmin(caller);
        var open = (await OpenAsync(ct)).Where(x => x.Report.Content.Type == CommunityContent.PostType).ToList();
        var escalated = await EscalatedAsync(open.Select(x => x.Report).ToList(), ct);
        return Items(open, escalated).OrderByDescending(i => i.Escalated).ToList();
    }

    /// <summary>
    /// Retirer ou remettre en ligne une publication (avec trace). Publication de groupe : administrateurs du groupe, ou
    /// administration. Publication de club : administration. Les commentaires : file du moteur d'interactions.
    /// </summary>
    public async Task ModerateAsync(CommunityCaller caller, ReportTarget type, Guid targetId, bool remove, CommunityModerationRequest request, CancellationToken ct)
    {
        if (type != ReportTarget.Publication)
        {
            throw new CommunityException(400, "comment_moderation", "Les commentaires se modèrent depuis la file des commentaires.");
        }

        var post = await db.Posts.FirstOrDefaultAsync(p => p.Id == targetId, ct) ?? throw new CommunityException(404, "post_not_found", "Contenu introuvable.");
        var c = await db.Communities.FirstAsync(x => x.Id == post.CommunityId, ct);
        var me = await communities.PersonAsync(c.Id, caller.UserId, ct);
        if (!caller.IsPlatformAdmin && !(me is not null && CommunityPolicy.CanManage(me.Role) && !c.IsClub))
        {
            throw new CommunityException(403, "not_moderator", c.IsClub
                ? "Les publications de club signalées sont modérées par l'administration."
                : "Réservé aux administrateurs de ce groupe.");
        }

        if (remove && string.IsNullOrWhiteSpace(request.Note))
        {
            throw new CommunityException(400, "note_required", "Indique pourquoi ce contenu est retiré.");
        }

        var wasHidden = post.Status is PostStatus.Masquee or PostStatus.Retiree;
        if (remove) ReleaseVideo(c, post);
        post.Status = remove ? PostStatus.Retiree : PostStatus.Visible;
        var note = CommunityService.Trim(request.Note, 500);
        communities.Log(c.Id, targetId, caller, remove ? CommunityAction.Retrait : CommunityAction.Restauration,
            string.Join(" — ", new[] { request.Reason?.ToString(), note }.Where(s => s is not null)));
        await db.SaveChangesAsync(ct);
        var target = CommunityContent.Ref(post.Id);
        await interactions.ClearReportsAsync(target, ct);
        await interactions.LogAsync(new ModerationEntry(target, post.AuthorId, caller.UserId, $"{caller.FirstName} {caller.LastName}",
            remove ? "Retrait" : wasHidden ? "Retablissement" : "SignalementsRejetes", request.Reason?.ToString(), note, clock.GetUtcNow()), ct);
        if (remove)
        {
            await notifications.RemovedAsync(post.AuthorId, "publication", note, ct);
        }

        await notifications.ScheduleReminderAsync(c, post, clock.GetUtcNow(), ct); // retiré : annulé ; remis : reprogrammé
    }

    /// <summary>Signalements ouverts du module, avec la publication concernée et sa communauté (par lots).</summary>
    internal async Task<List<(ReportSummary Report, Post Post, Community Community)>> OpenAsync(CancellationToken ct)
    {
        var open = await interactions.OpenReportsAsync(CommunityContent.Module, includeComments: true, ct);
        var postIds = open.Select(CommunityContent.PostIdOf).OfType<Guid>().Distinct().ToList();
        var posts = await db.Posts.AsNoTracking().Where(p => postIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
        var communityIds = posts.Values.Select(p => p.CommunityId).Distinct().ToList();
        var byId = await db.Communities.AsNoTracking().Where(c => communityIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, ct);
        return open.Where(r => CommunityContent.PostIdOf(r) is { } id && posts.ContainsKey(id))
            .Select(r =>
            {
                var p = posts[CommunityContent.PostIdOf(r)!.Value];
                return (r, p, byId[p.CommunityId]);
            }).ToList();
    }

    /// <summary>Transmis à l'administration : trace « Escalade » postérieure au plus ancien signalement actif.</summary>
    internal async Task<HashSet<Guid>> EscalatedAsync(IReadOnlyCollection<ReportSummary> reports, CancellationToken ct)
    {
        var ids = reports.Select(r => (Guid?)r.Content.Id).ToList();
        var logs = await db.Logs.AsNoTracking().Where(l => l.Action == CommunityAction.Escalade && ids.Contains(l.TargetId))
            .Select(l => new { l.TargetId, l.CreatedAt }).ToListAsync(ct);
        return reports.Where(r => logs.Any(l => l.TargetId == r.Content.Id && l.CreatedAt >= r.FirstAt)).Select(r => r.Content.Id).ToHashSet();
    }

    private static List<ReportedItem> Items(IEnumerable<(ReportSummary Report, Post Post, Community Community)> open, HashSet<Guid> escalated) =>
        open.Select(x => new ReportedItem(ReportTarget.Publication, x.Post.Id, x.Post.Id, x.Community.Id, x.Community.Name, x.Community.Kind,
                $"{x.Post.AuthorFirstName} {x.Post.AuthorLastName}", x.Post.Body.Length <= 280 ? x.Post.Body : x.Post.Body[..280] + "…",
                x.Post.Status.ToString(), x.Report.Count,
                x.Report.Reasons.ToDictionary(k => Enum.Parse<FsmHub.SharedKernel.Moderation.ReportReason>(k.Key), k => k.Value),
                x.Report.Comments, escalated.Contains(x.Post.Id), x.Report.FirstAt))
            .OrderByDescending(r => r.Status == nameof(PostStatus.Masquee)).ThenByDescending(r => r.ReportCount).ToList();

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
        // Une seule passe pour toutes les communautés (pas de requêtes par club ou par groupe).
        return (await DtosAsync(caller, byId, new Dictionary<Guid, CommunityPerson>(), posts, since, ct))
            .Select(d => d.Post).OrderByDescending(p => p.CreatedAt).ToList();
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

        // Ressources jointes : 3 au plus, en ligne (un lien, jamais une copie du fichier).
        post.ResourceIds = await resourceLinks.CheckAsync(request.ResourceIds, ct)
            ?? throw new CommunityException(400, "invalid_resources",
                $"Joins au plus {FsmHub.Modules.Resources.Contracts.ResourceLinkRules.Max} ressources, encore en ligne.");
        if (post.Body.Length == 0 && post.Media.Count == 0 && post.VideoProvider is null && post.ResourceIds.Count == 0)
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
        var reported = caller.IsPlatformAdmin && (await ReportedPostIdsAsync(ct)).Contains(postId);
        var hidden = !c.IsClub && post.AuthorId != caller.UserId && !caller.IsPlatformAdmin ? await blocks.HiddenForAsync(caller.UserId, ct) : new HashSet<Guid>();
        return CanRead(caller, post, c, me, hidden, reported) ? (post, c, me) : throw new CommunityException(404, "post_not_found", "Publication introuvable.");
    }

    /// <summary>Administration : publications signalées, ou dont un commentaire est signalé (visibles même dans un groupe secret).</summary>
    internal async Task<HashSet<Guid>> ReportedPostIdsAsync(CancellationToken ct) =>
        (await interactions.OpenReportsAsync(CommunityContent.Module, includeComments: true, ct)).Select(CommunityContent.PostIdOf).OfType<Guid>().ToHashSet();

    /// <summary>
    /// Mêmes règles que LoadReadableAsync, par lots (moteur d'interactions) : communautés, adhésions et blocages chargés une fois.
    /// </summary>
    internal async Task<List<(Post Post, Community Community, CommunityPerson? Me)>> ReadableManyAsync(CommunityCaller caller, IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        var posts = await db.Posts.AsNoTracking().Where(p => ids.Contains(p.Id) && p.Status != PostStatus.Supprimee).ToListAsync(ct);
        if (posts.Count == 0)
        {
            return [];
        }

        var communityIds = posts.Select(p => p.CommunityId).Distinct().ToList();
        var byId = await db.Communities.AsNoTracking().Where(c => communityIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, ct);
        var mine = await db.People.AsNoTracking().Where(p => p.UserId == caller.UserId && communityIds.Contains(p.CommunityId)).ToDictionaryAsync(p => p.CommunityId, ct);
        var hidden = await blocks.HiddenForAsync(caller.UserId, ct);
        var reported = caller.IsPlatformAdmin ? await ReportedPostIdsAsync(ct) : [];
        return posts.Select(p => (Post: p, Community: byId[p.CommunityId], Me: mine.GetValueOrDefault(p.CommunityId)))
            .Where(x => CanRead(caller, x.Post, x.Community, x.Me, hidden, reported.Contains(x.Post.Id))).ToList();
    }

    private static bool CanRead(CommunityCaller caller, Post post, Community c, CommunityPerson? me, IReadOnlySet<Guid> hidden, bool reported)
    {
        var manager = me is not null && CommunityPolicy.CanManage(me.Role);
        // Groupe : contenu réservé aux membres (un membre retiré d'un groupe secret obtient 404, même par lien direct).
        var canSee = c.Status == CommunityStatus.Actif && (CommunityPolicy.CanSeeContent(c.Kind, me?.Membership ?? Membership.Aucun) || manager);
        var visible = post.Status == PostStatus.Visible
            || (post.AuthorId == caller.UserId && post.Status is PostStatus.EnTraitement or PostStatus.Echec or PostStatus.Masquee)
            || (manager && post.Status == PostStatus.Masquee);
        // Blocage : une publication de groupe d'un compte bloqué (dans un sens ou l'autre) est introuvable, sauf pour ceux
        // qui la modèrent (bloquer les administrateurs du groupe ne soustrait pas un contenu à la modération).
        if (!c.IsClub && post.AuthorId != caller.UserId && !caller.IsPlatformAdmin && !manager && hidden.Contains(post.AuthorId))
        {
            return false;
        }

        return (canSee && visible) || reported || (caller.IsPlatformAdmin && c.IsClub && c.Status != CommunityStatus.Supprime);
    }

    private Task<List<PostDto>> DtosAsync(CommunityCaller caller, Community c, CommunityPerson? me, IReadOnlyList<Post> posts, DateTimeOffset since, CancellationToken ct) =>
        DtosAsync(caller, new Dictionary<Guid, Community> { [c.Id] = c },
            me is null ? new Dictionary<Guid, CommunityPerson>() : new Dictionary<Guid, CommunityPerson> { [c.Id] = me }, posts, since, ct);

    /// <summary>Publications de plusieurs communautés : centres d'intérêt, signalements, logos et ressources jointes chargés une fois.</summary>
    private async Task<List<PostDto>> DtosAsync(CommunityCaller caller, IReadOnlyDictionary<Guid, Community> byId, IReadOnlyDictionary<Guid, CommunityPerson> people,
        IReadOnlyList<Post> posts, DateTimeOffset since, CancellationToken ct)
    {
        var ids = posts.Select(p => p.Id).ToList();
        var interested = (await db.Interests.AsNoTracking().Where(i => ids.Contains(i.PostId) && i.UserId == caller.UserId).Select(i => i.PostId).ToListAsync(ct)).ToHashSet();
        var reported = await interactions.ReportedByAsync(caller.UserId, CommunityContent.Module, CommunityContent.PostType, ids, ct);
        var logos = await communities.ImageUrlsAsync(posts.Select(p => byId[p.CommunityId].ImageId).OfType<Guid>().Distinct().ToList(), ct);
        var links = await resourceLinks.VisibleAsync(posts.SelectMany(p => p.ResourceIds).Distinct().ToList(), ct);
        var result = new List<PostDto>();
        foreach (var p in posts)
        {
            var c = byId[p.CommunityId];
            var logo = c.ImageId is { } imageId ? logos.GetValueOrDefault(imageId) : null;
            var manager = people.GetValueOrDefault(c.Id) is { } me && CommunityPolicy.CanManage(me.Role);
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
                p.CommentCount, p.CreatedAt, p.EditedAt, !mine && p.CreatedAt > since,
                p.ResourceIds.Select(links.GetValueOrDefault).OfType<FsmHub.Modules.Resources.Contracts.ResourceLink>().ToList());
            result.Add(new PostDto(feed, p.Status, file?.VideoState, mine ? file?.Error : null, mine,
                mine && p.Status is not (PostStatus.Retiree or PostStatus.Supprimee), mine || manager,
                !mine && p.Status == PostStatus.Visible && !reported.Contains(p.Id), reported.Contains(p.Id),
                caller.IsPlatformAdmin || (manager && !c.IsClub)));
        }

        return result;
    }

    private Task<string> UrlAsync(string key, string contentType) =>
        storage.GetPresignedDownloadUrlAsync(key, CommunityLimits.MediaUrlValidity, inline: true, contentType: contentType);

    [LoggerMessage(Level = LogLevel.Information, Message = "Vidéo {MediaId} du club {CommunityId} en file de traitement ({Size} octets).")]
    private partial void LogVideoQueued(Guid mediaId, Guid communityId, long size);
}
