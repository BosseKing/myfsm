using FsmHub.Modules.Notifications.Contracts;

namespace FsmHub.Modules.Network.Application;

/// <summary>
/// Notifications du réseau. Appelées après l'enregistrement de l'action ; INotifier ne lève jamais d'exception.
/// Sources : « Network/Profile » (profil de l'acteur), « Network/Post », « Network/Queue » (file de modération).
/// </summary>
internal sealed class NetworkNotifications(INotifier notifier, People people)
{
    public const string Module = "Network";

    public Task RequestReceivedAsync(Guid senderId, Guid recipientId, CancellationToken ct) =>
        notifier.PublishAsync(new NotificationEvent(NotificationKind.ConnectionRequest, Audience.User(recipientId), senderId,
            new NotificationSource(Module, "Profile", senderId.ToString()), "/reseau", $"connreq:{senderId:N}"), ct);

    public async Task RequestAcceptedAsync(Guid accepterId, Guid senderId, CancellationToken ct)
    {
        var accepter = await people.UserAsync(accepterId, ct);
        var url = accepter is null ? "/reseau?onglet=connexions" : $"/membres/{(await people.ProfileAsync(accepter, ct)).Handle}";
        await notifier.PublishAsync(new NotificationEvent(NotificationKind.ConnectionAccepted, Audience.User(senderId), accepterId,
            new NotificationSource(Module, "Profile", accepterId.ToString()), url, $"connok:{accepterId:N}"), ct);
    }

    /// <summary>J'aime regroupés ; « likers » = nombre réel de personnes qui aiment la publication (sans l'auteur).</summary>
    public Task LikedAsync(Guid actorId, Guid postId, Guid authorId, int likers, CancellationToken ct) =>
        notifier.PublishAsync(new NotificationEvent(NotificationKind.PostLiked, Audience.User(authorId), actorId,
            PostSource(postId), PostUrl(postId), $"like:{postId:N}", MuteKeys: [$"post:{postId}"], ActorTotal: likers), ct);

    public Task CommentedAsync(Guid actorId, Guid postId, Guid authorId, CancellationToken ct) =>
        notifier.PublishAsync(new NotificationEvent(NotificationKind.PostCommented, Audience.User(authorId), actorId,
            PostSource(postId), PostUrl(postId) + "#commentaires", $"comment:{postId:N}", MuteKeys: [$"post:{postId}"]), ct);

    public Task RepliedAsync(Guid actorId, Guid postId, Guid parentId, Guid parentAuthorId, CancellationToken ct) =>
        notifier.PublishAsync(new NotificationEvent(NotificationKind.CommentReplied, Audience.User(parentAuthorId), actorId,
            PostSource(postId), PostUrl(postId) + "#commentaires", $"reply:{parentId:N}", MuteKeys: [$"post:{postId}"]), ct);

    /// <summary>Contenu masqué automatiquement (3 signalements) : prévenir l'auteur.</summary>
    public Task HiddenAsync(Guid authorId, string what, string url, CancellationToken ct) =>
        notifier.PublishAsync(new NotificationEvent(NotificationKind.ContentHidden, Audience.User(authorId), null, null, url,
            $"hidden:{Guid.NewGuid():N}", new Dictionary<string, string> { ["what"] = what }), ct);

    public Task RemovedAsync(Guid authorId, string what, string? reason, CancellationToken ct) =>
        notifier.PublishAsync(new NotificationEvent(NotificationKind.ContentRemoved, Audience.User(authorId), null, null, "/parametres",
            $"removed:{Guid.NewGuid():N}", new Dictionary<string, string> { ["what"] = what, ["reason"] = reason ?? string.Empty }), ct);

    public Task SuspendedAsync(Guid userId, DateTimeOffset until, string? reason, CancellationToken ct) =>
        notifier.PublishAsync(new NotificationEvent(NotificationKind.PostingSuspended, Audience.User(userId), null, null, "/parametres",
            $"suspended:{until.ToUnixTimeSeconds()}", new Dictionary<string, string>
            {
                ["until"] = TimeZoneInfo.ConvertTime(until, Tunis).ToString("dd/MM/yyyy à HH:mm"),
                ["reason"] = reason ?? string.Empty,
            }), ct);

    /// <summary>Nouveau signalement : l'administration est prévenue (une notification regroupée).</summary>
    public Task QueueAsync(CancellationToken ct) =>
        notifier.PublishAsync(new NotificationEvent(NotificationKind.ModerationQueue, new Audience(AudienceKind.Moderators, []), null,
            new NotificationSource(Module, "Queue", "all"), "/admin/moderation?onglet=reseau", "mod:network",
            new Dictionary<string, string> { ["where"] = "réseau" }), ct);

    public Task ForgetAsync(Guid a, Guid b, CancellationToken ct) => notifier.ForgetBetweenAsync(a, b, ct);

    private static NotificationSource PostSource(Guid postId) => new(Module, "Post", postId.ToString());

    private static string PostUrl(Guid postId) => $"/reseau/publications/{postId}";

    private static readonly TimeZoneInfo Tunis =
        TimeZoneInfo.TryFindSystemTimeZoneById("Africa/Tunis", out var zone) ? zone : TimeZoneInfo.Utc;
}
