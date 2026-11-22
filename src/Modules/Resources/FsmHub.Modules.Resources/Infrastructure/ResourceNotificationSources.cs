using FsmHub.Modules.Identity.Contracts;
using FsmHub.Modules.Notifications.Contracts;
using FsmHub.Modules.Resources.Application;

namespace FsmHub.Modules.Resources.Infrastructure;

/// <summary>File de modération des ressources encore non vide pour ce modérateur.</summary>
internal sealed class ResourceNotificationSources(ResourceService resources, IUserDirectory users) : INotificationSourceProvider
{
    public string Module => ResourceNotifications.Module;

    public async Task<IReadOnlySet<string>> AccessibleAsync(Guid viewerId, IReadOnlyCollection<NotificationSource> sources, CancellationToken cancellationToken = default)
    {
        var result = new HashSet<string>();
        var me = await users.FindAsync(viewerId, cancellationToken);
        if (me is not { IsActive: true, IsVerified: true } || !sources.Any(s => s.Type == "Queue"))
        {
            return result;
        }

        try
        {
            var caller = await resources.ProfileAsync(me.Id, me.Role, me.GroupId, cancellationToken);
            var queue = await resources.ModerationQueueAsync(caller, cancellationToken);
            foreach (var source in sources.Where(s => s.Type == "Queue"))
            {
                var parts = source.Id.Split(':');
                if (parts.Length == 2 && queue.Any(i => i.Resource.Program == parts[0] && i.Resource.Level.ToString() == parts[1]))
                {
                    result.Add(source.Id);
                }
            }
        }
        catch (ResourceException)
        {
            // pas modérateur
        }

        return result;
    }
}
