using FsmHub.SharedKernel.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Resources.Infrastructure;

/// <summary>Espace des fichiers de ressources encore stockés (un fichier identique n'est stocké qu'une fois).</summary>
internal sealed class ResourceStorageUsage(ResourcesDbContext db) : IStorageUsage
{
    public string Area => "Ressources";

    public async Task<long> BytesAsync(CancellationToken cancellationToken = default) =>
        await db.Files.Where(f => !f.BlobDeleted).SumAsync(f => (long?)f.SizeBytes, cancellationToken) ?? 0;
}
