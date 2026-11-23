using FsmHub.SharedKernel.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Announcements.Infrastructure;

/// <summary>Espace des pièces jointes des annonces encore stockées.</summary>
internal sealed class AnnouncementStorageUsage(AnnouncementsDbContext db) : IStorageUsage
{
    public string Area => "Pièces jointes des annonces";

    public async Task<long> BytesAsync(CancellationToken cancellationToken = default) =>
        await db.Files.Where(f => !f.BlobDeleted).SumAsync(f => (long?)f.SizeBytes, cancellationToken) ?? 0;
}
