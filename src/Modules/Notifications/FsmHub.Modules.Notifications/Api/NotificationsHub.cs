using System.Collections.Concurrent;
using FsmHub.Modules.Notifications.Application;
using FsmHub.SharedKernel.Abstractions;
using FsmHub.SharedKernel.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace FsmHub.Modules.Notifications.Api;

/// <summary>
/// Temps réel (/hubs/notifications) : le serveur prévient le compte que ses notifications ont changé (« changed »),
/// le navigateur relit la cloche. Connexion fermée quand le jeton expire (le client se reconnecte avec un jeton frais)
/// et immédiatement quand la session est révoquée.
/// </summary>
[Authorize(Policy = AuthPolicies.Authenticated)]
internal sealed class NotificationsHub(HubConnections connections) : Hub
{
    public static string UserGroup(Guid userId) => $"u:{userId:N}";

    public override async Task OnConnectedAsync()
    {
        if (!Guid.TryParse(Context.User?.FindFirst(AppClaims.UserId)?.Value, out var userId)
            || !Guid.TryParse(Context.User?.FindFirst(AppClaims.SessionId)?.Value, out var sessionId))
        {
            Context.Abort();
            return;
        }

        connections.Add(sessionId, Context);
        await Groups.AddToGroupAsync(Context.ConnectionId, UserGroup(userId));
        await base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        connections.Remove(Context);
        return base.OnDisconnectedAsync(exception);
    }
}

/// <summary>Connexions ouvertes par session : fermées immédiatement quand la session est révoquée.</summary>
internal sealed class HubConnections : IRealtimeSessions
{
    private readonly ConcurrentDictionary<Guid, ConcurrentDictionary<string, HubCallerContext>> _bySession = new();

    public int Count => _bySession.Values.Sum(s => s.Count);

    public void Add(Guid sessionId, HubCallerContext context)
    {
        context.Items["sid"] = sessionId;
        _bySession.GetOrAdd(sessionId, _ => new()).TryAdd(context.ConnectionId, context);
    }

    public void Remove(HubCallerContext context)
    {
        if (context.Items.TryGetValue("sid", out var sid) && sid is Guid sessionId && _bySession.TryGetValue(sessionId, out var set))
        {
            set.TryRemove(context.ConnectionId, out _);
        }
    }

    public void Disconnect(IEnumerable<Guid> sessionIds)
    {
        foreach (var sessionId in sessionIds)
        {
            if (_bySession.TryRemove(sessionId, out var set))
            {
                foreach (var context in set.Values)
                {
                    context.Abort();
                }
            }
        }
    }
}

internal sealed class RealtimeNotifier(IHubContext<NotificationsHub> hub) : IRealtimeNotifier
{
    public async Task ChangedAsync(IReadOnlyCollection<Guid> userIds)
    {
        foreach (var chunk in userIds.Distinct().Chunk(200))
        {
            await hub.Clients.Groups(chunk.Select(NotificationsHub.UserGroup).ToList()).SendAsync("changed");
        }
    }
}
