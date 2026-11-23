using FsmHub.Modules.Identity.Application.Abstractions;
using FsmHub.Modules.Identity.Domain;
using FsmHub.Modules.Notifications.Contracts;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Identity.Application;

/// <summary>Notifications du compte : vérifié (par un délégué ou l'administration), changement de rôle, classe à rechoisir.</summary>
internal static class AccountNotifications
{
    public static Task VerifiedAsync(INotifier notifier, Guid userId, Guid verifiedBy, CancellationToken ct) =>
        notifier.PublishAsync(new NotificationEvent(NotificationKind.AccountVerified, Audience.User(userId), verifiedBy, null, "/", $"verified:{userId:N}"), ct);

    public static Task RoleChangedAsync(INotifier notifier, Guid userId, UserRole role, CancellationToken ct) =>
        notifier.PublishAsync(new NotificationEvent(NotificationKind.RoleChanged, Audience.User(userId), null, null,
            role == UserRole.Delegue ? "/delegue" : "/parametres", $"role:{Guid.NewGuid():N}",
            new Dictionary<string, string> { ["role"] = role == UserRole.Delegue ? "délégué de ta classe" : "étudiant" }), ct);

    /// <summary>Comptes qui viennent de devoir rechoisir leur classe (marqués à <paramref name="flaggedAt"/>).</summary>
    public static async Task MustReselectAsync(INotifier notifier, IIdentityDbContext db, DateTimeOffset flaggedAt, CancellationToken ct)
    {
        var ids = await db.Users.AsNoTracking().Where(u => u.MustReselectGroup && u.UpdatedAt == flaggedAt).Select(u => u.Id).ToListAsync(ct);
        if (ids.Count > 0)
        {
            await notifier.PublishAsync(new NotificationEvent(NotificationKind.MustReselectGroup, Audience.Users(ids), null, null, "/classe",
                $"reselect:{flaggedAt.ToUnixTimeSeconds()}"), ct);
        }
    }
}
