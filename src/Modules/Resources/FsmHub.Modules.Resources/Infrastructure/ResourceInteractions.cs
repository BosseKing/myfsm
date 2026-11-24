using FsmHub.Modules.Identity.Contracts;
using FsmHub.Modules.Interactions.Contracts;
using FsmHub.Modules.Notifications.Contracts;
using FsmHub.Modules.Resources.Application;
using FsmHub.Modules.Resources.Domain;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Resources.Infrastructure;

/// <summary>
/// Droits des ressources pour le moteur d'interactions (signalements seulement, pas de commentaires) : voir = ressource
/// en ligne, ou la mienne, ou modérateur ; modérer = délégué de la filière et du niveau, ou administration. Masquée
/// automatiquement au 3e signalement.
/// </summary>
internal sealed class ResourceInteractions(ResourcesDbContext db, ResourceService resources, IUserDirectory users, INotifier notifier) : IInteractionModule
{
    public string Module => ResourceContent.Module;

    public async Task<IReadOnlyDictionary<ContentRef, ContentAccess>> AccessAsync(Guid viewerId, IReadOnlyCollection<ContentRef> contents, CancellationToken cancellationToken = default)
    {
        var result = new Dictionary<ContentRef, ContentAccess>();
        var ids = contents.Where(c => c.Type == ResourceContent.Type).Select(c => c.Id).Distinct().ToList();
        if (ids.Count == 0 || await users.FindAsync(viewerId, cancellationToken) is not { IsActive: true, IsVerified: true } me)
        {
            return result;
        }

        var caller = await resources.ProfileAsync(me.Id, me.Role, me.GroupId, cancellationToken);
        foreach (var r in await db.Resources.AsNoTracking().Where(r => ids.Contains(r.Id) && r.Status != ResourceStatus.Supprimee).ToListAsync(cancellationToken))
        {
            var moderator = ResourceService.CanModerate(caller, r);
            if (r.Status == ResourceStatus.Visible || r.UploaderId == viewerId || moderator)
            {
                result[ResourceContent.Ref(r.Id)] = new ContentAccess(true, false, moderator, r.UploaderId, Label: r.Title, Scope: $"{r.Program}:{r.Level}");
            }
        }

        return result;
    }

    public Task OnCommentAddedAsync(CommentEvent comment, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task OnCommentChangedAsync(CommentEvent comment, CommentChange change, string? reason, CancellationToken cancellationToken = default) => Task.CompletedTask;

    /// <summary>Masquée au 3e signalement (l'auteur est prévenu) ; file du délégué du niveau et de l'administration.</summary>
    public async Task OnContentReportedAsync(ContentRef content, int activeReports, bool hide, CancellationToken cancellationToken = default)
    {
        var r = await db.Resources.FirstOrDefaultAsync(x => x.Id == content.Id, cancellationToken);
        if (r is null)
        {
            return;
        }

        if (hide && r.Status == ResourceStatus.Visible)
        {
            r.Status = ResourceStatus.Masquee;
            await db.SaveChangesAsync(cancellationToken);
            await ResourceNotifications.HiddenAsync(notifier, r, cancellationToken);
        }

        await ResourceNotifications.QueueAsync(notifier, r.Program, r.Level, cancellationToken);
    }
}
