using FsmHub.Modules.Network.Application;
using FsmHub.Modules.Network.Domain;
using FsmHub.SharedKernel.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FsmHub.Modules.Network.Infrastructure;

/// <summary>Espace des photos du réseau : images des publications (deux tailles), photos de profil et bannières.</summary>
internal sealed class NetworkStorageUsage(NetworkDbContext db) : IStorageUsage
{
    public string Area => "Réseau (photos, avatars, bannières)";

    public async Task<long> BytesAsync(CancellationToken cancellationToken = default) =>
        (await db.Images.SumAsync(i => i.SizeBytes, cancellationToken) ?? 0)
        + (await db.Profiles.Where(p => p.AvatarVersion != null).SumAsync(p => p.AvatarBytes, cancellationToken) ?? 0)
        + (await db.Profiles.Where(p => p.BannerVersion != null).SumAsync(p => p.BannerBytes, cancellationToken) ?? 0);
}

/// <summary>
/// Rattrapage au démarrage : les fichiers envoyés avant l'enregistrement des tailles sont relus dans le stockage S3
/// (taille de chaque objet), une fois. Un fichier absent compte 0.
/// </summary>
internal sealed partial class NetworkStorageBackfill(IServiceScopeFactory scopes, ILogger<NetworkStorageBackfill> logger) : BackgroundService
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
        var db = scope.ServiceProvider.GetRequiredService<NetworkDbContext>();
        var storage = scope.ServiceProvider.GetRequiredService<IFileStorage>();
        async Task<long> SizeOfAsync(IEnumerable<string> paths)
        {
            long total = 0;
            foreach (var path in paths)
            {
                total += await storage.SizeAsync(MediaPaths.Key(path), ct) ?? 0;
            }

            return total;
        }

        var done = 0;
        foreach (var image in await db.Images.Where(i => i.SizeBytes == null).Take(5000).ToListAsync(ct))
        {
            image.SizeBytes = await SizeOfAsync([MediaPaths.Image(image.Id, NetworkLimits.ImageSmall), MediaPaths.Image(image.Id, NetworkLimits.ImageLarge)]);
            done++;
        }

        foreach (var p in await db.Profiles.Where(p => (p.AvatarVersion != null && p.AvatarBytes == null) || (p.BannerVersion != null && p.BannerBytes == null)).Take(5000).ToListAsync(ct))
        {
            if (p.AvatarVersion is { } a && p.AvatarBytes is null)
            {
                p.AvatarBytes = await SizeOfAsync([MediaPaths.Avatar(p.UserId, a, NetworkLimits.AvatarSmall), MediaPaths.Avatar(p.UserId, a, NetworkLimits.AvatarLarge)]);
                done++;
            }

            if (p.BannerVersion is { } b && p.BannerBytes is null)
            {
                p.BannerBytes = await SizeOfAsync([MediaPaths.Banner(p.UserId, b, NetworkLimits.BannerSmall), MediaPaths.Banner(p.UserId, b, NetworkLimits.BannerLarge)]);
                done++;
            }
        }

        await db.SaveChangesAsync(ct);
        if (done > 0)
        {
            LogBackfilled(done);
        }

        return done;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Stockage du réseau : taille de {Count} fichier(s) relue dans le stockage.")]
    private partial void LogBackfilled(int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Rattrapage des tailles du réseau impossible (nouvel essai au prochain démarrage).")]
    private partial void LogFailed(Exception ex);
}
