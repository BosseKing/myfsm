namespace FsmHub.Modules.Communities.Domain;

public enum CommunityKind
{
    Club,
    Groupe,
}

public enum CommunityStatus
{
    /// <summary>Club : demande en attente de validation par l'administration (invisible publiquement).</summary>
    EnAttente,

    /// <summary>Club : demande refusée (avec motif). Le nom redevient libre.</summary>
    Refuse,

    Actif,

    /// <summary>Suspendu par l'administration : contenu masqué, trace conservée.</summary>
    Suspendu,

    /// <summary>Supprimé (suppression logique) ; les fichiers sont effacés ensuite.</summary>
    Supprime,
}

public enum GroupVisibility
{
    /// <summary>Trouvable par recherche ; « Demander à rejoindre ». Contenu réservé aux membres.</summary>
    Visible,

    /// <summary>Introuvable, uniquement sur invitation (404 pour les non-membres).</summary>
    Secret,
}

public enum ClubCategory
{
    Culture,
    Sciences,
    Sport,
    Entraide,
    Engagement,
    Loisirs,
    Autre,
}

/// <summary>
/// Rôle de gestion. Responsable : responsable du club ou créateur du groupe (un seul, transférable).
/// Rédacteur : clubs seulement (publie).
/// </summary>
public enum CommunityRole
{
    Aucun,
    Redacteur,
    Admin,
    Responsable,
}

/// <summary>Appartenance : « je déclare, le club confirme » (club) ; demande ou invitation (groupe).</summary>
public enum Membership
{
    Aucun,

    /// <summary>Club : « Je suis membre », en attente de confirmation par un administrateur du club.</summary>
    Declare,

    /// <summary>Groupe : demande à rejoindre, en attente d'un administrateur.</summary>
    Demande,

    /// <summary>Groupe : invitation à accepter ou refuser.</summary>
    Invite,

    Confirme,
}

public enum PostKind
{
    Texte,
    Evenement,
}

public enum PostStatus
{
    Visible,

    /// <summary>Vidéo envoyée en cours de recompression : visible seulement par l'auteur.</summary>
    EnTraitement,

    /// <summary>La vidéo n'a pas pu être traitée : visible seulement par l'auteur, qui peut la supprimer.</summary>
    Echec,

    /// <summary>Masquée automatiquement (3 signalements).</summary>
    Masquee,

    Retiree,
    Supprimee,
}

public enum MediaKind
{
    Image,
    Video,

    /// <summary>Logo d'un club ou image d'un groupe.</summary>
    Logo,
}

public enum VideoState
{
    EnAttente,
    EnCours,
    Prete,
    Echec,
}

public enum VideoProvider
{
    YouTube,
    Facebook,
}

public enum PostCommentStatus
{
    Visible,
    Masque,
    Supprime,
    Retire,
}

public enum ReportTarget
{
    Publication,
    Commentaire,
}

public enum CommunityAction
{
    Validation,
    Refus,
    Suspension,
    Reactivation,
    Suppression,
    Passation,
    ChangementRole,
    RetraitMembre,
    MasquageAutomatique,
    Retrait,
    Restauration,
    Escalade,
}

public sealed class Community
{
    public Guid Id { get; set; }
    public CommunityKind Kind { get; set; }
    public string Name { get; set; } = string.Empty;

    /// <summary>Nom sans accents ni casse : unique parmi les clubs en attente, actifs ou suspendus.</summary>
    public string NameKey { get; set; } = string.Empty;

    public string Slug { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public Guid? ImageId { get; set; }
    public ClubCategory? Category { get; set; }
    public string? Contact { get; set; }
    public GroupVisibility? Visibility { get; set; }
    public CommunityStatus Status { get; set; }
    public string? StatusReason { get; set; }
    public Guid CreatedBy { get; set; }
    public long VideoQuotaBytes { get; set; }
    public long VideoUsedBytes { get; set; }
    public int FollowerCount { get; set; }
    public int MemberCount { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }

    /// <summary>Fichiers effacés de S3 après la suppression.</summary>
    public bool FilesPurged { get; set; }

    public bool IsClub => Kind == CommunityKind.Club;
}

/// <summary>Une ligne par personne et par communauté : rôle de gestion et appartenance, indépendants.</summary>
public sealed class CommunityPerson
{
    public Guid CommunityId { get; set; }
    public Guid UserId { get; set; }
    public CommunityRole Role { get; set; }
    public Membership Membership { get; set; }

    /// <summary>Poste déclaré (ex : trésorier).</summary>
    public string? Position { get; set; }

    public Guid? InvitedBy { get; set; }
    public DateTimeOffset? InvitedAt { get; set; }
    public DateTimeOffset? RequestedAt { get; set; }
    public DateTimeOffset? ConfirmedAt { get; set; }

    /// <summary>Groupe : retiré par un administrateur, ne peut pas redemander avant cette date.</summary>
    public DateTimeOffset? RejoinBlockedUntil { get; set; }

    /// <summary>Groupe : l'utilisateur ignore définitivement les invitations de ce groupe.</summary>
    public bool InvitesIgnored { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class ClubFollower
{
    public Guid CommunityId { get; set; }
    public Guid UserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class Post
{
    public Guid Id { get; set; }
    public Guid CommunityId { get; set; }
    public Guid AuthorId { get; set; }
    public string AuthorFirstName { get; set; } = string.Empty;
    public string AuthorLastName { get; set; } = string.Empty;
    public string AuthorRole { get; set; } = string.Empty;
    public PostKind Kind { get; set; }
    public string Body { get; set; } = string.Empty;
    public VideoProvider? VideoProvider { get; set; }
    public string? VideoRef { get; set; }
    public DateTimeOffset? EventStartsAt { get; set; }
    public string? EventPlace { get; set; }
    public PostStatus Status { get; set; }
    public int InterestedCount { get; set; }
    public int CommentCount { get; set; }
    public int ReportCount { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? EditedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public List<PostMedia> Media { get; set; } = [];
}

/// <summary>Image, vidéo envoyée ou logo : envoyé d'abord (en attente 24 h), puis rattaché.</summary>
public sealed class PostMedia
{
    public Guid Id { get; set; }
    public Guid? PostId { get; set; }
    public Guid CommunityId { get; set; }
    public Guid UploadedBy { get; set; }
    public MediaKind Kind { get; set; }

    /// <summary>Image prête ou vidéo recompressée (null tant que la vidéo n'est pas prête).</summary>
    public string? StorageKey { get; set; }

    /// <summary>Vidéo originale, supprimée après une recompression réussie (24 h après un échec).</summary>
    public string? RawKey { get; set; }

    public string? ThumbnailKey { get; set; }

    /// <summary>Octets de la miniature ; null : à relire dans le stockage (rattrapage).</summary>
    public long? ThumbnailBytes { get; set; }
    public string ContentType { get; set; } = string.Empty;

    /// <summary>Taille finale (vidéo : après recompression), comptée dans le quota du club.</summary>
    public long SizeBytes { get; set; }

    public long RawSizeBytes { get; set; }
    public int? Width { get; set; }
    public int? Height { get; set; }
    public int? DurationSeconds { get; set; }
    public int Position { get; set; }
    public VideoState? VideoState { get; set; }
    public string? Error { get; set; }
    public int Attempts { get; set; }
    public bool Attached { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ProcessingStartedAt { get; set; }
    public DateTimeOffset? ProcessedAt { get; set; }
    public bool BlobDeleted { get; set; }
}

public sealed class EventInterest
{
    public Guid PostId { get; set; }
    public Guid UserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class PostComment
{
    public Guid Id { get; set; }
    public Guid PostId { get; set; }

    /// <summary>Réponse à un commentaire (un seul niveau : toujours le commentaire d'origine).</summary>
    public Guid? ParentId { get; set; }

    public Guid CommunityId { get; set; }
    public Guid AuthorId { get; set; }
    public string AuthorFirstName { get; set; } = string.Empty;
    public string AuthorLastName { get; set; } = string.Empty;
    public string AuthorRole { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public PostCommentStatus Status { get; set; }
    public int ReportCount { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Signalement d'une publication ou d'un commentaire (un seul actif par compte et par contenu).</summary>
public sealed class CommunityReport
{
    public Guid Id { get; set; }
    public Guid CommunityId { get; set; }
    public ReportTarget TargetType { get; set; }
    public Guid TargetId { get; set; }
    public Guid ReporterId { get; set; }
    public FsmHub.SharedKernel.Moderation.ReportReason Reason { get; set; }
    public string? Comment { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public bool Active { get; set; } = true;

    /// <summary>Groupe : transmis à l'administration (par un admin du groupe, ou après 72 h sans traitement).</summary>
    public DateTimeOffset? EscalatedAt { get; set; }
}

/// <summary>Trace permanente : qui, quand, quoi, pourquoi (communauté, membres, publications, commentaires).</summary>
public sealed class CommunityLog
{
    public Guid Id { get; set; }
    public Guid CommunityId { get; set; }

    /// <summary>Publication, commentaire ou personne concernée (null : la communauté elle-même).</summary>
    public Guid? TargetId { get; set; }

    public Guid? ActorId { get; set; }
    public string ActorName { get; set; } = string.Empty;
    public CommunityAction Action { get; set; }
    public string? Note { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
