using FsmHub.Modules.Interactions.Contracts;
using FsmHub.Modules.Network.Application;
using FsmHub.Modules.Network.Contracts;
using FsmHub.Modules.Network.Domain;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Network.Infrastructure;

/// <summary>
/// Droits du réseau pour le moteur d'interactions. Publication : la voir = la lire (ni bloqué, ni « Mes connexions »
/// sans connexion, masquée : auteur et administration) ; commenter = publication visible, commentaires ouverts ;
/// l'auteur supprime les commentaires de sa publication ; l'administration modère. Profil, photo, bannière
/// (identifiant du compte) : signalables par qui voit le profil, jamais masqués automatiquement.
/// </summary>
internal sealed class NetworkInteractions(
    INetworkDb db,
    People people,
    NetworkPostService posts,
    NetworkNotifications notifications,
    IInteractions interactions) : IInteractionModule
{

    public string Module => NetworkNotifications.Module;


    public async Task<IReadOnlyDictionary<ContentRef, ContentAccess>> AccessAsync(Guid viewerId, IReadOnlyCollection<ContentRef> contents, CancellationToken cancellationToken = default)
    {
        var result = new Dictionary<ContentRef, ContentAccess>();
        NetworkCaller caller;
        try
        {
            caller = await people.CallerAsync(viewerId, cancellationToken);
        }
        catch (NetworkException)
        {
            return result; // compte non vérifié : rien
        }

        var hidden = await people.HiddenAsync(viewerId, cancellationToken);
        var postIds = contents.Where(c => c.Type == NetworkContent.PostType).Select(c => c.Id).ToList();
        foreach (var p in postIds.Count == 0 ? [] : await posts.ReadableManyAsync(caller, postIds, hidden, cancellationToken))
        {
            result[NetworkContent.Ref(NetworkReportTarget.Publication, p.Id)] = new ContentAccess(true,
                p.Status == NetworkPostStatus.Visible && p.CommentsEnabled, caller.IsAdmin, p.AuthorId,
                Label: "Publication du réseau", CanDeleteComments: p.AuthorId == viewerId);
        }

        var profileRefs = contents.Where(c => c.Type is nameof(NetworkReportTarget.Profil) or nameof(NetworkReportTarget.Photo) or nameof(NetworkReportTarget.Banniere)).ToList();
        if (profileRefs.Count > 0)
        {
            var users = await people.UsersAsync(profileRefs.Select(c => c.Id).Distinct(), cancellationToken);
            foreach (var c in profileRefs)
            {
                if (!hidden.Contains(c.Id) && users.TryGetValue(c.Id, out var u) && u.IsActive && u.IsVerified)
                {
                    result[c] = new ContentAccess(true, false, caller.IsAdmin, u.Id, HideOnReports: false, Label: $"Profil de {u.FirstName} {u.LastName}");
                }
            }
        }

        return result;
    }

    public async Task OnCommentAddedAsync(CommentEvent comment, CancellationToken cancellationToken = default)
    {
        var postId = comment.Content.Id;
        var postAuthor = await RecountAsync(postId, cancellationToken);
        if (comment.ParentId is { } parentId && comment.ParentAuthorId is { } parentAuthor)
        {
            await notifications.RepliedAsync(comment.AuthorId, postId, parentId, parentAuthor, cancellationToken);
        }

        if (postAuthor is { } author && comment.ParentAuthorId != author)
        {
            await notifications.CommentedAsync(comment.AuthorId, postId, author, cancellationToken);
        }
    }

    public async Task OnCommentChangedAsync(CommentEvent comment, CommentChange change, string? reason, CancellationToken cancellationToken = default)
    {
        if (change != CommentChange.Signale)
        {
            await RecountAsync(comment.Content.Id, cancellationToken);
        }

        switch (change)
        {
            case CommentChange.Masque:
                await notifications.QueueAsync(cancellationToken);
                await notifications.HiddenAsync(comment.AuthorId, "commentaire", $"/reseau/publications/{comment.Content.Id}#commentaires", cancellationToken);
                break;
            case CommentChange.Signale:
                await notifications.QueueAsync(cancellationToken);
                break;
            case CommentChange.Retire:
                await notifications.RemovedAsync(comment.AuthorId, "commentaire", reason, cancellationToken);
                break;
        }
    }

    public async Task OnContentReportedAsync(ContentRef content, int activeReports, bool hide, CancellationToken cancellationToken = default)
    {
        if (hide && content.Type == NetworkContent.PostType)
        {
            var post = await db.Posts.FirstOrDefaultAsync(p => p.Id == content.Id && p.Status == NetworkPostStatus.Visible, cancellationToken);
            if (post is not null)
            {
                post.Status = NetworkPostStatus.Masquee;
                await db.SaveChangesAsync(cancellationToken);
                await notifications.HiddenAsync(post.AuthorId, "publication", $"/reseau/publications/{post.Id}", cancellationToken);
            }
        }

        await notifications.QueueAsync(cancellationToken);
    }

    /// <summary>Compteur de la publication recopié du moteur (listes sans requête de plus) ; renvoie l'auteur.</summary>
    private async Task<Guid?> RecountAsync(Guid postId, CancellationToken ct)
    {
        var counts = await interactions.CommentCountsAsync(Module, NetworkContent.PostType, [postId], ct);
        await db.Posts.Where(p => p.Id == postId).ExecuteUpdateAsync(s => s.SetProperty(p => p.CommentCount, counts.GetValueOrDefault(postId)), ct);
        return await db.Posts.Where(p => p.Id == postId).Select(p => (Guid?)p.AuthorId).FirstOrDefaultAsync(ct);
    }
}
