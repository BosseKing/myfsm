namespace FsmHub.SharedKernel.Abstractions;

/// <summary>
/// Stockage de fichiers S3-compatible (MinIO en local, Cloudflare R2 en production).
/// </summary>
public interface IFileStorage
{
    Task UploadAsync(string key, Stream content, string contentType, CancellationToken cancellationToken = default);

    Task<Stream> OpenReadAsync(string key, CancellationToken cancellationToken = default);

    Task DeleteAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>Taille de l'objet stocké (octets), null s'il n'existe pas : rattrapage du décompte de l'espace utilisé.</summary>
    Task<long?> SizeAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>
    /// URL signée temporaire, lisible directement par le navigateur (jamais d'URL publique permanente).
    /// downloadFileName : propose ce nom à l'enregistrement (Content-Disposition: attachment) ;
    /// inline : affichage dans le navigateur (aperçu PDF / image).
    /// </summary>
    Task<string> GetPresignedDownloadUrlAsync(string key, TimeSpan validity, string? downloadFileName = null, bool inline = false, string? contentType = null);
}
