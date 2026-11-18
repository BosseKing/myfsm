using FsmHub.Modules.Resources.Domain;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Resources.Application;

internal interface IResourcesDb
{
    DbSet<Resource> Resources { get; }
    DbSet<StoredFile> Files { get; }
    DbSet<ResourceDownload> Downloads { get; }
    DbSet<ResourceReport> Reports { get; }
    DbSet<ModerationEntry> Moderation { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

/// <summary>Recherche et liste (plein texte PostgreSQL).</summary>
internal interface IResourceSearch
{
    /// <summary>Ressources visibles correspondant aux filtres, avec leur fichier.</summary>
    Task<(IReadOnlyList<Resource> Items, int Total)> SearchAsync(ResourceQuery query, CancellationToken cancellationToken);
}

/// <summary>Fichier prêt à stocker : images compressées (sans EXIF), photos assemblées en PDF.</summary>
internal sealed record ProcessedFile(byte[] Content, FileKind Kind, int? PageCount);

internal interface IDocumentProcessor
{
    /// <summary>Images : orientation appliquée, côté le plus long ≤ 2 400 px, métadonnées supprimées. Autres : inchangés.</summary>
    ProcessedFile Prepare(byte[] content, FileKind kind);

    /// <summary>Une page par photo (dans l'ordre), après compression et suppression des EXIF.</summary>
    ProcessedFile PhotosToPdf(IReadOnlyList<byte[]> photos);
}

/// <summary>Anti-aspiration : au plus 100 URL d'aperçu / téléchargement par heure et par compte.</summary>
internal interface IFileUrlLimiter
{
    Task<bool> TryAcquireAsync(Guid userId);
}

/// <summary>Erreur métier renvoyée en Problem Details (code stable).</summary>
internal sealed class ResourceException(int status, string code, string message, IDictionary<string, object?>? extensions = null)
    : Exception(message)
{
    public int Status { get; } = status;
    public string Code { get; } = code;
    public IDictionary<string, object?> Extensions { get; } = extensions ?? new Dictionary<string, object?>();
}

/// <summary>L'appelant, d'après son token et sa classe.</summary>
internal sealed record CallerProfile(Guid UserId, string Role, Guid? GroupId, string? Program, int? Level)
{
    public bool IsAdmin => Role == "Admin";
    public bool IsTeacher => Role == "Enseignant";
    public bool IsDelegate => Role == "Delegue";
}
