using FsmHub.Modules.Notifications.Contracts;
using FsmHub.Modules.Resources.Domain;

namespace FsmHub.Modules.Resources.Application;

/// <summary>Notifications des ressources : dépôt masqué ou retiré (auteur), signalements (délégués du niveau et administration).</summary>
internal static class ResourceNotifications
{
    public const string Module = "Resources";

    public static Task HiddenAsync(INotifier notifier, Resource r, CancellationToken ct) =>
        notifier.PublishAsync(new NotificationEvent(NotificationKind.ContentHidden, Audience.User(r.UploaderId), null, null,
            "/ressources/mes-depots", $"hidden:{r.Id:N}", new Dictionary<string, string> { ["what"] = $"dépôt « {r.Title} »" }), ct);

    public static Task RemovedAsync(INotifier notifier, Resource r, string? reason, CancellationToken ct) =>
        notifier.PublishAsync(new NotificationEvent(NotificationKind.ContentRemoved, Audience.User(r.UploaderId), null, null,
            "/ressources/mes-depots", $"removed:{r.Id:N}", new Dictionary<string, string> { ["what"] = $"dépôt « {r.Title} »", ["reason"] = reason ?? string.Empty }), ct);

    /// <summary>Une notification regroupée par filière et niveau (« 3 nouveaux éléments à modérer »).</summary>
    public static Task QueueAsync(INotifier notifier, string program, int level, CancellationToken ct) =>
        notifier.PublishAsync(new NotificationEvent(NotificationKind.ModerationQueue, new Audience(AudienceKind.Moderators, [], program, level), null,
            new NotificationSource(Module, "Queue", $"{program}:{level}"), "/moderation", $"mod:resources:{program}:{level}",
            new Dictionary<string, string> { ["where"] = $"ressources {program} {level}" }), ct);
}
