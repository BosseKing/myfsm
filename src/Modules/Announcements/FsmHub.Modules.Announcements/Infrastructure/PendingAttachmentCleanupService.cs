using FsmHub.SharedKernel.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FsmHub.Modules.Announcements.Infrastructure;

/// <summary>Pièces jointes envoyées mais jamais rattachées à une annonce : effacées après 24 h (base et S3), toutes les heures.</summary>
internal sealed partial class PendingAttachmentCleanupService(
    IServiceScopeFactory scopes, TimeProvider clock, ILogger<PendingAttachmentCleanupService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1), clock);
        do
        {
            try
            {
                await CleanAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogFailed(ex);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    internal async Task CleanAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AnnouncementsDbContext>();
        var storage = scope.ServiceProvider.GetRequiredService<IFileStorage>();
        var limit = clock.GetUtcNow() - FileLimits.PendingFileLifetime;

        var stale = await db.Files.Where(f => f.AnnouncementId == null && f.CreatedAt < limit).Take(200).ToListAsync(ct);
        foreach (var file in stale)
        {
            if (!file.BlobDeleted)
            {
                await storage.DeleteAsync(file.StorageKey, ct);
            }

            db.Files.Remove(file);
        }

        if (stale.Count > 0)
        {
            await db.SaveChangesAsync(ct);
            LogCleaned(stale.Count);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "{Count} pièce(s) jointe(s) jamais publiée(s) supprimée(s).")]
    private partial void LogCleaned(int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "Nettoyage des pièces jointes non publiées en échec.")]
    private partial void LogFailed(Exception ex);
}
