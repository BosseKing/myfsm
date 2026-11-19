namespace FsmHub.Modules.Announcements.Domain;

public enum AnnouncementCategory
{
    Information,
    Examen,
    ChangementEmploiDuTemps,
    Absence,
    Evenement,
}

/// <summary>Rôle de l'auteur au moment de la publication (ordre d'affichage des épinglées).</summary>
public enum AuthorRole
{
    Admin,
    Enseignant,
    Delegue,
}

/// <summary>Portée d'une cible, de la plus large à la plus précise.</summary>
public enum TargetKind
{
    Fac,
    Filiere,
    Niveau,
    Section,
    Td,
    Classe,
}

public enum AnnouncementStatus
{
    Visible,

    /// <summary>Retirée par l'administration (trace conservée).</summary>
    Retiree,

    /// <summary>Supprimée par son auteur.</summary>
    Supprimee,
}

public enum CommentStatus
{
    Visible,

    /// <summary>Masqué automatiquement (3 signalements) : en attente d'un modérateur.</summary>
    Masque,

    /// <summary>Supprimé par son auteur.</summary>
    Supprime,

    /// <summary>Supprimé par l'auteur de l'annonce.</summary>
    SupprimeParAuteurAnnonce,

    /// <summary>Retiré par un modérateur.</summary>
    Retire,
}

public enum ReportedContent
{
    Annonce,
    Commentaire,
}

public sealed class Announcement
{
    public Guid Id { get; set; }
    public Guid AuthorId { get; set; }
    public string AuthorFirstName { get; set; } = string.Empty;
    public string AuthorLastName { get; set; } = string.Empty;
    public AuthorRole AuthorRole { get; set; }
    public string Title { get; set; } = string.Empty;

    /// <summary>Texte en Markdown limité (gras, listes, liens http(s)) : rendu sans HTML côté navigateur.</summary>
    public string Body { get; set; } = string.Empty;

    public AnnouncementCategory Category { get; set; }
    public bool IsImportant { get; set; }

    /// <summary>Épinglée en haut du fil jusqu'à cette date (annonces importantes).</summary>
    public DateTimeOffset? PinnedUntil { get; set; }

    /// <summary>Sort du fil après cette date, mais reste consultable.</summary>
    public DateTimeOffset? ExpiresAt { get; set; }

    public bool CommentsEnabled { get; set; } = true;
    public AnnouncementStatus Status { get; set; }

    /// <summary>Signalements actifs (file de l'administration, sans masquage automatique).</summary>
    public int ReportCount { get; set; }

    public int CommentCount { get; set; }

    /// <summary>Dernier commentaire publié (tableau de bord de l'auteur).</summary>
    public DateTimeOffset? LastCommentAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Dernière modification du contenu (titre, texte, catégorie) : mention « modifiée ».</summary>
    public DateTimeOffset? EditedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public List<AnnouncementTarget> Targets { get; set; } = [];
    public List<AnnouncementFile> Files { get; set; } = [];

    public bool IsPinnedAt(DateTimeOffset now) => IsImportant && PinnedUntil > now && !IsExpiredAt(now);

    public bool IsExpiredAt(DateTimeOffset now) => ExpiresAt is { } e && e <= now;
}

/// <summary>
/// Cible : chaque champ renseigné doit correspondre à la classe du lecteur.
/// Fac : rien ; Filiere : Program ; Niveau : + Level ; Section : + Section ; Td : + Section (null si le niveau
/// n'a pas de section) + Td ; Classe : GroupId.
/// </summary>
public sealed class AnnouncementTarget
{
    public Guid Id { get; set; }
    public Guid AnnouncementId { get; set; }
    public TargetKind Kind { get; set; }
    public string? Program { get; set; }
    public int? Level { get; set; }
    public string? Section { get; set; }
    public int? Td { get; set; }
    public Guid? GroupId { get; set; }

    /// <summary>Libellé figé à la publication (ex : « LSI 1 · Section A »).</summary>
    public string Label { get; set; } = string.Empty;
}

/// <summary>Version précédente d'une annonce modifiée (historique visible par les lecteurs).</summary>
public sealed class AnnouncementRevision
{
    public Guid Id { get; set; }
    public Guid AnnouncementId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public AnnouncementCategory Category { get; set; }

    /// <summary>Date à laquelle cette version a été publiée (création ou modification précédente).</summary>
    public DateTimeOffset PublishedAt { get; set; }

    /// <summary>Date à laquelle elle a été remplacée.</summary>
    public DateTimeOffset ReplacedAt { get; set; }
}

/// <summary>Pièce jointe : envoyée d'abord (en attente 24 h), puis rattachée à l'annonce.</summary>
public sealed class AnnouncementFile
{
    public Guid Id { get; set; }
    public Guid? AnnouncementId { get; set; }
    public FileKind Kind { get; set; }
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public string StorageKey { get; set; } = string.Empty;
    public string OriginalName { get; set; } = string.Empty;
    public int? PageCount { get; set; }
    public int Position { get; set; }
    public Guid UploadedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Contenu effacé de S3 (annonce supprimée ou retirée) ; la ligne est gardée.</summary>
    public bool BlobDeleted { get; set; }
}

public sealed class Comment
{
    public Guid Id { get; set; }
    public Guid AnnouncementId { get; set; }

    /// <summary>Réponse à un commentaire (un seul niveau : toujours le commentaire d'origine).</summary>
    public Guid? ParentId { get; set; }

    public Guid AuthorId { get; set; }
    public string AuthorFirstName { get; set; } = string.Empty;
    public string AuthorLastName { get; set; } = string.Empty;
    public string AuthorRole { get; set; } = string.Empty;

    /// <summary>Filière et niveau de l'auteur à l'écriture : le délégué de ce niveau modère le commentaire.</summary>
    public string? AuthorProgram { get; set; }

    public int? AuthorLevel { get; set; }
    public string Body { get; set; } = string.Empty;
    public CommentStatus Status { get; set; }
    public int ReportCount { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Signalement d'une annonce ou d'un commentaire (un seul actif par compte et par contenu).</summary>
public sealed class ContentReport
{
    public Guid Id { get; set; }
    public ReportedContent TargetType { get; set; }
    public Guid TargetId { get; set; }
    public Guid ReporterId { get; set; }
    public ReportReason Reason { get; set; }
    public string? Comment { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public bool Active { get; set; } = true;
}

/// <summary>Trace permanente : qui, quand, quoi, pourquoi.</summary>
public sealed class ModerationLog
{
    public Guid Id { get; set; }
    public ReportedContent TargetType { get; set; }
    public Guid TargetId { get; set; }
    public Guid? ModeratorId { get; set; }
    public string ModeratorName { get; set; } = string.Empty;
    public ModerationActionType Action { get; set; }
    public ReportReason? Reason { get; set; }
    public string? Note { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>Dernière visite du fil : pastilles « Nouveau » et compteur de l'onglet.</summary>
public sealed class FeedVisit
{
    public Guid UserId { get; set; }
    public DateTimeOffset LastSeenAt { get; set; }
}
