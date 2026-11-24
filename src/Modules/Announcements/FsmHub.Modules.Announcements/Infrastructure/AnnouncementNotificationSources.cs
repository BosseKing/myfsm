using FsmHub.Modules.Announcements.Application;
using FsmHub.Modules.Announcements.Domain;
using FsmHub.Modules.Identity.Contracts;
using FsmHub.Modules.Notifications.Contracts;

namespace FsmHub.Modules.Announcements.Infrastructure;

/// <summary>Accès aux annonces à l'affichage d'une notification : annonce en ligne qui me concerne, files de modération non vides.</summary>
internal sealed class AnnouncementNotificationSources(AnnouncementService announcements, FsmHub.Modules.Interactions.Contracts.IInteractions interactions, IUserDirectory users)
    : INotificationSourceProvider
{
    public string Module => AnnouncementNotifications.Module;

    public async Task<IReadOnlySet<string>> AccessibleAsync(Guid viewerId, IReadOnlyCollection<NotificationSource> sources, CancellationToken cancellationToken = default)
    {
        var result = new HashSet<string>();
        var me = await users.FindAsync(viewerId, cancellationToken);
        if (me is not { IsActive: true, IsVerified: true })
        {
            return result;
        }

        var caller = await announcements.CallerAsync(me.Id, me.Role, me.GroupId, cancellationToken);
        foreach (var source in sources)
        {
            try
            {
                var ok = source.Type switch
                {
                    "Announcement" when Guid.TryParse(source.Id, out var id) =>
                        (await announcements.LoadReadableAsync(caller, id, cancellationToken)).Status == AnnouncementStatus.Visible,
                    "Queue" when source.Id == "comments" => await interactions.CommentQueueCountAsync(viewerId, AnnouncementContent.Module, cancellationToken) > 0,
                    "Queue" when source.Id == "announcements" => caller.IsAdmin && (await announcements.ReportedAsync(caller, cancellationToken)).Count > 0,
                    _ => false,
                };
                if (ok)
                {
                    result.Add(source.Id);
                }
            }
            catch (AnnouncementException)
            {
                // inaccessible
            }
        }

        return result;
    }
}
