using FsmHub.Modules.Network.Application;
using FsmHub.Modules.Notifications.Contracts;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Network.Infrastructure;

/// <summary>
/// Accès aux contenus du réseau à l'affichage d'une notification : publication encore lisible (ni supprimée, ni
/// masquée, ni « Mes connexions » sans connexion), profil visible (compte actif, pas de blocage), file de
/// modération non vide (administration).
/// </summary>
internal sealed class NetworkNotificationSources(People people, NetworkPostService posts, INetworkDb db) : INotificationSourceProvider
{
    public string Module => NetworkNotifications.Module;

    public async Task<IReadOnlySet<string>> AccessibleAsync(Guid viewerId, IReadOnlyCollection<NotificationSource> sources, CancellationToken cancellationToken = default)
    {
        var result = new HashSet<string>();
        NetworkCaller caller;
        try
        {
            caller = await people.CallerAsync(viewerId, cancellationToken);
        }
        catch (NetworkException)
        {
            return result;
        }

        var hidden = await people.HiddenAsync(viewerId, cancellationToken);
        foreach (var source in sources)
        {
            var ok = source.Type switch
            {
                "Post" => Guid.TryParse(source.Id, out var postId) && await posts.CanReadAsync(caller, postId, cancellationToken),
                "Profile" => Guid.TryParse(source.Id, out var userId) && !hidden.Contains(userId)
                    && await people.UserAsync(userId, cancellationToken) is { IsActive: true, IsVerified: true },
                "Queue" => caller.IsAdmin && await db.Reports.AnyAsync(r => r.Active, cancellationToken),
                _ => false,
            };
            if (ok)
            {
                result.Add(source.Id);
            }
        }

        return result;
    }
}
