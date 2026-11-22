using FsmHub.Modules.Communities.Domain;
using FsmHub.Modules.Notifications.Contracts;

namespace FsmHub.Modules.Communities.Application;

/// <summary>
/// Notifications des clubs et des groupes, publiées après l'enregistrement (INotifier ne lève jamais).
/// Groupe secret : marqué « secret » (push au texte neutre) et sans extrait de contenu.
/// Sources : « Communities/Community » et « Communities/Post » (vérifiées à l'affichage).
/// </summary>
internal sealed class CommunityNotifications(INotifier notifier)
{
    public const string Module = "Communities";

    public static string Path(Community c) => $"{(c.IsClub ? "/clubs" : "/groupes")}/{c.Slug}";

    private static bool Secret(Community c) => !c.IsClub && c.Visibility == GroupVisibility.Secret;

    private static NotificationSource CommunitySource(Community c) => new(Module, "Community", c.Id.ToString());

    private static NotificationSource PostSource(Guid postId) => new(Module, "Post", postId.ToString());

    private static Dictionary<string, string> Name(Community c) => new() { ["community"] = c.Name };

    private static string MuteKey(Community c) => $"{(c.IsClub ? "club" : "group")}:{c.Id}";

    public Task MembershipAsync(Community c, Guid userId, bool confirmed, Guid actorId, CancellationToken ct) =>
        notifier.PublishAsync(new NotificationEvent(
            c.IsClub ? (confirmed ? NotificationKind.MembershipConfirmed : NotificationKind.MembershipRefused) : NotificationKind.GroupRequestAccepted,
            Audience.User(userId), actorId, CommunitySource(c), Path(c), $"membership:{c.Id:N}", Name(c), Secret(c)), ct);

    public Task RoleAsync(Community c, Guid userId, CommunityRole role, Guid actorId, CancellationToken ct) =>
        notifier.PublishAsync(new NotificationEvent(NotificationKind.CommunityRoleChanged, Audience.User(userId), actorId, CommunitySource(c), Path(c),
            $"role:{c.Id:N}", new Dictionary<string, string>
            {
                ["community"] = c.Name,
                ["role"] = role switch { CommunityRole.Redacteur => "rédacteur", CommunityRole.Admin => "administrateur", CommunityRole.Responsable => "responsable", _ => string.Empty },
            }, Secret(c)), ct);

    public Task ClubDecisionAsync(Community c, bool approved, string? reason, Guid actorId, CancellationToken ct) =>
        notifier.PublishAsync(new NotificationEvent(approved ? NotificationKind.ClubRequestApproved : NotificationKind.ClubRequestRefused,
            Audience.User(c.CreatedBy), actorId, approved ? CommunitySource(c) : null, approved ? Path(c) : "/clubs", $"clubrequest:{c.Id:N}",
            new Dictionary<string, string> { ["community"] = c.Name, ["reason"] = reason ?? string.Empty }), ct);

    public Task InvitationAsync(Community c, IReadOnlyCollection<Guid> userIds, Guid actorId, CancellationToken ct) =>
        userIds.Count == 0 ? Task.CompletedTask : notifier.PublishAsync(new NotificationEvent(NotificationKind.GroupInvitation, Audience.Users(userIds),
            actorId, CommunitySource(c), "/groupes", $"invite:{c.Id:N}", Name(c), Secret(c)), ct);

    /// <summary>Nouvelle demande pour rejoindre : les administrateurs du groupe (regroupées).</summary>
    public Task JoinRequestAsync(Community c, Guid actorId, CancellationToken ct) =>
        notifier.PublishAsync(new NotificationEvent(NotificationKind.GroupJoinRequest, Audience.Of(AudienceKind.CommunityManagers, c.Id), actorId,
            CommunitySource(c), $"{Path(c)}?onglet=gestion", $"joinreq:{c.Id:N}", Name(c), Secret(c), MuteKeys: [MuteKey(c)]), ct);

    /// <summary>Nouvelle publication ou nouvel événement : abonnés et membres (club), membres (groupe).</summary>
    public Task NewPostAsync(Community c, Post post, CancellationToken ct)
    {
        var p = Name(c);
        if (c.IsClub)
        {
            p["excerpt"] = Excerpt(post.Body);
        }

        var kind = c.IsClub ? (post.Kind == PostKind.Evenement ? NotificationKind.ClubEvent : NotificationKind.ClubPost) : NotificationKind.GroupPost;
        // Groupe : une notification regroupée « X et 2 autres ont publié dans … » ; club : une par publication.
        var key = c.IsClub ? $"cpost:{post.Id:N}" : $"gposts:{c.Id:N}";
        return notifier.PublishAsync(new NotificationEvent(kind, Audience.Of(c.IsClub ? AudienceKind.ClubAudience : AudienceKind.GroupMembers, c.Id),
            post.AuthorId, PostSource(post.Id), $"/publications/{post.Id}", key, p, Secret(c), MuteKeys: [MuteKey(c)]), ct);
    }

    /// <summary>Rappel 1 h avant un événement (reprogrammé si l'heure change, annulé s'il disparaît ou est passé).</summary>
    public Task ScheduleReminderAsync(Community c, Post post, DateTimeOffset now, CancellationToken ct)
    {
        var key = ReminderKey(post.Id);
        if (post.Kind != PostKind.Evenement || post.EventStartsAt is not { } start || start.AddHours(-1) <= now || post.Status != PostStatus.Visible)
        {
            return notifier.CancelAsync(key, ct);
        }

        var p = Name(c);
        if (!Secret(c))
        {
            p["excerpt"] = Excerpt(post.Body);
        }

        return notifier.ScheduleAsync(key, start.AddHours(-1), new NotificationEvent(NotificationKind.EventReminder,
            Audience.Of(AudienceKind.EventInterested, post.Id), null, PostSource(post.Id), $"/publications/{post.Id}", $"reminder:{post.Id:N}:{start.ToUnixTimeSeconds()}",
            p, Secret(c), MuteKeys: [MuteKey(c), $"cpost:{post.Id}"]), ct);
    }

    public Task CancelReminderAsync(Guid postId, CancellationToken ct) => notifier.CancelAsync(ReminderKey(postId), ct);

    public Task CommentedAsync(Community c, Post post, Guid actorId, CancellationToken ct) =>
        notifier.PublishAsync(new NotificationEvent(NotificationKind.CommunityPostCommented, Audience.User(post.AuthorId), actorId, PostSource(post.Id),
            $"/publications/{post.Id}#commentaires", $"ccomment:{post.Id:N}", Name(c), Secret(c), MuteKeys: [$"cpost:{post.Id}", MuteKey(c)]), ct);

    public Task RepliedAsync(Community c, Post post, Guid parentId, Guid parentAuthorId, Guid actorId, CancellationToken ct) =>
        notifier.PublishAsync(new NotificationEvent(NotificationKind.CommunityCommentReplied, Audience.User(parentAuthorId), actorId, PostSource(post.Id),
            $"/publications/{post.Id}#commentaires", $"creply:{parentId:N}", Name(c), Secret(c), MuteKeys: [$"cpost:{post.Id}", MuteKey(c)]), ct);

    public Task HiddenAsync(Guid authorId, string what, CancellationToken ct) =>
        notifier.PublishAsync(new NotificationEvent(NotificationKind.ContentHidden, Audience.User(authorId), null, null, "/clubs",
            $"hidden:{Guid.NewGuid():N}", new Dictionary<string, string> { ["what"] = what }), ct);

    public Task RemovedAsync(Guid authorId, string what, string? reason, CancellationToken ct) =>
        notifier.PublishAsync(new NotificationEvent(NotificationKind.ContentRemoved, Audience.User(authorId), null, null, "/clubs",
            $"removed:{Guid.NewGuid():N}", new Dictionary<string, string> { ["what"] = what, ["reason"] = reason ?? string.Empty }), ct);

    /// <summary>Signalement : administrateurs du club ou du groupe (file de la communauté), regroupé.</summary>
    public Task CommunityQueueAsync(Community c, CancellationToken ct) =>
        notifier.PublishAsync(new NotificationEvent(NotificationKind.ModerationQueue, Audience.Of(AudienceKind.CommunityManagers, c.Id), null,
            new NotificationSource(Module, "Queue", c.Id.ToString()), $"{Path(c)}?onglet=gestion", $"mod:community:{c.Id:N}",
            new Dictionary<string, string> { ["where"] = c.Name }, Secret(c)), ct);

    /// <summary>File de l'administration (publications de club signalées, contenus transmis).</summary>
    public Task PlatformQueueAsync(CancellationToken ct) =>
        notifier.PublishAsync(new NotificationEvent(NotificationKind.ModerationQueue, new Audience(AudienceKind.Moderators, []), null,
            new NotificationSource(Module, "Queue", "platform"), "/admin/moderation?onglet=clubs", "mod:communities",
            new Dictionary<string, string> { ["where"] = "clubs et groupes" }), ct);

    private static string ReminderKey(Guid postId) => $"reminder:{postId:N}";

    private static string Excerpt(string body)
    {
        var text = string.Join(' ', body.Replace("**", string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return text.Length <= 80 ? text : text[..80].TrimEnd() + "…";
    }
}
