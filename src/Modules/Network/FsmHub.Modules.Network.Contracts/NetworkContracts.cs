namespace FsmHub.Modules.Network.Contracts;

// ======================= Profils et photos (pour tous les modules) =======================

/// <summary>
/// Adresse du profil (/membres/{Handle}) et photo (96 px, servie par /media avec le cookie média, en cache dans le
/// navigateur). Absente pour un compte bloqué dans un sens ou l'autre : initiales, sans lien vers le profil.
/// </summary>
public sealed record ProfileCard(Guid UserId, string Handle, string? AvatarUrl);

public interface IProfileDirectory
{
    /// <summary>Cartes des comptes actifs, sauf ceux qui ont bloqué le lecteur ou qu'il a bloqués.</summary>
    Task<IReadOnlyDictionary<Guid, ProfileCard>> CardsAsync(Guid viewerId, IEnumerable<Guid> userIds, CancellationToken cancellationToken = default);
}

/// <summary>Blocages : appliqués partout (fil, commentaires, recherche, suggestions, listes de membres).</summary>
public interface IBlockList
{
    /// <summary>Comptes que le lecteur a bloqués et comptes qui l'ont bloqué (relu en base : un changement s'applique aussitôt).</summary>
    Task<IReadOnlySet<Guid>> HiddenForAsync(Guid viewerId, CancellationToken cancellationToken = default);
}

/// <summary>Publication suspendue par l'administration : la lecture reste possible.</summary>
public sealed record PostingBan(DateTimeOffset Until, string? Reason);

public interface IPostingSuspension
{
    Task<PostingBan?> ActiveAsync(Guid userId, CancellationToken cancellationToken = default);
}

// ======================= Publications personnelles (fil d'accueil) =======================

public enum NetworkVisibility
{
    /// <summary>Mes connexions (et moi).</summary>
    Connexions,

    /// <summary>Toute la FSM (comptes vérifiés).</summary>
    Fsm,
}

public enum NetworkPostStatus
{
    Visible,

    /// <summary>Masquée automatiquement (3 signalements) : visible seulement par l'auteur et l'administration.</summary>
    Masquee,

    Retiree,
    Supprimee,
}

/// <summary>
/// Auteur d'une publication ou d'un commentaire. Handle / AvatarUrl : null pour un compte bloqué (jamais affiché)
/// ou sans photo. ClassLabel : filière et niveau (« LEEA · 1re année »), jamais la classe exacte.
/// </summary>
public sealed record NetworkAuthor(Guid UserId, string Name, string Role, string? Handle, string? AvatarUrl, string? ClassLabel);

/// <summary>Image : Url (640 px) pour le fil, LargeUrl (1 280 px) pour l'agrandissement.</summary>
public sealed record NetworkImage(Guid Id, string Url, string LargeUrl, int Width, int Height);

/// <summary>Source : « YouTube » (Ref = identifiant) ou « Facebook » (Ref = adresse) ; lecteur chargé au clic.</summary>
public sealed record NetworkVideo(string Source, string Ref);

/// <summary>Publication personnelle, prête à afficher (fil, profil, page de la publication).</summary>
public sealed record NetworkPost(
    Guid Id,
    NetworkAuthor Author,
    string Body,
    NetworkVisibility Visibility,
    IReadOnlyList<NetworkImage> Images,
    NetworkVideo? Video,
    int LikeCount,
    bool LikedByMe,
    int CommentCount,
    bool CommentsEnabled,
    NetworkPostStatus Status,
    bool IsMine,
    bool ReportedByMe,
    DateTimeOffset CreatedAt,
    DateTimeOffset? EditedAt,
    bool IsNew,
    IReadOnlyList<FsmHub.Modules.Resources.Contracts.ResourceLink> Resources);

/// <summary>Publications de mes connexions et publications « Toute la FSM », de la plus récente à la plus ancienne.</summary>
public interface INetworkFeed
{
    Task<IReadOnlyList<NetworkPost>> GetPostsAsync(Guid viewerId, DateTimeOffset since, DateTimeOffset? before, int take, CancellationToken cancellationToken = default);

    /// <summary>Publications arrivées après <paramref name="since"/> (hors les miennes).</summary>
    Task<int> CountNewAsync(Guid viewerId, DateTimeOffset since, CancellationToken cancellationToken = default);
}
