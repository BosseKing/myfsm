using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using FsmHub.SharedKernel.Abstractions;
using Microsoft.Extensions.Options;

namespace FsmHub.Infrastructure.Storage;

/// <summary>Le client S3 est créé à la première utilisation : rien n'est contacté au démarrage.</summary>
internal sealed class S3FileStorage(IOptions<StorageOptions> options) : IFileStorage, IDisposable
{
    private readonly Lazy<AmazonS3Client> _client = new(() =>
    {
        var o = options.Value;
        return new AmazonS3Client(
            new BasicAWSCredentials(o.AccessKey, o.SecretKey),
            new AmazonS3Config
            {
                ServiceURL = o.ServiceUrl,
                ForcePathStyle = o.ForcePathStyle,
                AuthenticationRegion = o.Region,
                // R2 / MinIO ne gèrent pas toutes les sommes de contrôle ajoutées par défaut aux SDK récents.
                RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
                ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
            });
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

    public Task<string> GetPresignedDownloadUrlAsync(string key, TimeSpan validity) =>
        _client.Value.GetPreSignedURLAsync(new GetPreSignedUrlRequest
        {
            BucketName = Bucket,
            Key = key,
            Verb = HttpVerb.GET,
            Expires = DateTime.UtcNow.Add(validity),
        });

    public void Dispose()
    {
        if (_client.IsValueCreated)
        {
            _client.Value.Dispose();
        }
    }
}
