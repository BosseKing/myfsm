using FsmHub.Modules.Network.Contracts;
using FsmHub.Modules.Network.Domain;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Network.Application;

/// <summary>
/// Modération du réseau (administration) : signalements de publications, commentaires, profils, photos et bannières ;
/// retrait ou restauration avec motif ; suspension de la publication pour une durée (lecture conservée). Tout est tracé.
/// </summary>
internal sealed class NetworkModerationService(
    INetworkDb db,
    People people,
    NetworkPostService posts,
    ProfileService profiles,
    NetworkNotifications notifications,
    TimeProvider clock)
{
    public async Task<IReadOnlyList<NetworkReportedItem>> QueueAsync(NetworkCaller caller, CancellationToken ct)
    {
        EnsureAdmin(caller);
        var reports = await db.Reports.AsNoTracking().Where(r => r.Active).OrderByDescending(r => r.CreatedAt).Take(1000).ToListAsync(ct);
        var groups = reports.GroupBy(r => (r.TargetType, r.TargetId)).ToList();
        var cards = await people.CardsAsync(caller.UserId, reports.Select(r => r.TargetUserId), ct, []);
        var postIds = groups.Where(g => g.Key.TargetType == NetworkReportTarget.Publication).Select(g => g.Key.TargetId).ToList();
        var commentIds = groups.Where(g => g.Key.TargetType == NetworkReportTarget.Commentaire).Select(g => g.Key.TargetId).ToList();
        var userIds = groups.Where(g => g.Key.TargetType is NetworkReportTarget.Profil or NetworkReportTarget.Photo or NetworkReportTarget.Banniere)
            .Select(g => g.Key.TargetId).ToList();
        var postRows = await db.Posts.AsNoTracking().Include(p => p.Images).Where(p => postIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
        var commentRows = await db.Comments.AsNoTracking().Where(c => commentIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, ct);
        var profileRows = await db.Profiles.AsNoTracking().Where(p => userIds.Contains(p.UserId)).ToDictionaryAsync(p => p.UserId, ct);

        var items = new List<NetworkReportedItem>();
        foreach (var g in groups)
        {
            var first = g.First();
            var card = cards.TryGetValue(first.TargetUserId, out var c) ? c : People.Unknown(first.TargetUserId);
            string? preview = null, image = null, state = "Visible";
            Guid? postId = null;
            switch (g.Key.TargetType)
            {
                case NetworkReportTarget.Publication when postRows.TryGetValue(g.Key.TargetId, out var p):
                    preview = p.Body;
                    image = p.Images.OrderBy(i => i.Position).Select(i => MediaPaths.Url(MediaPaths.Image(i.Id, NetworkLimits.ImageSmall))).FirstOrDefault();
                    state = p.Status.ToString();
                    postId = p.Id;
                    break;
                case NetworkReportTarget.Commentaire when commentRows.TryGetValue(g.Key.TargetId, out var cm):
                    preview = cm.Body;
                    state = cm.Status.ToString();
                    postId = cm.PostId;
                    break;
                case NetworkReportTarget.Profil when profileRows.TryGetValue(g.Key.TargetId, out var pr):
                    preview = string.Join(" · ", new[] { pr.Bio, pr.Tags.Count > 0 ? string.Join(", ", pr.Tags) : null, pr.LinkedIn, pr.GitHub, pr.Website }.Where(x => x is not null));
                    break;
                case NetworkReportTarget.Photo when profileRows.TryGetValue(g.Key.TargetId, out var pr):
                    image = pr.AvatarVersion is { } v ? MediaPaths.Url(MediaPaths.Avatar(pr.UserId, v, NetworkLimits.AvatarLarge)) : null;
                    state = image is null ? "Retiree" : "Visible";
                    break;
                case NetworkReportTarget.Banniere when profileRows.TryGetValue(g.Key.TargetId, out var pr):
                    image = pr.BannerVersion is { } bv ? MediaPaths.Url(MediaPaths.Banner(pr.UserId, bv, NetworkLimits.BannerSmall)) : null;
                    state = image is null ? "Retiree" : "Visible";
                    break;
            }

            items.Add(new NetworkReportedItem(g.Key.TargetType, g.Key.TargetId, card, preview, image, state,
                g.Select(r => r.ReporterId).Distinct().Count(),
                g.Select(r => r.Reason.ToString()).Distinct().ToList(),
                g.Select(r => r.Comment).OfType<string>().ToList(),
                g.Max(r => r.CreatedAt), postId));
        }

        return items.OrderByDescending(i => i.ReportCount).ThenByDescending(i => i.LastReportAt).ToList();
    }

    /// <summary>
    /// Retirer : publication ou commentaire retiré ; photo ou bannière supprimée ; profil : bio, compétences et liens effacés.
    /// </summary>
    public async Task RemoveAsync(NetworkCaller caller, NetworkReportTarget type, Guid id, ModerationDecision decision, CancellationToken ct)
    {
        EnsureAdmin(caller);
        var targetUser = await TargetUserAsync(type, id, ct);
        switch (type)
        {
            case NetworkReportTarget.Publication:
                var post = await db.Posts.FirstAsync(p => p.Id == id, ct);
                post.Status = NetworkPostStatus.Retiree;
                break;
            case NetworkReportTarget.Commentaire:
                var comment = await db.Comments.FirstAsync(c => c.Id == id, ct);
                comment.Status = NetworkCommentStatus.Retire;
                await db.SaveChangesAsync(ct);
                await posts.RecountCommentsAsync(comment.PostId, ct);
                break;
            default:
                var profile = await db.Profiles.FirstAsync(p => p.UserId == id, ct);
                if (type == NetworkReportTarget.Profil)
                {
                    profile.Bio = null;
                    profile.Tags = [];
                    profile.LinkedIn = profile.GitHub = profile.Website = null;
                }
                else
                {
                    await profiles.DeletePictureAsync(profile, banner: type == NetworkReportTarget.Banniere, ct);
                }

                profile.UpdatedAt = clock.GetUtcNow();
                break;
        }

        await CloseReportsAsync(type, id, ct);
        posts.Log(caller, NetworkAction.Retrait, type, id, targetUser, Note(decision));
        await db.SaveChangesAsync(ct);
        await notifications.RemovedAsync(targetUser, type switch
        {
            NetworkReportTarget.Publication => "publication",
            NetworkReportTarget.Commentaire => "commentaire",
            NetworkReportTarget.Photo => "photo de profil",
            NetworkReportTarget.Banniere => "bannière",
            _ => "profil (bio, compétences et liens)",
        }, Note(decision), ct);
    }

    /// <summary>Remettre (contenu masqué automatiquement) ou classer les signalements sans suite.</summary>
    public async Task RestoreAsync(NetworkCaller caller, NetworkReportTarget type, Guid id, ModerationDecision decision, CancellationToken ct)
    {
        EnsureAdmin(caller);
        var targetUser = await TargetUserAsync(type, id, ct);
        var action = NetworkAction.SignalementsIgnores;
        if (type == NetworkReportTarget.Publication)
        {
            var post = await db.Posts.FirstAsync(p => p.Id == id, ct);
            if (post.Status is NetworkPostStatus.Masquee or NetworkPostStatus.Retiree)
            {
                post.Status = NetworkPostStatus.Visible;
                action = NetworkAction.Restauration;
            }

            post.ReportCount = 0;
        }
        else if (type == NetworkReportTarget.Commentaire)
        {
            var comment = await db.Comments.FirstAsync(c => c.Id == id, ct);
            if (comment.Status is NetworkCommentStatus.Masque or NetworkCommentStatus.Retire)
            {
                comment.Status = NetworkCommentStatus.Visible;
                action = NetworkAction.Restauration;
            }

            comment.ReportCount = 0;
            await db.SaveChangesAsync(ct);
            await posts.RecountCommentsAsync(comment.PostId, ct);
        }

        await CloseReportsAsync(type, id, ct);
        posts.Log(caller, action, type, id, targetUser, Note(decision));
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<NetworkModerationLogDto>> LogAsync(NetworkCaller caller, CancellationToken ct)
    {
        EnsureAdmin(caller);
        var rows = await db.Log.AsNoTracking().OrderByDescending(l => l.CreatedAt).Take(100).ToListAsync(ct);
        var cards = await people.CardsAsync(caller.UserId, rows.Select(r => r.TargetUserId), ct, []);
        return rows.Select(r => new NetworkModerationLogDto(r.Id, r.ActorName, r.Action, r.TargetType, r.TargetId,
            cards.TryGetValue(r.TargetUserId, out var c) ? c : People.Unknown(r.TargetUserId), r.Note, r.CreatedAt)).ToList();
    }

    // ======================= Suspension de la publication =======================

    public async Task<PostingSuspensionDto> SuspendAsync(NetworkCaller caller, Guid userId, PostingSuspensionRequest request, CancellationToken ct)
    {
        EnsureAdmin(caller);
        var now = clock.GetUtcNow();
        if (request.Until <= now)
        {
            throw new NetworkException(400, "invalid_until", "La fin de la suspension doit être dans le futur.");
        }

        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            throw new NetworkException(400, "reason_required", "Indique un motif.");
        }

        var user = await people.UserAsync(userId, ct) ?? throw People.NotFound();
        await people.ProfileAsync(user, ct);
        var profile = await db.Profiles.FirstAsync(p => p.UserId == userId, ct);
        profile.PostingSuspendedUntil = request.Until.ToUniversalTime();
        profile.PostingSuspensionReason = request.Reason.Trim();
        posts.Log(caller, NetworkAction.SuspensionPublication, null, null, userId,
            $"Jusqu'au {request.Until.ToOffset(TimeSpan.FromHours(1)):dd/MM/yyyy HH:mm} : {request.Reason.Trim()}");
        await db.SaveChangesAsync(ct);
        await notifications.SuspendedAsync(userId, profile.PostingSuspendedUntil!.Value, profile.PostingSuspensionReason, ct);
        return new PostingSuspensionDto(userId, $"{user.FirstName} {user.LastName}", profile.PostingSuspendedUntil.Value, profile.PostingSuspensionReason);
    }

    public async Task LiftAsync(NetworkCaller caller, Guid userId, CancellationToken ct)
    {
        EnsureAdmin(caller);
        var profile = await db.Profiles.FirstOrDefaultAsync(p => p.UserId == userId && p.PostingSuspendedUntil != null, ct);
        if (profile is null)
        {
            return;
        }

        profile.PostingSuspendedUntil = null;
        profile.PostingSuspensionReason = null;
        posts.Log(caller, NetworkAction.FinSuspension, null, null, userId, null);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<PostingSuspensionDto>> SuspensionsAsync(NetworkCaller caller, CancellationToken ct)
    {
        EnsureAdmin(caller);
        var now = clock.GetUtcNow();
        var rows = await db.Profiles.AsNoTracking().Where(p => p.PostingSuspendedUntil > now).ToListAsync(ct);
        var users = await people.UsersAsync(rows.Select(r => r.UserId), ct);
        return rows.Select(r => new PostingSuspensionDto(r.UserId,
            users.TryGetValue(r.UserId, out var u) ? $"{u.FirstName} {u.LastName}" : "?", r.PostingSuspendedUntil!.Value, r.PostingSuspensionReason)).ToList();
    }

    private async Task<Guid> TargetUserAsync(NetworkReportTarget type, Guid id, CancellationToken ct)
    {
        Guid? user = type switch
        {
            NetworkReportTarget.Publication => await db.Posts.Where(p => p.Id == id).Select(p => (Guid?)p.AuthorId).FirstOrDefaultAsync(ct),
            NetworkReportTarget.Commentaire => await db.Comments.Where(c => c.Id == id).Select(c => (Guid?)c.AuthorId).FirstOrDefaultAsync(ct),
            _ => await db.Profiles.Where(p => p.UserId == id).Select(p => (Guid?)p.UserId).FirstOrDefaultAsync(ct),
        };
        return user ?? throw new NetworkException(404, "target_not_found", "Contenu introuvable.");
    }

    private Task CloseReportsAsync(NetworkReportTarget type, Guid id, CancellationToken ct) =>
        db.Reports.Where(r => r.Active && r.TargetType == type && r.TargetId == id).ExecuteUpdateAsync(s => s.SetProperty(r => r.Active, false), ct);

    private static string? Note(ModerationDecision decision) => string.IsNullOrWhiteSpace(decision.Reason) ? null : decision.Reason.Trim();

    private static void EnsureAdmin(NetworkCaller caller)
    {
        if (!caller.IsAdmin)
        {
            throw new NetworkException(403, "admin_only", "Réservé à l'administration.");
        }
    }
}
