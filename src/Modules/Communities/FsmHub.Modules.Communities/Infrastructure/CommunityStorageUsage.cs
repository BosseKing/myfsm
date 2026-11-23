using FsmHub.SharedKernel.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FsmHub.Modules.Communities.Infrastructure;

/// <summary>Espace des images et vidéos des clubs et groupes (vidéo originale tant qu'elle est gardée, miniatures comprises).</summary>
internal sealed class CommunityStorageUsage(CommunitiesDbContext db) : IStorageUsage
{
    public string Area => "Images et vidéos des clubs et groupes";

    public async Task<long> BytesAsync(CancellationToken cancellationToken = default) =>
        await db.Media.Where(m => !m.BlobDeleted)
            .SumAsync(m => (long?)(m.SizeBytes + (m.RawKey != null ? m.RawSizeBytes : 0) + (m.ThumbnailKey != null ? m.ThumbnailBytes ?? 0 : 0)), cancellationToken) ?? 0;
}

/// <summary>Rattrapage au démarrage : taille des miniatures envoyées avant leur enregistrement, relue dans le stockage S3.</summary>
internal sealed partial class CommunityStorageBackfill(IServiceScopeFactory scopes, ILogger<CommunityStorageBackfill> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
            await RunAsync(stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            LogFailed(ex);
        }
    }

    internal async Task<int> RunAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CommunitiesDbContext>();
        var storage = scope.ServiceProvider.GetRequiredService<IFileStorage>();
        var list = await db.Media.Where(m => m.ThumbnailKey != null && m.ThumbnailBytes == null && !m.BlobDeleted).Take(5000).ToListAsync(ct);
        foreach (var m in list)
        {
            m.ThumbnailBytes = await storage.SizeAsync(m.ThumbnailKey!, ct) ?? 0;
        }

        await db.SaveChangesAsync(ct);
        return list.Count;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Rattrapage des tailles des miniatures impossible (nouvel essai au prochain démarrage).")]
    private partial void LogFailed(Exception ex);
}
