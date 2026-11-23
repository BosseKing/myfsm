using FsmHub.SharedKernel.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Communities.Infrastructure;

/// <summary>Espace des images et vidéos des clubs et groupes (vidéo originale comprise tant qu'elle est gardée).</summary>
internal sealed class CommunityStorageUsage(CommunitiesDbContext db) : IStorageUsage
{
    public string Area => "Images et vidéos des clubs et groupes";

    public async Task<long> BytesAsync(CancellationToken cancellationToken = default) =>
        await db.Media.Where(m => !m.BlobDeleted)
            .SumAsync(m => (long?)(m.SizeBytes + (m.RawKey != null ? m.RawSizeBytes : 0)), cancellationToken) ?? 0;
}
