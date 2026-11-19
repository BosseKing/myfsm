using FsmHub.Modules.Communities.Domain;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Communities.Application;

internal interface ICommunitiesDb
{
    DbSet<Community> Communities { get; }
    DbSet<CommunityPerson> People { get; }
    DbSet<ClubFollower> Followers { get; }
    DbSet<Post> Posts { get; }
    DbSet<PostMedia> Media { get; }
    DbSet<EventInterest> Interests { get; }
    DbSet<PostComment> Comments { get; }
    DbSet<CommunityReport> Reports { get; }
    DbSet<CommunityLog> Logs { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

/// <summary>Durée et dimensions d'une vidéo, lues par ffprobe.</summary>
internal sealed record VideoInfo(double DurationSeconds, int Width, int Height);

/// <summary>Fichiers produits par la recompression (chemins locaux temporaires).</summary>
internal sealed record TranscodedVideo(string VideoPath, string ThumbnailPath, int Width, int Height, double DurationSeconds);

/// <summary>
/// ffprobe / ffmpeg : H.264, 720p au plus, MP4 « faststart », vignette. Un seul thread, priorité basse :
/// l'API reste réactive pendant le traitement.
/// </summary>
internal interface IVideoTranscoder
{
    /// <summary>Null si le fichier n'est pas une vidéo lisible.</summary>
    Task<VideoInfo?> ProbeAsync(string path, CancellationToken cancellationToken);

    /// <summary>Lève une exception en cas d'échec (le message est montré à l'auteur).</summary>
    Task<TranscodedVideo> TranscodeAsync(string inputPath, string workDirectory, CancellationToken cancellationToken);
}

/// <summary>Réveille le traitement des vidéos dès qu'un envoi arrive (sinon il vérifie toutes les 30 s).</summary>
internal sealed class VideoQueueSignal
{
    private readonly SemaphoreSlim _signal = new(0, 1);

    public void Notify()
    {
        if (_signal.CurrentCount == 0)
        {
            try { _signal.Release(); } catch (SemaphoreFullException) { }
        }
    }

    public Task<bool> WaitAsync(TimeSpan timeout, CancellationToken ct) => _signal.WaitAsync(timeout, ct);
}

/// <summary>Erreur métier renvoyée en Problem Details (code stable).</summary>
internal sealed class CommunityException(int status, string code, string message) : Exception(message)
{
    public int Status { get; } = status;
    public string Code { get; } = code;
}

/// <summary>
/// L'appelant, relu en base à chaque requête (rôle de plateforme, compte actif) : un changement de rôle
/// pendant une session ouverte s'applique immédiatement.
/// </summary>
internal sealed record CommunityCaller(Guid UserId, string Role, string FirstName, string LastName, string? Program, int? Level)
{
    public bool IsPlatformAdmin => Role == "Admin";
    public string DisplayName => PersonNames.Display(FirstName, LastName, Role);
}
