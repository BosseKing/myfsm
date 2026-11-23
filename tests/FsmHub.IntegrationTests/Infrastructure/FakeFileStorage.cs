using System.Collections.Concurrent;
using FsmHub.SharedKernel.Abstractions;

namespace FsmHub.IntegrationTests.Infrastructure;

/// <summary>Stockage S3 simulé en mémoire : les URL signées sont factices mais décrivent la demande.</summary>
public sealed class FakeFileStorage : IFileStorage
{
    public ConcurrentDictionary<string, byte[]> Objects { get; } = new();

    public async Task UploadAsync(string key, Stream content, string contentType, CancellationToken cancellationToken = default)
    {
        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancellationToken);
        Objects[key] = buffer.ToArray();
    }

    public Task<Stream> OpenReadAsync(string key, CancellationToken cancellationToken = default) =>
        Task.FromResult<Stream>(new MemoryStream(Objects[key]));

    public Task DeleteAsync(string key, CancellationToken cancellationToken = default)
    {
        Objects.TryRemove(key, out _);
        return Task.CompletedTask;
    }

    public Task<long?> SizeAsync(string key, CancellationToken cancellationToken = default) =>
        Task.FromResult(Objects.TryGetValue(key, out var bytes) ? (long?)bytes.LongLength : null);

    public Task<string> GetPresignedDownloadUrlAsync(string key, TimeSpan validity, string? downloadFileName = null, bool inline = false, string? contentType = null) =>
        Task.FromResult($"https://storage.test/{key}?expires={(int)validity.TotalSeconds}&{(inline ? "inline" : "attachment=" + Uri.EscapeDataString(downloadFileName ?? ""))}");
}
