using FsmHub.Modules.Announcements.Domain;
using FsmHub.Modules.Groups.Contracts;
using FsmHub.Modules.Notifications.Contracts;

namespace FsmHub.Modules.Announcements.Application;

/// <summary>
/// Notifications des annonces. Une annonce à toute la fac ou à une filière touche des milliers de comptes : seules
/// l'audience (classes ciblées) et l'annonce sont mises en file ; les destinataires sont résolus en arrière-plan, par lots.
/// </summary>
internal sealed class AnnouncementNotifications(INotifier notifier, IGroupLookup groups)
{
    public const string Module = "Announcements";

    public async Task PublishedAsync(Announcement a, IReadOnlyList<TargetSpec> targets, CancellationToken ct)
    {
        Audience audience;
        if (targets.Any(t => t.Kind == TargetKind.Fac))
        {
            audience = new Audience(AudienceKind.AllMembers, []);
        }
        else
        {
            var classes = (await groups.ListSelectableAsync(ct)).Where(g => targets.Any(t => TargetRules.Matches(t, new ClassProfile(g.Program, g.Level, g.Section, g.Td, g.Id)))).Select(g => g.Id).ToList();
            if (classes.Count == 0)
            {
                return;
            }

            audience = new Audience(AudienceKind.Classes, classes);
        }

        await notifier.PublishAsync(new NotificationEvent(NotificationKind.Announcement, audience, a.AuthorId, Source(a.Id), $"/annonces/{a.Id}",
            $"ann:{a.Id:N}", new Dictionary<string, string> { ["title"] = a.Title }, Important: a.IsImportant), ct);
    }

    public Task CommentedAsync(Announcement a, Guid actorId, CancellationToken ct) =>
        notifier.PublishAsync(new NotificationEvent(NotificationKind.AnnouncementCommented, Audience.User(a.AuthorId), actorId, Source(a.Id),
            $"/annonces/{a.Id}#commentaires", $"acomment:{a.Id:N}", new Dictionary<string, string> { ["title"] = a.Title }), ct);

    public Task RepliedAsync(Announcement a, Guid parentId, Guid parentAuthorId, Guid actorId, CancellationToken ct) =>
        notifier.PublishAsync(new NotificationEvent(NotificationKind.AnnouncementCommentReplied, Audience.User(parentAuthorId), actorId, Source(a.Id),
            $"/annonces/{a.Id}#commentaires", $"areply:{parentId:N}", new Dictionary<string, string> { ["title"] = a.Title }), ct);

    public Task HiddenAsync(Guid authorId, Guid announcementId, CancellationToken ct) =>
        notifier.PublishAsync(new NotificationEvent(NotificationKind.ContentHidden, Audience.User(authorId), null, null,
            $"/annonces/{announcementId}#commentaires", $"hidden:{Guid.NewGuid():N}", new Dictionary<string, string> { ["what"] = "commentaire" }), ct);

    public Task RemovedAsync(Guid authorId, string what, string? reason, CancellationToken ct) =>
        notifier.PublishAsync(new NotificationEvent(NotificationKind.ContentRemoved, Audience.User(authorId), null, null, "/",
            $"removed:{Guid.NewGuid():N}", new Dictionary<string, string> { ["what"] = what, ["reason"] = reason ?? string.Empty }), ct);

    /// <summary>Commentaire signalé : délégués de la filière et du niveau de l'auteur, et administration (regroupé).</summary>
    public Task CommentQueueAsync(string? program, int? level, CancellationToken ct) =>
        notifier.PublishAsync(new NotificationEvent(NotificationKind.ModerationQueue, new Audience(AudienceKind.Moderators, [], program, level), null,
            new NotificationSource(Module, "Queue", "comments"), "/moderation?onglet=commentaires", "mod:comments",
            new Dictionary<string, string> { ["where"] = "commentaires des annonces" }), ct);

    /// <summary>Annonce signalée : administration.</summary>
    public Task AnnouncementQueueAsync(CancellationToken ct) =>
        notifier.PublishAsync(new NotificationEvent(NotificationKind.ModerationQueue, new Audience(AudienceKind.Moderators, []), null,
            new NotificationSource(Module, "Queue", "announcements"), "/admin/moderation?onglet=annonces", "mod:announcements",
            new Dictionary<string, string> { ["where"] = "annonces" }), ct);

    private static NotificationSource Source(Guid id) => new(Module, "Announcement", id.ToString());
}
