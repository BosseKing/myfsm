namespace FsmHub.SharedKernel.Abstractions;

/// <summary>
/// Stockage de fichiers S3-compatible (MinIO en local, Cloudflare R2 en production).
/// Prévu pour les modules Ressources / Classroom ; pas encore utilisé.
/// </summary>
public interface IFileStorage
{
    Task UploadAsync(string key, Stream content, string contentType, CancellationToken cancellationToken = default);

    Task<Stream> OpenReadAsync(string key, CancellationToken cancellationToken = default);

    Task DeleteAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>URL signée temporaire pour un téléchargement direct par le navigateur.</summary>
    Task<string> GetPresignedDownloadUrlAsync(string key, TimeSpan validity);
}
