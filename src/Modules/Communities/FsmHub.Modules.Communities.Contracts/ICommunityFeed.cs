namespace FsmHub.Modules.Communities.Contracts;

/// <summary>
/// Publication d'un club ou d'un groupe, prête à afficher (fil d'accueil, page du club ou du groupe).
/// CommunityKind : « Club » ou « Groupe ». Kind : « Texte » ou « Evenement ». Les URL d'images et de vidéos
/// sont signées et valables 30 minutes.
/// </summary>
public sealed record FeedPost(
    Guid Id,
    Guid CommunityId,
    string CommunityKind,
    string CommunityName,
    string CommunitySlug,
    string? CommunityImageUrl,
    string AuthorName,
    string Kind,
    string Body,
    IReadOnlyList<FeedPostImage> Images,
    FeedPostVideo? Video,
    FeedPostEvent? Event,
    int CommentCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset? EditedAt,
    bool IsNew,
    IReadOnlyList<FsmHub.Modules.Resources.Contracts.ResourceLink> Resources);

public sealed record FeedPostImage(Guid Id, string Url, int? Width, int? Height);

/// <summary>
/// Source : « YouTube », « Facebook » (lien, lecteur chargé au clic) ou « Fichier » (vidéo envoyée, recompressée).
/// Ref : identifiant YouTube ou adresse Facebook. Url : MP4 signé (Fichier). ThumbnailUrl : vignette (YouTube, Fichier).
/// </summary>
public sealed record FeedPostVideo(string Source, string? Ref, string? Url, string? ThumbnailUrl, int? DurationSeconds);

public sealed record FeedPostEvent(DateTimeOffset StartsAt, string? Place, int InterestedCount, bool InterestedByMe);

/// <summary>Publications des clubs suivis et des groupes dont le lecteur est membre (fil d'accueil).</summary>
public interface ICommunityFeed
{
    /// <summary>Publications antérieures à <paramref name="before"/>, de la plus récente à la plus ancienne.</summary>
    Task<IReadOnlyList<FeedPost>> GetPostsAsync(Guid userId, DateTimeOffset since, DateTimeOffset? before, int take, CancellationToken cancellationToken = default);

    /// <summary>Publications arrivées après <paramref name="since"/> (hors les miennes).</summary>
    Task<int> CountNewAsync(Guid userId, DateTimeOffset since, CancellationToken cancellationToken = default);
}
