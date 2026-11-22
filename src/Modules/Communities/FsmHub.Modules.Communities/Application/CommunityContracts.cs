using FsmHub.Modules.Communities.Contracts;
using FsmHub.Modules.Communities.Domain;

namespace FsmHub.Modules.Communities.Application;

// ======================= Clubs et groupes =======================

/// <summary>Carte d'annuaire (clubs) ou de liste (groupes). MyRole / MyMembership : ma place dans la communauté.</summary>
public sealed record CommunitySummary(
    Guid Id,
    CommunityKind Kind,
    string Name,
    string Slug,
    string? ImageUrl,
    ClubCategory? Category,
    GroupVisibility? Visibility,
    CommunityStatus Status,
    string ShortDescription,
    int FollowerCount,
    int MemberCount,
    bool IFollow,
    CommunityRole MyRole,
    Membership MyMembership);

/// <summary>
/// Détail. ContentVisible : faux pour un non-membre d'un groupe visible (seuls le nom et la description s'affichent).
/// Les compteurs de quota vidéo ne sont renseignés que pour les administrateurs du club.
/// </summary>
public sealed record CommunityDetail(
    CommunitySummary Community,
    string Description,
    string? Contact,
    string? StatusReason,
    bool ContentVisible,
    bool CanPublish,
    bool CanManage,
    bool CanUploadVideo,
    long? VideoUsedBytes,
    long? VideoQuotaBytes,
    DateTimeOffset? RejoinBlockedUntil,
    DateTimeOffset CreatedAt,
    Guid? ImageId = null);

/// <summary>Demande de club ou création de groupe. ImageId : logo envoyé avant (facultatif).</summary>
public sealed record CommunityRequest(
    string Name,
    string Description,
    Guid? ImageId,
    ClubCategory? Category,
    string? Contact,
    GroupVisibility? Visibility);

public sealed record UploadedImageResponse(Guid ImageId, string Url, int? Width, int? Height);

/// <summary>Personne dans une communauté (comptes actifs seulement ; les comptes suspendus n'apparaissent pas).</summary>
public sealed record PersonDto(
    Guid UserId,
    string Name,
    string AccountRole,
    string? ClassLabel,
    CommunityRole Role,
    Membership Membership,
    string? Position,
    DateTimeOffset? Since,
    bool IsMe,
    string? Handle = null,
    string? AvatarUrl = null);

public sealed record MembershipRequest(string? Position);

public sealed record RoleRequest(CommunityRole Role);

public sealed record TransferRequest(Guid UserId);

public sealed record InviteRequest(IReadOnlyList<Guid> UserIds);

/// <summary>Résultat par personne : Invited, AlreadyMember, AlreadyInvited, Ignored, Blocked.</summary>
public sealed record InviteResult(Guid UserId, string Outcome);

/// <summary>Résultat de recherche de comptes (jamais d'e-mail) : nom affiché et filière / niveau.</summary>
public sealed record UserSearchResult(Guid UserId, string Name, string? ClassLabel);

/// <summary>Invitation reçue dans un groupe.</summary>
public sealed record InvitationDto(CommunitySummary Group, string InvitedBy, DateTimeOffset InvitedAt);

/// <summary>Participation confirmée à un club (profil).</summary>
public sealed record MyClubDto(Guid ClubId, string Name, string Slug, string? ImageUrl, ClubCategory? Category, CommunityRole Role, string? Position);

public sealed record CommunityPage(IReadOnlyList<CommunitySummary> Items, int Total);

public sealed record DecisionRequest(string? Reason);

// ======================= Publications =======================

/// <summary>Publication avec les droits de l'appelant. VideoState / ProcessingError : visibles par l'auteur.</summary>
public sealed record PostDto(
    FeedPost Post,
    PostStatus Status,
    VideoState? VideoState,
    string? ProcessingError,
    bool IsMine,
    bool CanEdit,
    bool CanDelete,
    bool CanReport,
    bool ReportedByMe,
    bool CanModerate);

/// <summary>
/// Publication. ImageIds : images envoyées avant (10 au plus). VideoId : vidéo envoyée (clubs validés).
/// VideoLink : lien YouTube ou Facebook. Événement (clubs) : EventStartsAt obligatoire, EventPlace facultatif.
/// </summary>
public sealed record PostRequest(
    string Body,
    IReadOnlyList<Guid>? ImageIds,
    Guid? VideoId,
    string? VideoLink,
    PostKind Kind = PostKind.Texte,
    DateTimeOffset? EventStartsAt = null,
    string? EventPlace = null);

public sealed record UploadedVideoResponse(Guid VideoId, long SizeBytes, int DurationSeconds, VideoState State);

public sealed record PostPage(IReadOnlyList<PostDto> Items, DateTimeOffset? NextCursor);

public sealed record PostCommentDto(
    Guid Id, string AuthorName, string AuthorRole, string Body, DateTimeOffset CreatedAt, PostCommentStatus Status,
    bool IsMine, bool CanDelete, bool CanReport, bool ReportedByMe, Guid? ParentId = null, string? AuthorHandle = null, string? AuthorAvatarUrl = null);

/// <param name="Body">Texte du commentaire.</param>
/// <param name="ParentId">Répondre à ce commentaire (une réponse à une réponse est rattachée au commentaire d'origine).</param>
public sealed record PostCommentRequest(string Body, Guid? ParentId = null);

// ======================= Modération =======================

public sealed record CommunityReportRequest(FsmHub.SharedKernel.Moderation.ReportReason Reason, string? Comment);

public sealed record CommunityModerationRequest(FsmHub.SharedKernel.Moderation.ReportReason? Reason, string? Note);

/// <summary>Contenu signalé (publication ou commentaire). Escalated : transmis à l'administration.</summary>
public sealed record ReportedItem(
    ReportTarget TargetType,
    Guid TargetId,
    Guid PostId,
    Guid CommunityId,
    string CommunityName,
    CommunityKind CommunityKind,
    string AuthorName,
    string Excerpt,
    string Status,
    int ReportCount,
    IReadOnlyDictionary<FsmHub.SharedKernel.Moderation.ReportReason, int> Reasons,
    IReadOnlyList<string> Comments,
    bool Escalated,
    DateTimeOffset FirstReportAt);

public sealed record CommunityLogDto(CommunityAction Action, string ActorName, string? Note, DateTimeOffset CreatedAt);
