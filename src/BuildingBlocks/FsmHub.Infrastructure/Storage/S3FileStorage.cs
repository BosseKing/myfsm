using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using FsmHub.SharedKernel.Abstractions;
using Microsoft.Extensions.Options;

namespace FsmHub.Infrastructure.Storage;

/// <summary>Le client S3 est créé à la première utilisation : rien n'est contacté au démarrage.</summary>
internal sealed class S3FileStorage(IOptions<StorageOptions> options) : IFileStorage, IDisposable
{
    private readonly Lazy<AmazonS3Client> _client = new(() => Create(options.Value, options.Value.ServiceUrl));

    /// <summary>Client servant uniquement à signer : l'URL doit pointer vers l'adresse joignable par le navigateur.</summary>
    private readonly Lazy<AmazonS3Client> _signer = new(() =>
        Create(options.Value, string.IsNullOrWhiteSpace(options.Value.PublicUrl) ? options.Value.ServiceUrl : options.Value.PublicUrl));

    private static AmazonS3Client Create(StorageOptions o, string serviceUrl) =>
        new(
            new BasicAWSCredentials(o.AccessKey, o.SecretKey),
            new AmazonS3Config
            {
                ServiceURL = serviceUrl,
                ForcePathStyle = o.ForcePathStyle,
                AuthenticationRegion = o.Region,
                // R2 / MinIO ne gèrent pas toutes les sommes de contrôle ajoutées par défaut aux SDK récents.
                RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
                ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
            });

    private string Bucket => options.Value.Bucket;

    public async Task UploadAsync(string key, Stream content, string contentType, CancellationToken cancellationToken = default) =>
        await _client.Value.PutObjectAsync(
            new PutObjectRequest { BucketName = Bucket, Key = key, InputStream = content, ContentType = contentType },
            cancellationToken);

    public async Task<Stream> OpenReadAsync(string key, CancellationToken cancellationToken = default)
    {
        var response = await _client.Value.GetObjectAsync(Bucket, key, cancellationToken);
        return response.ResponseStream;
    }

    public async Task DeleteAsync(string key, CancellationToken cancellationToken = default) =>
        await _client.Value.DeleteObjectAsync(Bucket, key, cancellationToken);

    public async Task<long?> SizeAsync(string key, CancellationToken cancellationToken = default)
    {
        try
        {
            return (await _client.Value.GetObjectMetadataAsync(Bucket, key, cancellationToken)).ContentLength;
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public Task<string> GetPresignedDownloadUrlAsync(string key, TimeSpan validity, string? downloadFileName = null, bool inline = false, string? contentType = null)
    {
        var request = new GetPreSignedUrlRequest
        {
            BucketName = Bucket,
            Key = key,
            Verb = HttpVerb.GET,
            Expires = DateTime.UtcNow.Add(validity),
            Protocol = (string.IsNullOrWhiteSpace(options.Value.PublicUrl) ? options.Value.ServiceUrl : options.Value.PublicUrl)
                .StartsWith("https", StringComparison.OrdinalIgnoreCase) ? Protocol.HTTPS : Protocol.HTTP,
        };
        if (contentType is not null)
        {
            request.ResponseHeaderOverrides.ContentType = contentType;
        }

        if (downloadFileName is not null)
        {
            // Nom ASCII + forme RFC 5987 pour les accents.
            var ascii = new string(downloadFileName.Select(c => c is >= ' ' and <= '~' && c != '"' ? c : '_').ToArray());
            request.ResponseHeaderOverrides.ContentDisposition =
                $"attachment; filename=\"{ascii}\"; filename*=UTF-8''{Uri.EscapeDataString(downloadFileName)}";
        }
        else if (inline)
        {
            request.ResponseHeaderOverrides.ContentDisposition = "inline";
        }

        return _signer.Value.GetPreSignedURLAsync(request);
    }

    public void Dispose()
    {
        if (_client.IsValueCreated)
        {
            _client.Value.Dispose();
        }

        if (_signer.IsValueCreated)
        {
            _signer.Value.Dispose();
        }
    }
}
