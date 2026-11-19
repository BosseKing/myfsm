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
