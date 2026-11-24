using FsmHub.Modules.Interactions.Contracts;
using FsmHub.Modules.Network.Contracts;
using FsmHub.Modules.Network.Domain;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Network.Application;

/// <summary>
/// Modération du réseau (administration). Les signalements et la trace sont ceux du moteur d'interactions ; les
/// décisions sur les contenus restent ici : retrait ou restauration d'une publication, d'un profil, d'une photo ou
/// d'une bannière, avec motif ; suspension de la publication pour une durée (lecture conservée). Tout est tracé.
/// Les commentaires ont leur propre file (moteur d'interactions).
/// </summary>
internal sealed class NetworkModerationService(
    INetworkDb db,
    People people,
    ProfileService profiles,
    NetworkNotifications notifications,
    IInteractions interactions,
    TimeProvider clock)
{
    private const string Module = NetworkNotifications.Module;

    public async Task<IReadOnlyList<NetworkReportedItem>> QueueAsync(NetworkCaller caller, CancellationToken ct)
    {
        EnsureAdmin(caller);
        var open = (await interactions.OpenReportsAsync(Module, cancellationToken: ct))
            .Select(r => (Report: r, Type: Enum.TryParse<NetworkReportTarget>(r.Content.Type, out var t) ? t : (NetworkReportTarget?)null))
            .Where(x => x.Type is not null).ToList();
        var postIds = open.Where(x => x.Type == NetworkReportTarget.Publication).Select(x => x.Report.Content.Id).ToList();
        var userIds = open.Where(x => x.Type != NetworkReportTarget.Publication).Select(x => x.Report.Content.Id).ToList();
        var postRows = await db.Posts.AsNoTracking().Include(p => p.Images).Where(p => postIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
        var profileRows = await db.Profiles.AsNoTracking().Where(p => userIds.Contains(p.UserId)).ToDictionaryAsync(p => p.UserId, ct);
        var cards = await people.CardsAsync(caller.UserId, postRows.Values.Select(p => p.AuthorId).Concat(userIds), ct, []);

        var items = new List<NetworkReportedItem>();
        foreach (var (report, type) in open)
        {
            var id = report.Content.Id;
            string? preview = null, image = null, state = "Visible";
            Guid? postId = null, owner = type == NetworkReportTarget.Publication ? null : id;
            switch (type)
            {
                case NetworkReportTarget.Publication when postRows.TryGetValue(id, out var p):
                    preview = p.Body;
                    image = p.Images.OrderBy(i => i.Position).Select(i => MediaPaths.Url(MediaPaths.Image(i.Id, NetworkLimits.ImageSmall))).FirstOrDefault();
                    state = p.Status.ToString();
                    postId = p.Id;
                    owner = p.AuthorId;
                    break;
                case NetworkReportTarget.Profil when profileRows.TryGetValue(id, out var pr):
                    preview = string.Join(" · ", new[] { pr.Bio, pr.Tags.Count > 0 ? string.Join(", ", pr.Tags) : null, pr.LinkedIn, pr.GitHub, pr.Website }.Where(x => x is not null));
                    break;
                case NetworkReportTarget.Photo when profileRows.TryGetValue(id, out var pr):
                    image = pr.AvatarVersion is { } v ? MediaPaths.Url(MediaPaths.Avatar(pr.UserId, v, NetworkLimits.AvatarLarge)) : null;
                    state = image is null ? "Retiree" : "Visible";
                    break;
                case NetworkReportTarget.Banniere when profileRows.TryGetValue(id, out var pr):
                    image = pr.BannerVersion is { } bv ? MediaPaths.Url(MediaPaths.Banner(pr.UserId, bv, NetworkLimits.BannerSmall)) : null;
                    state = image is null ? "Retiree" : "Visible";
                    break;
            }

            var card = owner is { } o && cards.TryGetValue(o, out var c) ? c : People.Unknown(owner ?? Guid.Empty);
            items.Add(new NetworkReportedItem(type!.Value, id, card, preview, image, state, report.Count,
                report.Reasons.Keys.ToList(), report.Comments, report.LastAt, postId));
        }

        return items;
    }

    /// <summary>Retirer : publication retirée ; photo ou bannière supprimée ; profil : bio, compétences et liens effacés.</summary>
    public async Task RemoveAsync(NetworkCaller caller, NetworkReportTarget type, Guid id, ModerationDecision decision, CancellationToken ct)
    {
        EnsureAdmin(caller);
        var targetUser = await TargetUserAsync(type, id, ct);
        if (type == NetworkReportTarget.Publication)
        {
            var post = await db.Posts.FirstAsync(p => p.Id == id, ct);
            post.Status = NetworkPostStatus.Retiree;
        }
        else
        {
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
        }

        await db.SaveChangesAsync(ct);
        await DecideAsync(caller, type, id, targetUser, "Retrait", decision, ct);
        await notifications.RemovedAsync(targetUser, type switch
        {
            NetworkReportTarget.Publication => "publication",
            NetworkReportTarget.Photo => "photo de profil",
            NetworkReportTarget.Banniere => "bannière",
            _ => "profil (bio, compétences et liens)",
        }, Note(decision), ct);
    }

    /// <summary>Remettre (publication masquée ou retirée) ou classer les signalements sans suite.</summary>
    public async Task RestoreAsync(NetworkCaller caller, NetworkReportTarget type, Guid id, ModerationDecision decision, CancellationToken ct)
    {
        EnsureAdmin(caller);
        var targetUser = await TargetUserAsync(type, id, ct);
        var action = "SignalementsRejetes";
        if (type == NetworkReportTarget.Publication)
        {
            var post = await db.Posts.FirstAsync(p => p.Id == id, ct);
            if (post.Status is NetworkPostStatus.Masquee or NetworkPostStatus.Retiree)
            {
                post.Status = NetworkPostStatus.Visible;
                action = "Retablissement";
                await db.SaveChangesAsync(ct);
            }
        }

        await DecideAsync(caller, type, id, targetUser, action, decision, ct);
    }

    /// <summary>Dernières actions de modération du réseau (contenus, commentaires, suspensions).</summary>
    public async Task<IReadOnlyList<NetworkModerationLogDto>> LogAsync(NetworkCaller caller, CancellationToken ct)
    {
        EnsureAdmin(caller);
        var rows = await interactions.HistoryAsync(Module, null, 100, ct);
        var cards = await people.CardsAsync(caller.UserId, rows.Select(r => r.TargetUserId).OfType<Guid>(), ct, []);
        return rows.Select(r => new NetworkModerationLogDto(r.ActorName, r.Action, r.Target.Type, r.Target.Id,
            r.TargetUserId is { } u ? cards.GetValueOrDefault(u) ?? People.Unknown(u) : null, r.Reason, r.Note, r.At)).ToList();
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
        await db.SaveChangesAsync(ct);
        await LogAccountAsync(caller, userId, "SuspensionPublication",
            $"Jusqu'au {request.Until.ToOffset(TimeSpan.FromHours(1)):dd/MM/yyyy HH:mm} : {request.Reason.Trim()}", ct);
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
        await db.SaveChangesAsync(ct);
        await LogAccountAsync(caller, userId, "FinSuspension", null, ct);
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
        var user = type == NetworkReportTarget.Publication
            ? await db.Posts.Where(p => p.Id == id).Select(p => (Guid?)p.AuthorId).FirstOrDefaultAsync(ct)
            : await db.Profiles.Where(p => p.UserId == id).Select(p => (Guid?)p.UserId).FirstOrDefaultAsync(ct);
        return user ?? throw new NetworkException(404, "target_not_found", "Contenu introuvable.");
    }

    /// <summary>Décision prise : signalements classés, action tracée.</summary>
    private async Task DecideAsync(NetworkCaller caller, NetworkReportTarget type, Guid id, Guid targetUser, string action, ModerationDecision decision, CancellationToken ct)
    {
        var target = NetworkContent.Ref(type, id);
        await interactions.ClearReportsAsync(target, ct);
        await interactions.LogAsync(new ModerationEntry(target, targetUser, caller.UserId, caller.Name, action, null, Note(decision), clock.GetUtcNow()), ct);
    }

    private Task LogAccountAsync(NetworkCaller caller, Guid userId, string action, string? note, CancellationToken ct) =>
        interactions.LogAsync(new ModerationEntry(new ContentRef(Module, "Compte", userId), userId, caller.UserId, caller.Name, action, null, note, clock.GetUtcNow()), ct);

    private static string? Note(ModerationDecision decision) => string.IsNullOrWhiteSpace(decision.Reason) ? null : decision.Reason.Trim();

    private static void EnsureAdmin(NetworkCaller caller)
    {
        if (!caller.IsAdmin)
        {
            throw new NetworkException(403, "admin_only", "Réservé à l'administration.");
        }
    }
}
