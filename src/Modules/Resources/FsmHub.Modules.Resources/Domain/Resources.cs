namespace FsmHub.Modules.Resources.Domain;

public enum ResourceType
{
    Cours,
    Resume,
    TD,
    TP,
    Examen,
    Corrige,
    Autre,
}

public enum ExamSession
{
    Principale,
    Rattrapage,
}

public enum ResourceStatus
{
    /// <summary>Visible par tous les comptes vérifiés.</summary>
    Visible,

    /// <summary>Masquée automatiquement (3 signalements) : en attente d'un modérateur.</summary>
    Masquee,

    /// <summary>Retirée par un modérateur (trace conservée).</summary>
    Retiree,

    /// <summary>Supprimée par son auteur.</summary>
    Supprimee,
}

public enum ReportReason
{
    HorsSujet,
    Doublon,
    Illisible,
    ContenuProtege,
    Inapproprie,
}

public enum ModerationActionType
{
    MasquageAutomatique,
    Retrait,
    Restauration,
}

/// <summary>Type réel d'un fichier, lu dans ses octets (jamais d'après l'extension).</summary>
public enum FileKind
{
    Pdf,
    Jpeg,
    Png,
    Docx,
    Pptx,
}

/// <summary>Ressource partagée : liée à une matière + une filière + un niveau (visible par toutes les classes de ce niveau).</summary>
public sealed class Resource
{
    public Guid Id { get; set; }
    public string Program { get; set; } = string.Empty;
    public int Level { get; set; }
    public string SubjectKey { get; set; } = string.Empty;
    public string SubjectName { get; set; } = string.Empty;
    public ResourceType Type { get; set; }
    public int? ExamYear { get; set; }
    public ExamSession? ExamSession { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public Guid FileId { get; set; }
    public StoredFile File { get; set; } = null!;
    public Guid UploaderId { get; set; }
    public string UploaderFirstName { get; set; } = string.Empty;
    public string UploaderLastName { get; set; } = string.Empty;
    public bool UploadedAsTeacher { get; set; }
    public bool Anonymous { get; set; }
    public ResourceStatus Status { get; set; }
    public int DownloadCount { get; set; }

    /// <summary>Signalements actifs (remis à zéro quand un modérateur restaure la ressource).</summary>
    public int ReportCount { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Fichier stocké une seule fois par empreinte SHA-256, partagé par les ressources qui l'utilisent.</summary>
public sealed class StoredFile
{
    public Guid Id { get; set; }
    public string Sha256 { get; set; } = string.Empty;
    public FileKind Kind { get; set; }
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public string StorageKey { get; set; } = string.Empty;
    public string OriginalName { get; set; } = string.Empty;
    public int? PageCount { get; set; }
    public Guid UploadedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Utilisé par au moins une ressource (sinon supprimé au bout de 24 h).</summary>
    public bool Attached { get; set; }

    /// <summary>Fichier retiré pour contenu protégé : il ne peut plus être redéposé.</summary>
    public bool Blocked { get; set; }

    /// <summary>Contenu effacé de S3 (plus aucune ressource ne l'utilise) ; l'empreinte est gardée.</summary>
    public bool BlobDeleted { get; set; }
}

/// <summary>Téléchargement compté une fois par personne et par ressource.</summary>
public sealed class ResourceDownload
{
    public Guid ResourceId { get; set; }
    public Guid UserId { get; set; }
    public DateTimeOffset FirstAt { get; set; }
}

public sealed class ResourceReport
{
    public Guid Id { get; set; }
    public Guid ResourceId { get; set; }
    public Guid ReporterId { get; set; }
    public ReportReason Reason { get; set; }
    public string? Comment { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>False après une restauration par un modérateur.</summary>
    public bool Active { get; set; } = true;
}

/// <summary>Trace permanente d'une action de modération : qui, quand, quoi, pourquoi.</summary>
public sealed class ModerationEntry
{
    public Guid Id { get; set; }
    public Guid ResourceId { get; set; }

    /// <summary>Null pour le masquage automatique.</summary>
    public Guid? ModeratorId { get; set; }

    public string ModeratorName { get; set; } = string.Empty;
    public ModerationActionType Action { get; set; }
    public ReportReason? Reason { get; set; }
    public string? Note { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
