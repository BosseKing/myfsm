namespace FsmHub.Infrastructure.Storage;

public sealed class StorageOptions
{
    public const string Section = "Storage";

    /// <summary>Ex : http://minio:9000 en local, https://&lt;account&gt;.r2.cloudflarestorage.com en prod.</summary>
    public string ServiceUrl { get; set; } = string.Empty;
    public string AccessKey { get; set; } = string.Empty;
    public string SecretKey { get; set; } = string.Empty;
    public string Bucket { get; set; } = "fsmhub";

    /// <summary>"auto" pour R2, "us-east-1" pour MinIO.</summary>
    public string Region { get; set; } = "us-east-1";

    /// <summary>
    /// Adresse du stockage vue par le NAVIGATEUR, pour signer les URL de téléchargement (ex : http://localhost:9000
    /// en local, alors que l'API parle à http://s3:9000). Vide : même adresse que ServiceUrl.
    /// </summary>
    public string? PublicUrl { get; set; }

    /// <summary>true pour MinIO (http://host/bucket/key).</summary>
    public bool ForcePathStyle { get; set; } = true;
}
