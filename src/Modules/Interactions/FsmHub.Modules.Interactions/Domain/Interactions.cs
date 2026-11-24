namespace FsmHub.Modules.Interactions.Domain;

public enum InteractionCommentStatus
{
    Visible,

    /// <summary>Masqué automatiquement (3 signalements) : en attente d'un modérateur.</summary>
    Masque,

    /// <summary>Supprimé par son auteur, ou retiré par la modération.</summary>
    Supprime,
}

/// <summary>Commentaire (ou réponse, un seul niveau) sur un contenu d'un module.</summary>
public sealed class Comment
{
    public Guid Id { get; set; }
    public string Module { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public Guid ContentId { get; set; }

    /// <summary>Réponse : toujours le commentaire d'origine (un seul niveau).</summary>
    public Guid? ParentId { get; set; }

    public Guid AuthorId { get; set; }
    public string Body { get; set; } = string.Empty;
    public InteractionCommentStatus Status { get; set; }
    public int ReportCount { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? EditedAt { get; set; }
}

/// <summary>
/// Signalement d'un commentaire (TargetType « Comment ») ou d'un contenu (type du module). Un seul actif par compte
/// et par cible ; « classé » (Active = false) après une décision.
/// </summary>
public sealed class Report
{
    public Guid Id { get; set; }
    public string Module { get; set; } = string.Empty;
    public string TargetType { get; set; } = string.Empty;
    public Guid TargetId { get; set; }
    public Guid ReporterId { get; set; }
    public ReportReason Reason { get; set; }
    public string? Comment { get; set; }
    public bool Active { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>Trace de modération (permanente) : qui, quand, quoi, pourquoi.</summary>
public sealed class ModerationLog
{
    public Guid Id { get; set; }
    public string Module { get; set; } = string.Empty;
    public string TargetType { get; set; } = string.Empty;
    public Guid TargetId { get; set; }
    public Guid? TargetUserId { get; set; }
    public Guid? ActorId { get; set; }
    public string ActorName { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string? Reason { get; set; }
    public string? Note { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public static class InteractionRules
{
    public const string CommentType = "Comment";
    public const int CommentMax = 1000;
    public const int ReportCommentMax = 500;
    public const int NoteMax = 500;

    /// <summary>30 commentaires par heure, par compte et par module.</summary>
    public const int CommentsPerHour = 30;

    /// <summary>Contenus par appel (fil d'un cours, page de publications).</summary>
    public const int MaxThreadsPerRequest = 50;
}
