using FsmHub.Modules.Network.Contracts;
using FsmHub.Modules.Network.Domain;
using FsmHub.SharedKernel.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FsmHub.Modules.Network.Application;

/// <summary>
/// Publications personnelles : texte (Markdown limité), 10 images au plus, lien YouTube / Facebook, visibilité
/// « Mes connexions » ou « Toute la FSM », « J'aime », commentaires (réponses sur un niveau), signalements.
/// Lecture : jamais pour un compte bloqué (dans un sens ou l'autre) ; une publication masquée ne se voit que de son
/// auteur et de l'administration ; « Mes connexions » ne se voit plus dès que la connexion est supprimée.
/// </summary>
internal sealed class NetworkPostService(
    INetworkDb db,
    People people,
    IDocumentProcessor processor,
    IFileStorage storage,
    IHourlyQuota quota,
    NetworkNotifications notifications,
    TimeProvider clock,
    ILogger<NetworkPostService> logger)
{
    // ======================= Images =======================

    public async Task<UploadedImage> UploadImageAsync(NetworkCaller caller, byte[] content, CancellationToken ct)
    {
        await EnsureNotSuspendedAsync(caller, ct);
        if (!await quota.TryAcquireAsync("network-images", caller.UserId, 60))
        {
            throw new NetworkException(429, "upload_rate_limited", "Trop d'images envoyées en une heure : réessaie plus tard.");
        }

        var data = ImageInput.Check(content);
        var now = clock.GetUtcNow();
        var id = Guid.CreateVersion7(now);
        var small = processor.ToWebp(data, NetworkLimits.ImageSmall);
        var large = processor.ToWebp(data, NetworkLimits.ImageLarge);
        await storage.UploadAsync(MediaPaths.Key(MediaPaths.Image(id, NetworkLimits.ImageSmall)), new MemoryStream(small.Content), "image/webp", ct);
        await storage.UploadAsync(MediaPaths.Key(MediaPaths.Image(id, NetworkLimits.ImageLarge)), new MemoryStream(large.Content), "image/webp", ct);
        db.Images.Add(new PostImage { Id = id, UploadedBy = caller.UserId, Width = large.Width, Height = large.Height, SizeBytes = small.Content.LongLength + large.Content.LongLength, CreatedAt = now });
        await db.SaveChangesAsync(ct);
        return new UploadedImage(id, MediaPaths.Url(MediaPaths.Image(id, NetworkLimits.ImageSmall)), large.Width, large.Height);
    }

    // ======================= Publications =======================

    public async Task<NetworkPost> CreateAsync(NetworkCaller caller, NetworkPostRequest request, CancellationToken ct)
    {
        await EnsureNotSuspendedAsync(caller, ct);
        var now = clock.GetUtcNow();
        // Compte vérifié depuis moins de 24 h : 3 publications sur 24 h au plus.
        if (NetworkRules.IsNewAccount(caller.VerifiedAt, now)
            && await db.Posts.CountAsync(p => p.AuthorId == caller.UserId && p.CreatedAt > now - NetworkLimits.NewAccountWindow, ct) >= NetworkLimits.NewAccountPostsPerDay)
        {
            throw new NetworkException(429, "new_account_limit",
                $"Compte vérifié depuis moins de 24 h : {NetworkLimits.NewAccountPostsPerDay} publications par jour au plus.");
        }

        var (body, video) = Validate(request);
        var images = await ImagesAsync(caller, request.ImageIds, null, ct);
        if (!await quota.TryAcquireAsync("network-posts", caller.UserId, NetworkLimits.PostsPerHour))
        {
            throw new NetworkException(429, "post_rate_limited", $"{NetworkLimits.PostsPerHour} publications par heure au plus : réessaie plus tard.");
        }

        var post = new Post
        {
            Id = Guid.CreateVersion7(now),
            AuthorId = caller.UserId,
            Body = body,
            Visibility = request.Visibility,
            VideoSource = video?.Source,
            VideoRef = video?.Ref,
            Status = NetworkPostStatus.Visible,
            CreatedAt = now,
        };
        Attach(post, images, request.ImageIds);
        db.Posts.Add(post);
        await db.SaveChangesAsync(ct);
        return await GetAsync(caller, post.Id, ct);
    }

    public async Task<NetworkPost> UpdateAsync(NetworkCaller caller, Guid id, NetworkPostRequest request, CancellationToken ct)
    {
        await EnsureNotSuspendedAsync(caller, ct);
        var post = await db.Posts.Include(p => p.Images).FirstOrDefaultAsync(p => p.Id == id && p.AuthorId == caller.UserId
            && p.Status != NetworkPostStatus.Supprimee && p.Status != NetworkPostStatus.Retiree, ct) ?? throw NotFound();
        var (body, video) = Validate(request);
        var images = await ImagesAsync(caller, request.ImageIds, post.Id, ct);
        var keep = (request.ImageIds ?? []).ToHashSet();
        foreach (var removed in post.Images.Where(i => !keep.Contains(i.Id)).ToList())
        {
            post.Images.Remove(removed);
            db.Images.Remove(removed);
            await DeleteFilesAsync(removed.Id, ct);
        }

        Attach(post, images, request.ImageIds);
        post.Body = body;
        post.Visibility = request.Visibility;
        post.VideoSource = video?.Source;
        post.VideoRef = video?.Ref;
        post.EditedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return await GetAsync(caller, post.Id, ct);
    }

    /// <summary>Supprimée par l'auteur (ou l'administration) : disparaît partout, ses images sont effacées.</summary>
    public async Task DeleteAsync(NetworkCaller caller, Guid id, CancellationToken ct)
    {
        var post = await db.Posts.Include(p => p.Images).FirstOrDefaultAsync(p => p.Id == id && p.Status != NetworkPostStatus.Supprimee, ct)
            ?? throw NotFound();
        if (post.AuthorId != caller.UserId && !caller.IsAdmin)
        {
            throw NotFound();
        }

        post.Status = NetworkPostStatus.Supprimee;
        foreach (var image in post.Images)
        {
            await DeleteFilesAsync(image.Id, ct);
            image.SizeBytes = 0; // fichiers supprimés : plus comptés dans l'espace utilisé
        }

        await db.SaveChangesAsync(ct);
    }

    public async Task<NetworkPost> SetCommentsEnabledAsync(NetworkCaller caller, Guid id, bool enabled, CancellationToken ct)
    {
        var post = await db.Posts.FirstOrDefaultAsync(p => p.Id == id && p.AuthorId == caller.UserId && p.Status != NetworkPostStatus.Supprimee, ct)
            ?? throw NotFound();
        post.CommentsEnabled = enabled;
        await db.SaveChangesAsync(ct);
        return await GetAsync(caller, id, ct);
    }

    public async Task<NetworkPost> GetAsync(NetworkCaller caller, Guid id, CancellationToken ct)
    {
        var (post, _) = await ReadableAsync(caller, id, ct);
        return (await DtosAsync(caller, [post], null, ct))[0];
    }

    /// <summary>Publications d'un profil visibles par le lecteur (curseur : date de la dernière reçue).</summary>
    public async Task<ProfilePostsPage> ByAuthorAsync(NetworkCaller caller, string handle, DateTimeOffset? cursor, CancellationToken ct)
    {
        var (_, user) = await people.VisibleByHandleAsync(caller, handle, ct);
        var self = user.Id == caller.UserId;
        var connected = self || await people.ConnectedAsync(caller.UserId, user.Id, ct);
        var query = db.Posts.AsNoTracking().Include(p => p.Images).Where(p => p.AuthorId == user.Id);
        query = self
            ? query.Where(p => p.Status == NetworkPostStatus.Visible || p.Status == NetworkPostStatus.Masquee)
            : caller.IsAdmin
                ? query.Where(p => p.Status == NetworkPostStatus.Visible || p.Status == NetworkPostStatus.Masquee)
                : query.Where(p => p.Status == NetworkPostStatus.Visible && (p.Visibility == NetworkVisibility.Fsm || connected));
        if (cursor is { } before)
        {
            var b = before.ToUniversalTime();
            query = query.Where(p => p.CreatedAt < b);
        }

        var posts = await query.OrderByDescending(p => p.CreatedAt).Take(NetworkLimits.PageSize).ToListAsync(ct);
        var items = await DtosAsync(caller, posts, null, ct);
        return new ProfilePostsPage(items, posts.Count == NetworkLimits.PageSize ? posts[^1].CreatedAt : null);
    }

    /// <summary>
    /// Fil : mes publications, celles de mes connexions (les deux visibilités) et toutes les publications « Toute la FSM »,
    /// sans les comptes bloqués ni les comptes suspendus.
    /// </summary>
    public async Task<IReadOnlyList<NetworkPost>> FeedAsync(Guid viewerId, DateTimeOffset since, DateTimeOffset? before, int take, CancellationToken ct)
    {
        var caller = await people.CallerAsync(viewerId, ct);
        var hidden = (await people.HiddenAsync(viewerId, ct)).ToList();
        var circle = (await people.ConnectionIdsAsync(viewerId, ct)).Append(viewerId).ToList();
        var query = db.Posts.AsNoTracking().Include(p => p.Images)
            .Where(p => p.Status == NetworkPostStatus.Visible && (p.Visibility == NetworkVisibility.Fsm || circle.Contains(p.AuthorId)))
            .Where(p => !hidden.Contains(p.AuthorId));
        if (before is { } b)
        {
            var upper = b.ToUniversalTime();
            query = query.Where(p => p.CreatedAt < upper);
        }

        var posts = await query.OrderByDescending(p => p.CreatedAt).Take(take).ToListAsync(ct);
        return await DtosAsync(caller, posts, since, ct, dropInactiveAuthors: true);
    }

    public async Task<int> CountNewAsync(Guid viewerId, DateTimeOffset since, CancellationToken ct)
    {
        var hidden = (await people.HiddenAsync(viewerId, ct)).ToList();
        var circle = (await people.ConnectionIdsAsync(viewerId, ct)).ToList();
        return await db.Posts.AsNoTracking().CountAsync(p => p.Status == NetworkPostStatus.Visible && p.AuthorId != viewerId
            && p.CreatedAt > since && !hidden.Contains(p.AuthorId)
            && (p.Visibility == NetworkVisibility.Fsm || circle.Contains(p.AuthorId)), ct);
    }

    // ======================= J'aime =======================

    public async Task<LikeState> LikeAsync(NetworkCaller caller, Guid id, bool like, CancellationToken ct)
    {
        var (post, _) = await ReadableAsync(caller, id, ct, tracked: true);
        if (post.Status != NetworkPostStatus.Visible)
        {
            throw new NetworkException(409, "post_hidden", "Cette publication n'est pas visible.");
        }

        var existing = await db.Likes.FirstOrDefaultAsync(l => l.PostId == id && l.UserId == caller.UserId, ct);
        var added = like && existing is null;
        if (like && existing is null)
        {
            db.Likes.Add(new PostLike { PostId = id, UserId = caller.UserId, CreatedAt = clock.GetUtcNow() });
        }
        else if (!like && existing is not null)
        {
            db.Likes.Remove(existing);
        }

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // double clic : déjà aimée
            db.ChangeTracker.Clear();
        }

        var count = await db.Likes.CountAsync(l => l.PostId == id, ct);
        await db.Posts.Where(p => p.Id == id).ExecuteUpdateAsync(s => s.SetProperty(p => p.LikeCount, count), ct);
        if (added)
        {
            // Regroupés : « X et 4 autres ont aimé… », avec le nombre réel de J'aime (hors auteur).
            var likers = await db.Likes.CountAsync(l => l.PostId == id && l.UserId != post.AuthorId, ct);
            await notifications.LikedAsync(caller.UserId, id, post.AuthorId, likers, ct);
        }

        return new LikeState(count, like);
    }

    /// <summary>Personnes qui aiment la publication (sans les comptes bloqués).</summary>
    public async Task<IReadOnlyList<PersonCard>> LikesAsync(NetworkCaller caller, Guid id, CancellationToken ct)
    {
        await ReadableAsync(caller, id, ct);
        var hidden = await people.HiddenAsync(caller.UserId, ct);
        var ids = await db.Likes.AsNoTracking().Where(l => l.PostId == id).OrderByDescending(l => l.CreatedAt).Select(l => l.UserId).Take(500).ToListAsync(ct);
        ids = ids.Where(u => !hidden.Contains(u)).ToList();
        var cards = await people.CardsAsync(caller.UserId, ids, ct, hidden);
        return ids.Where(cards.ContainsKey).Select(u => cards[u]).ToList();
    }

    // ======================= Commentaires =======================

    public async Task<IReadOnlyList<NetworkCommentDto>> CommentsAsync(NetworkCaller caller, Guid postId, CancellationToken ct)
    {
        var (post, hidden) = await ReadableAsync(caller, postId, ct);
        var comments = await db.Comments.AsNoTracking()
            .Where(c => c.PostId == postId && c.Status != NetworkCommentStatus.Supprime && c.Status != NetworkCommentStatus.Retire)
            .OrderBy(c => c.CreatedAt).ToListAsync(ct);
        comments = comments.Where(c => !hidden.Contains(c.AuthorId)
            && (c.Status == NetworkCommentStatus.Visible || c.AuthorId == caller.UserId || caller.IsAdmin)).ToList();
        var ids = comments.Select(c => c.Id).ToList();
        var reported = await db.Reports.AsNoTracking()
            .Where(r => r.Active && r.ReporterId == caller.UserId && r.TargetType == NetworkReportTarget.Commentaire && ids.Contains(r.TargetId))
            .Select(r => r.TargetId).ToListAsync(ct);
        var cards = await people.CardsAsync(caller.UserId, comments.Select(c => c.AuthorId), ct, hidden);
        return comments.Select(c => new NetworkCommentDto(c.Id, c.ParentId,
            People.Author(cards.TryGetValue(c.AuthorId, out var card) ? card : People.Unknown(c.AuthorId)),
            c.Body, c.CreatedAt, c.Status, c.AuthorId == caller.UserId,
            c.AuthorId == caller.UserId || post.AuthorId == caller.UserId || caller.IsAdmin,
            c.AuthorId != caller.UserId, reported.Contains(c.Id))).ToList();
    }

    public async Task<NetworkCommentDto> CommentAsync(NetworkCaller caller, Guid postId, NetworkCommentRequest request, CancellationToken ct)
    {
        await EnsureNotSuspendedAsync(caller, ct);
        var (post, hidden) = await ReadableAsync(caller, postId, ct, tracked: true);
        if (post.Status != NetworkPostStatus.Visible)
        {
            throw new NetworkException(409, "post_hidden", "Cette publication n'est pas visible.");
        }

        if (!post.CommentsEnabled)
        {
            throw new NetworkException(403, "comments_disabled", "L'auteur a désactivé les commentaires.");
        }

        var body = (request.Body ?? string.Empty).Trim();
        if (body.Length == 0 || body.Length > NetworkLimits.CommentMax)
        {
            throw new NetworkException(400, "invalid_comment", $"Le commentaire fait entre 1 et {NetworkLimits.CommentMax} caractères.");
        }

        Guid? parentAuthor = null;
        if (request.ParentId is { } parentId)
        {
            var parent = await db.Comments.AsNoTracking().FirstOrDefaultAsync(c => c.Id == parentId && c.PostId == postId, ct);
            if (parent is null || parent.ParentId is not null || parent.Status != NetworkCommentStatus.Visible || hidden.Contains(parent.AuthorId))
            {
                throw new NetworkException(400, "invalid_parent", "Impossible de répondre à ce commentaire.");
            }

            parentAuthor = parent.AuthorId;
        }

        if (!await quota.TryAcquireAsync("network-comments", caller.UserId, NetworkLimits.CommentsPerHour))
        {
            throw new NetworkException(429, "comment_rate_limited", $"{NetworkLimits.CommentsPerHour} commentaires par heure au plus : réessaie plus tard.");
        }

        var now = clock.GetUtcNow();
        var comment = new Comment
        {
            Id = Guid.CreateVersion7(now),
            PostId = postId,
            ParentId = request.ParentId,
            AuthorId = caller.UserId,
            Body = body,
            Status = NetworkCommentStatus.Visible,
            CreatedAt = now,
        };
        db.Comments.Add(comment);
        await db.SaveChangesAsync(ct);
        await RecountCommentsAsync(postId, ct);
        if (parentAuthor is { } pa && request.ParentId is { } replied)
        {
            await notifications.RepliedAsync(caller.UserId, postId, replied, pa, ct);
        }

        if (parentAuthor != post.AuthorId)
        {
            await notifications.CommentedAsync(caller.UserId, postId, post.AuthorId, ct);
        }
        return (await CommentsAsync(caller, postId, ct)).First(c => c.Id == comment.Id);
    }

    /// <summary>Supprimé par son auteur, par l'auteur de la publication ou par l'administration.</summary>
    public async Task DeleteCommentAsync(NetworkCaller caller, Guid commentId, CancellationToken ct)
    {
        var comment = await db.Comments.FirstOrDefaultAsync(c => c.Id == commentId && c.Status != NetworkCommentStatus.Supprime, ct)
            ?? throw new NetworkException(404, "comment_not_found", "Commentaire introuvable.");
        var postAuthor = await db.Posts.Where(p => p.Id == comment.PostId).Select(p => p.AuthorId).FirstAsync(ct);
        if (comment.AuthorId != caller.UserId && postAuthor != caller.UserId && !caller.IsAdmin)
        {
            throw new NetworkException(404, "comment_not_found", "Commentaire introuvable.");
        }

        comment.Status = NetworkCommentStatus.Supprime;
        await db.SaveChangesAsync(ct);
        await RecountCommentsAsync(comment.PostId, ct);
    }

    internal async Task RecountCommentsAsync(Guid postId, CancellationToken ct)
    {
        var count = await db.Comments.CountAsync(c => c.PostId == postId && c.Status == NetworkCommentStatus.Visible, ct);
        await db.Posts.Where(p => p.Id == postId).ExecuteUpdateAsync(s => s.SetProperty(p => p.CommentCount, count), ct);
    }

    // ======================= Signalements =======================

    /// <summary>Signalement d'une publication : masquée automatiquement à 3 signalements de comptes différents.</summary>
    public async Task ReportPostAsync(NetworkCaller caller, Guid id, NetworkReportRequest request, CancellationToken ct)
    {
        var (post, _) = await ReadableAsync(caller, id, ct, tracked: true);
        if (post.AuthorId == caller.UserId)
        {
            throw new NetworkException(400, "own_content", "Tu ne peux pas signaler ta propre publication.");
        }

        if (!await AddReportAsync(caller, NetworkReportTarget.Publication, id, post.AuthorId, request, ct))
        {
            return;
        }

        post.ReportCount = await ActiveReportsAsync(NetworkReportTarget.Publication, id, ct);
        if (post.ReportCount >= ModerationRules.ReportsToHide && post.Status == NetworkPostStatus.Visible)
        {
            post.Status = NetworkPostStatus.Masquee;
            Log(null, NetworkAction.MasquageAutomatique, NetworkReportTarget.Publication, id, post.AuthorId, $"{post.ReportCount} signalements");
        }

        await db.SaveChangesAsync(ct);
        await notifications.QueueAsync(ct);
        if (post.Status == NetworkPostStatus.Masquee && post.ReportCount == ModerationRules.ReportsToHide)
        {
            await notifications.HiddenAsync(post.AuthorId, "publication", $"/reseau/publications/{post.Id}", ct);
        }
    }

    public async Task ReportCommentAsync(NetworkCaller caller, Guid commentId, NetworkReportRequest request, CancellationToken ct)
    {
        var comment = await db.Comments.FirstOrDefaultAsync(c => c.Id == commentId && c.Status == NetworkCommentStatus.Visible, ct)
            ?? throw new NetworkException(404, "comment_not_found", "Commentaire introuvable.");
        var (_, hidden) = await ReadableAsync(caller, comment.PostId, ct);
        if (hidden.Contains(comment.AuthorId))
        {
            throw new NetworkException(404, "comment_not_found", "Commentaire introuvable.");
        }

        if (comment.AuthorId == caller.UserId)
        {
            throw new NetworkException(400, "own_content", "Tu ne peux pas signaler ton propre commentaire.");
        }

        if (!await AddReportAsync(caller, NetworkReportTarget.Commentaire, commentId, comment.AuthorId, request, ct))
        {
            return;
        }

        comment.ReportCount = await ActiveReportsAsync(NetworkReportTarget.Commentaire, commentId, ct);
        if (comment.ReportCount >= ModerationRules.ReportsToHide)
        {
            comment.Status = NetworkCommentStatus.Masque;
            Log(null, NetworkAction.MasquageAutomatique, NetworkReportTarget.Commentaire, commentId, comment.AuthorId, $"{comment.ReportCount} signalements");
        }

        await db.SaveChangesAsync(ct);
        await RecountCommentsAsync(comment.PostId, ct);
        await notifications.QueueAsync(ct);
        if (comment.Status == NetworkCommentStatus.Masque && comment.ReportCount == ModerationRules.ReportsToHide)
        {
            await notifications.HiddenAsync(comment.AuthorId, "commentaire", $"/reseau/publications/{comment.PostId}#commentaires", ct);
        }
    }

    private async Task<bool> AddReportAsync(NetworkCaller caller, NetworkReportTarget type, Guid id, Guid targetUser, NetworkReportRequest request, CancellationToken ct)
    {
        if (await db.Reports.AnyAsync(r => r.Active && r.TargetType == type && r.TargetId == id && r.ReporterId == caller.UserId, ct))
        {
            return false;
        }

        var now = clock.GetUtcNow();
        db.Reports.Add(new Report
        {
            Id = Guid.CreateVersion7(now),
            TargetType = type,
            TargetId = id,
            TargetUserId = targetUser,
            ReporterId = caller.UserId,
            Reason = request.Reason,
            Comment = string.IsNullOrWhiteSpace(request.Comment) ? null : request.Comment.Trim(),
            CreatedAt = now,
        });
        await db.SaveChangesAsync(ct);
        return true;
    }

    private Task<int> ActiveReportsAsync(NetworkReportTarget type, Guid id, CancellationToken ct) =>
        db.Reports.Where(r => r.Active && r.TargetType == type && r.TargetId == id).Select(r => r.ReporterId).Distinct().CountAsync(ct);

    internal void Log(NetworkCaller? actor, NetworkAction action, NetworkReportTarget? type, Guid? targetId, Guid targetUser, string? note) =>
        db.Log.Add(new ModerationEntry
        {
            Id = Guid.CreateVersion7(clock.GetUtcNow()),
            ActorId = actor?.UserId,
            ActorName = actor?.Name ?? "Automatique",
            Action = action,
            TargetType = type,
            TargetId = targetId,
            TargetUserId = targetUser,
            Note = note,
            CreatedAt = clock.GetUtcNow(),
        });

    // ======================= Règles communes =======================

    /// <summary>Publication suspendue par l'administration : lecture possible, publication et commentaires refusés.</summary>
    public async Task EnsureNotSuspendedAsync(NetworkCaller caller, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var ban = await db.Profiles.AsNoTracking().Where(p => p.UserId == caller.UserId && p.PostingSuspendedUntil > now)
            .Select(p => new { p.PostingSuspendedUntil, p.PostingSuspensionReason }).FirstOrDefaultAsync(ct);
        if (ban is not null)
        {
            throw new NetworkException(403, "posting_suspended",
                $"Publication suspendue jusqu'au {ban.PostingSuspendedUntil!.Value.ToOffset(TimeSpan.FromHours(1)):dd/MM/yyyy à HH:mm}"
                + (ban.PostingSuspensionReason is { } r ? $" : {r}" : "."));
        }
    }

    /// <summary>
    /// Publication lisible par l'appelant, sinon 404 (sans dire pourquoi) : bloqué, auteur suspendu, « Mes connexions »
    /// sans connexion, masquée (sauf auteur et administration), retirée ou supprimée.
    /// </summary>
    /// <summary>Notifications : la publication est-elle encore lisible par ce compte ?</summary>
    internal async Task<bool> CanReadAsync(NetworkCaller caller, Guid id, CancellationToken ct)
    {
        try
        {
            var (post, _) = await ReadableAsync(caller, id, ct);
            return post.Status == NetworkPostStatus.Visible || post.AuthorId == caller.UserId;
        }
        catch (NetworkException)
        {
            return false;
        }
    }

    private async Task<(Post Post, HashSet<Guid> Hidden)> ReadableAsync(NetworkCaller caller, Guid id, CancellationToken ct, bool tracked = false)
    {
        var query = tracked ? db.Posts.Include(p => p.Images) : db.Posts.AsNoTracking().Include(p => p.Images);
        var post = await query.FirstOrDefaultAsync(p => p.Id == id, ct) ?? throw NotFound();
        var hidden = await people.HiddenAsync(caller.UserId, ct);
        var mine = post.AuthorId == caller.UserId;
        if (post.Status is NetworkPostStatus.Supprimee or NetworkPostStatus.Retiree
            || hidden.Contains(post.AuthorId)
            || (post.Status == NetworkPostStatus.Masquee && !mine && !caller.IsAdmin))
        {
            throw NotFound();
        }

        if (!mine && !caller.IsAdmin)
        {
            var author = await people.UserAsync(post.AuthorId, ct);
            if (author is null || !author.IsActive
                || (post.Visibility == NetworkVisibility.Connexions && !await people.ConnectedAsync(caller.UserId, post.AuthorId, ct)))
            {
                throw NotFound();
            }
        }

        return (post, hidden);
    }

    private static NetworkException NotFound() => new(404, "post_not_found", "Publication introuvable.");

    private static (string Body, (string Source, string Ref)? Video) Validate(NetworkPostRequest request)
    {
        var body = (request.Body ?? string.Empty).Trim();
        if (body.Length > NetworkLimits.PostBodyMax)
        {
            throw new NetworkException(400, "body_too_long", $"{NetworkLimits.PostBodyMax} caractères au plus.");
        }

        (string Source, string Ref)? video = null;
        if (!string.IsNullOrWhiteSpace(request.VideoUrl))
        {
            video = VideoLinks.Parse(request.VideoUrl)
                ?? throw new NetworkException(400, "invalid_video", "Lien vidéo invalide : seuls les liens YouTube et Facebook sont acceptés.");
        }

        if ((request.ImageIds?.Count ?? 0) > NetworkLimits.ImagesMax)
        {
            throw new NetworkException(400, "too_many_images", $"{NetworkLimits.ImagesMax} images au plus.");
        }

        if (body.Length == 0 && (request.ImageIds?.Count ?? 0) == 0 && video is null)
        {
            throw new NetworkException(400, "empty_post", "Écris un texte, ajoute une image ou un lien vidéo.");
        }

        return (body, video);
    }

    /// <summary>Images envoyées par l'auteur, libres ou déjà rattachées à cette publication.</summary>
    private async Task<List<PostImage>> ImagesAsync(NetworkCaller caller, IReadOnlyList<Guid>? ids, Guid? postId, CancellationToken ct)
    {
        var list = (ids ?? []).Distinct().ToList();
        if (list.Count == 0)
        {
            return [];
        }

        var images = await db.Images.Where(i => list.Contains(i.Id) && i.UploadedBy == caller.UserId && (i.PostId == null || i.PostId == postId)).ToListAsync(ct);
        if (images.Count != list.Count)
        {
            throw new NetworkException(400, "invalid_images", "Image introuvable : envoie-la de nouveau.");
        }

        return images;
    }

    private static void Attach(Post post, List<PostImage> images, IReadOnlyList<Guid>? order)
    {
        var positions = (order ?? []).Select((id, i) => (id, i)).ToDictionary(x => x.id, x => x.i);
        foreach (var image in images)
        {
            image.PostId = post.Id;
            image.Position = positions[image.Id];
            if (!post.Images.Contains(image))
            {
                post.Images.Add(image);
            }
        }
    }

    internal async Task DeleteFilesAsync(Guid imageId, CancellationToken ct)
    {
        foreach (var size in new[] { NetworkLimits.ImageSmall, NetworkLimits.ImageLarge })
        {
            try
            {
                await storage.DeleteAsync(MediaPaths.Key(MediaPaths.Image(imageId, size)), ct);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Suppression de l'image {ImageId} impossible", imageId);
            }
        }
    }

    internal async Task<List<NetworkPost>> DtosAsync(NetworkCaller caller, IReadOnlyList<Post> posts, DateTimeOffset? since, CancellationToken ct, bool dropInactiveAuthors = false)
    {
        if (posts.Count == 0)
        {
            return [];
        }

        var ids = posts.Select(p => p.Id).ToList();
        var liked = await db.Likes.AsNoTracking().Where(l => l.UserId == caller.UserId && ids.Contains(l.PostId)).Select(l => l.PostId).ToListAsync(ct);
        var reported = await db.Reports.AsNoTracking()
            .Where(r => r.Active && r.ReporterId == caller.UserId && r.TargetType == NetworkReportTarget.Publication && ids.Contains(r.TargetId))
            .Select(r => r.TargetId).ToListAsync(ct);
        var authors = await people.UsersAsync(posts.Select(p => p.AuthorId).Distinct(), ct);
        var cards = await people.CardsAsync(caller.UserId, authors.Keys, ct);

        var result = new List<NetworkPost>(posts.Count);
        foreach (var p in posts)
        {
            if (dropInactiveAuthors && (!authors.TryGetValue(p.AuthorId, out var a) || !a.IsActive))
            {
                continue;
            }

            var images = p.Images.OrderBy(i => i.Position).Select(i => new NetworkImage(i.Id,
                MediaPaths.Url(MediaPaths.Image(i.Id, NetworkLimits.ImageSmall)), MediaPaths.Url(MediaPaths.Image(i.Id, NetworkLimits.ImageLarge)),
                i.Width, i.Height)).ToList();
            result.Add(new NetworkPost(p.Id,
                People.Author(cards.TryGetValue(p.AuthorId, out var card) ? card : People.Unknown(p.AuthorId)),
                p.Body, p.Visibility, images,
                p.VideoSource is { } source && p.VideoRef is { } reference ? new NetworkVideo(source, reference) : null,
                p.LikeCount, liked.Contains(p.Id), p.CommentCount, p.CommentsEnabled, p.Status,
                p.AuthorId == caller.UserId, reported.Contains(p.Id), p.CreatedAt, p.EditedAt,
                since is { } s && p.CreatedAt > s && p.AuthorId != caller.UserId));
        }

        return result;
    }
}
