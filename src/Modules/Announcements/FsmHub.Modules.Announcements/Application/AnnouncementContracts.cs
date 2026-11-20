using FsmHub.Modules.Announcements.Domain;

namespace FsmHub.Modules.Announcements.Application;

/// <summary>Cible demandée. Fac : rien ; Filiere : Program ; Niveau : + Level ; Section : + Section ; Td : + Td ; Classe : GroupId.</summary>
public sealed record TargetRequest(TargetKind Kind, string? Program, int? Level, string? Section, int? Td, Guid? GroupId);

public sealed record TargetDto(TargetKind Kind, string? Program, int? Level, string? Section, int? Td, Guid? GroupId, string Label);

public sealed record AttachmentDto(Guid Id, string Name, FileKind Kind, long SizeBytes, int? PageCount, bool Previewable);

/// <summary>
/// Annonce dans une liste (fil, mes annonces). IsPinned : épinglée en ce moment. IsNew : arrivée depuis la
/// dernière visite du fil (jamais pour mes propres annonces).
/// </summary>
public sealed record AnnouncementSummary(
    Guid Id,
    string Title,
    string Excerpt,
    AnnouncementCategory Category,
    string AuthorName,
    AuthorRole AuthorRole,
    IReadOnlyList<string> Targets,
    bool IsImportant,
    bool IsPinned,
    DateTimeOffset? PinnedUntil,
    DateTimeOffset? ExpiresAt,
    bool IsExpired,
    DateTimeOffset CreatedAt,
    DateTimeOffset? EditedAt,
    int AttachmentCount,
    int CommentCount,
    AnnouncementStatus Status,
    bool IsMine,
    bool IsNew,
    DateTimeOffset? LastCommentAt = null);

/// <summary>Détail, avec les droits de l'appelant. ReportCount : visible par l'auteur et l'administration.</summary>
public sealed record AnnouncementDetail(
    AnnouncementSummary Announcement,
    string Body,
    IReadOnlyList<TargetDto> TargetDetails,
    IReadOnlyList<AttachmentDto> Attachments,
    bool CommentsEnabled,
    bool CanComment,
    bool CanEdit,
    bool CanModerate,
    int ReportCount,
    bool ReportedByMe,
    string? RemovalReason);

/// <summary>
/// Création ou modification. IsImportant : épinglée jusqu'à PinnedUntil (30 jours au plus).
/// ExpiresAt : facultatif, l'annonce sort du fil ensuite. FileIds : pièces jointes envoyées avant (5 au plus).
/// </summary>
public sealed record AnnouncementRequest(
    string Title,
    string Body,
    AnnouncementCategory Category,
    IReadOnlyList<TargetRequest> Targets,
    IReadOnlyList<Guid>? FileIds,
    bool IsImportant,
    DateTimeOffset? PinnedUntil,
    DateTimeOffset? ExpiresAt,
    bool CommentsEnabled = true);

/// <summary>
/// Ce que l'appelant peut publier. AnyTarget : enseignant ou admin (arbre complet des classes).
/// Suggested : cibles proposées (pour un délégué : sa classe, son TD, sa section, son niveau).
/// </summary>
public sealed record PublishOptions(
    bool CanPublish,
    bool AnyTarget,
    bool CanTargetFac,
    IReadOnlyList<TargetDto> Suggested,
    int ActivePins,
    int? MaxActivePins);

public sealed record RevisionDto(string Title, string Body, AnnouncementCategory Category, DateTimeOffset PublishedAt, DateTimeOffset ReplacedAt);

public sealed record UploadedAttachmentResponse(Guid FileId, string Name, FileKind Kind, long SizeBytes, int? PageCount);

public sealed record AttachmentUrlResponse(string Url, string FileName, string ContentType, DateTimeOffset ExpiresAt);

public sealed record CommentsEnabledRequest(bool Enabled);

/// <summary>Chiffres des annonces pour le tableau de bord de l'administration.</summary>
public sealed record AnnouncementStatsResponse(
    int Online, int PublishedLast7Days, int CommentsLast7Days, int Pinned, int ReportedAnnouncements, int CommentsToModerate,
    IReadOnlyDictionary<AuthorRole, int> PublishedLast7DaysByRole);

/// <summary>Toutes les annonces (admin) : Status null = toutes sauf supprimées ; Expired : expirées seulement.</summary>
public sealed record AdminAnnouncementPage(IReadOnlyList<AnnouncementSummary> Items, int Total, int Page, int PageSize);

// ======================= Commentaires =======================

/// <summary>CanDelete : auteur du commentaire ou de l'annonce. Status Masque : visible seulement par son auteur.</summary>
public sealed record CommentDto(
    Guid Id,
    string AuthorName,
    string AuthorRole,
    string Body,
    DateTimeOffset CreatedAt,
    CommentStatus Status,
    bool IsMine,
    bool CanDelete,
    bool CanReport,
    bool ReportedByMe,
    Guid? ParentId = null,
    string? AuthorHandle = null,
    string? AuthorAvatarUrl = null);

/// <param name="Body">Texte du commentaire.</param>
/// <param name="ParentId">Répondre à ce commentaire (une réponse à une réponse est rattachée au commentaire d'origine).</param>
public sealed record CommentRequest(string Body, Guid? ParentId = null);

// ======================= Signalements et modération =======================

public sealed record ContentReportRequest(ReportReason Reason, string? Comment);

/// <summary>Note : explication obligatoire pour un retrait.</summary>
public sealed record ContentModerationRequest(ReportReason? Reason, string? Note);

public sealed record ReportedAnnouncementItem(
    AnnouncementSummary Announcement,
    int ReportCount,
    IReadOnlyDictionary<ReportReason, int> Reasons,
    IReadOnlyList<string> Comments);

public sealed record ReportedCommentItem(
    Guid CommentId,
    Guid AnnouncementId,
    string AnnouncementTitle,
    string AuthorName,
    string? AuthorProgram,
    int? AuthorLevel,
    string Body,
    CommentStatus Status,
    DateTimeOffset CreatedAt,
    int ReportCount,
    IReadOnlyDictionary<ReportReason, int> Reasons,
    IReadOnlyList<string> Comments);

public sealed record ModerationLogDto(
    ModerationActionType Action, string ModeratorName, ReportReason? Reason, string? Note, DateTimeOffset CreatedAt);

// ======================= Fil d'actualité =======================

public enum FeedItemType
{
    Annonce,
    Ressources,

    /// <summary>Publication d'un club suivi ou d'un groupe dont je suis membre.</summary>
    Publication,

    /// <summary>Publication personnelle (mes connexions, ou « Toute la FSM »).</summary>
    Reseau,
}

/// <summary>Filtre du fil : tout, annonces seulement, ressources seulement.</summary>
public enum FeedFilter
{
    Tout,
    Annonces,
    Ressources,

    /// <summary>« Clubs &amp; groupes ».</summary>
    Communautes,

    /// <summary>Publications personnelles de mes connexions et « Toute la FSM ».</summary>
    Reseau,
}

/// <summary>« 5 nouvelles ressources en Algèbre 1 » : ressources d'une matière publiées le même jour.</summary>
public sealed record ResourceGroupDto(
    string Program, int Level, string SubjectKey, string SubjectName, DateOnly Day, int Count, int NewCount, IReadOnlyList<string> LatestTitles);

public sealed record FeedItem(
    FeedItemType Type, DateTimeOffset At, bool IsNew, AnnouncementSummary? Announcement, ResourceGroupDto? Resources,
    FsmHub.Modules.Communities.Contracts.FeedPost? Post = null,
    FsmHub.Modules.Network.Contracts.NetworkPost? NetworkPost = null);

/// <summary>
/// Pinned : 3 épinglées au plus (première page seulement). NextCursor : à repasser pour la page suivante (null : fin).
/// Since : date de la visite précédente utilisée pour « Nouveau » (à repasser avec le curseur).
/// </summary>
public sealed record FeedPage(
    IReadOnlyList<AnnouncementSummary> Pinned,
    IReadOnlyList<FeedItem> Items,
    DateTimeOffset? NextCursor,
    DateTimeOffset Since,
    bool HasClass);

public sealed record UnreadCountResponse(int Count);

public sealed record FeedSeenResponse(DateTimeOffset PreviousSeenAt, DateTimeOffset SeenAt);
