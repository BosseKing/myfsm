using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using FsmHub.Modules.Communities.Application;
using FsmHub.Modules.Communities.Domain;
using FsmHub.SharedKernel.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FsmHub.Modules.Communities.Infrastructure;

/// <summary>
/// Recompression des vidéos envoyées, une seule à la fois : H.264, 720p au plus, MP4 « faststart », vignette.
/// Une vidéo qui échoue passe en « Échec » et la file continue. Au démarrage, une vidéo restée « en cours »
/// (redémarrage du serveur) est relancée une fois, puis marquée en échec.
/// </summary>
internal sealed partial class VideoProcessingService(
    IServiceScopeFactory scopes,
    VideoQueueSignal signal,
    TimeProvider clock,
    ILogger<VideoProcessingService> logger) : BackgroundService
{
    private static readonly TimeSpan JobTimeout = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan StuckAfter = TimeSpan.FromMinutes(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await RecoverStuckAsync(stoppingToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogLoopFailed(ex);
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            bool processed;
            try
            {
                processed = await ProcessNextAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogLoopFailed(ex);
                processed = false;
            }

            if (!processed)
            {
                await signal.WaitAsync(TimeSpan.FromSeconds(30), stoppingToken);
            }
        }
    }

    internal async Task RecoverStuckAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CommunitiesDbContext>();
        var limit = clock.GetUtcNow() - StuckAfter;
        foreach (var m in await db.Media.Where(m => m.Kind == MediaKind.Video && m.VideoState == VideoState.EnCours
                     && (m.ProcessingStartedAt == null || m.ProcessingStartedAt < limit)).ToListAsync(ct))
        {
            if (m.Attempts < CommunityLimits.VideoMaxAttempts)
            {
                m.VideoState = VideoState.EnAttente;
            }
            else
            {
                await FailAsync(db, m, "Le traitement a été interrompu plusieurs fois.", ct);
            }
        }

        await db.SaveChangesAsync(ct);
    }

    /// <summary>Traite la plus ancienne vidéo en attente. Faux s'il n'y en a aucune.</summary>
    internal async Task<bool> ProcessNextAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CommunitiesDbContext>();
        var storage = scope.ServiceProvider.GetRequiredService<IFileStorage>();
        var transcoder = scope.ServiceProvider.GetRequiredService<IVideoTranscoder>();

        var media = await db.Media.Where(m => m.Kind == MediaKind.Video && m.VideoState == VideoState.EnAttente && !m.BlobDeleted)
            .OrderBy(m => m.CreatedAt).FirstOrDefaultAsync(ct);
        if (media is null)
        {
            return false;
        }

        media.VideoState = VideoState.EnCours;
        media.Attempts++;
        media.ProcessingStartedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);

        var work = Path.Combine(Path.GetTempPath(), "myfsm-video-" + media.Id.ToString("N"));
        Directory.CreateDirectory(work);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(JobTimeout);
        try
        {
            var input = Path.Combine(work, "input" + Path.GetExtension(media.RawKey));
            await using (var source = await storage.OpenReadAsync(media.RawKey!, timeout.Token))
            await using (var file = File.Create(input))
            {
                await source.CopyToAsync(file, timeout.Token);
            }

            var result = await transcoder.TranscodeAsync(input, work, timeout.Token);
            var videoKey = $"communities/videos/{media.Id:N}.mp4";
            var thumbKey = $"communities/videos/{media.Id:N}.jpg";
            await using (var video = File.OpenRead(result.VideoPath))
            {
                await storage.UploadAsync(videoKey, video, "video/mp4", timeout.Token);
            }

            await using (var thumb = File.OpenRead(result.ThumbnailPath))
            {
                await storage.UploadAsync(thumbKey, thumb, "image/jpeg", timeout.Token);
            }

            var size = new FileInfo(result.VideoPath).Length;
            var rawKey = media.RawKey!;
            media.StorageKey = videoKey;
            media.ThumbnailKey = thumbKey;
            media.ThumbnailBytes = new FileInfo(result.ThumbnailPath).Length;
            media.ContentType = "video/mp4";
            media.SizeBytes = size;
            media.Width = result.Width;
            media.Height = result.Height;
            media.DurationSeconds = (int)Math.Ceiling(result.DurationSeconds);
            media.VideoState = VideoState.Prete;
            media.Error = null;
            media.ProcessedAt = clock.GetUtcNow();
            media.RawKey = null;

            // Le quota compte la taille finale.
            var community = await db.Communities.FirstAsync(c => c.Id == media.CommunityId, ct);
            community.VideoUsedBytes += size;
            if (media.PostId is { } postId)
            {
                var post = await db.Posts.FirstAsync(p => p.Id == postId, ct);
                if (post.Status == PostStatus.EnTraitement) post.Status = PostStatus.Visible;
            }

            await db.SaveChangesAsync(ct);
            await ReleasePostAsync(db, media.Id, PostStatus.Visible, ct);
            await NotifyReleasedAsync(scope.ServiceProvider, db, media.Id, ct);
            await storage.DeleteAsync(rawKey, ct); // original supprimé après une recompression réussie
            LogReady(media.Id, media.RawSizeBytes, size);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            var message = ex is OperationCanceledException ? "Traitement trop long (plus de 15 minutes)." : ex.Message;
            await FailAsync(db, media, message, ct);
            await db.SaveChangesAsync(ct);
            await ReleasePostAsync(db, media.Id, PostStatus.Echec, ct);
            LogFailed(ex, media.Id);
        }
        finally
        {
            try { Directory.Delete(work, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        return true;
    }

    /// <summary>
    /// La publication a pu être créée pendant le traitement (la vidéo chargée ne la connaissait pas) : on relit le lien
    /// en base. La création d'une publication fait la vérification inverse.
    /// </summary>
    private static Task ReleasePostAsync(CommunitiesDbContext db, Guid mediaId, PostStatus status, CancellationToken ct) =>
        db.Posts.Where(p => p.Status == PostStatus.EnTraitement && db.Media.Any(m => m.Id == mediaId && m.PostId == p.Id))
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, status), ct);

    /// <summary>Publication avec vidéo enfin visible : notifications (abonnés, membres) et rappel d'événement.</summary>
    private async Task NotifyReleasedAsync(IServiceProvider services, CommunitiesDbContext db, Guid mediaId, CancellationToken ct)
    {
        var post = await db.Posts.AsNoTracking().FirstOrDefaultAsync(p => p.Status == PostStatus.Visible && db.Media.Any(m => m.Id == mediaId && m.PostId == p.Id), ct);
        if (post is null)
        {
            return;
        }

        var c = await db.Communities.AsNoTracking().FirstAsync(x => x.Id == post.CommunityId, ct);
        var notifications = services.GetRequiredService<FsmHub.Modules.Communities.Application.CommunityNotifications>();
        await notifications.NewPostAsync(c, post, ct);
        await notifications.ScheduleReminderAsync(c, post, clock.GetUtcNow(), ct);
    }

    private static async Task FailAsync(CommunitiesDbContext db, PostMedia media, string message, CancellationToken ct)
    {
        media.VideoState = VideoState.Echec;
        media.Error = message.Length <= 480 ? message : message[..480];
        if (media.PostId is { } postId)
        {
            var post = await db.Posts.FirstAsync(p => p.Id == postId, ct);
            if (post.Status == PostStatus.EnTraitement) post.Status = PostStatus.Echec;
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Vidéo {MediaId} prête ({Raw} → {Final} octets).")]
    private partial void LogReady(Guid mediaId, long raw, long final);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Vidéo {MediaId} : échec du traitement.")]
    private partial void LogFailed(Exception ex, Guid mediaId);

    [LoggerMessage(Level = LogLevel.Error, Message = "File de traitement des vidéos : erreur inattendue.")]
    private partial void LogLoopFailed(Exception ex);
}

/// <summary>
/// ffprobe / ffmpeg en ligne de commande. Un seul thread et priorité basse (nice 19 sous Linux) pour que l'API reste
/// réactive sur un serveur à 2 cœurs.
/// </summary>
internal sealed class FfmpegTranscoder : IVideoTranscoder
{
    public async Task<VideoInfo?> ProbeAsync(string path, CancellationToken cancellationToken)
    {
        var (code, output, _) = await RunAsync("ffprobe",
            ["-v", "error", "-select_streams", "v:0", "-show_entries", "stream=width,height:format=duration", "-of", "json", path], cancellationToken);
        if (code != 0) return null;
        try
        {
            using var json = JsonDocument.Parse(output);
            var stream = json.RootElement.GetProperty("streams").EnumerateArray().FirstOrDefault();
            if (stream.ValueKind != JsonValueKind.Object) return null;
            var duration = double.Parse(json.RootElement.GetProperty("format").GetProperty("duration").GetString()!, CultureInfo.InvariantCulture);
            return new VideoInfo(duration, stream.GetProperty("width").GetInt32(), stream.GetProperty("height").GetInt32());
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or FormatException or InvalidOperationException)
        {
            return null;
        }
    }

    public async Task<TranscodedVideo> TranscodeAsync(string inputPath, string workDirectory, CancellationToken cancellationToken)
    {
        var output = Path.Combine(workDirectory, "video.mp4");
        var thumb = Path.Combine(workDirectory, "thumb.jpg");
        var (code, _, error) = await RunAsync("ffmpeg",
        [
            "-hide_banner", "-loglevel", "error", "-y", "-threads", "1", "-filter_threads", "1", "-i", inputPath,
            "-vf", "scale='min(1280,iw)':'min(720,ih)':force_original_aspect_ratio=decrease:force_divisible_by=2",
            "-c:v", "libx264", "-preset", "veryfast", "-crf", "26", "-profile:v", "high", "-pix_fmt", "yuv420p",
            "-c:a", "aac", "-b:a", "128k", "-ac", "2", "-movflags", "+faststart", "-t", "125", output,
        ], cancellationToken);
        if (code != 0 || !File.Exists(output))
        {
            throw new InvalidOperationException("La vidéo n'a pas pu être recompressée : " + LastLine(error));
        }

        var (thumbCode, _, thumbError) = await RunAsync("ffmpeg",
            ["-hide_banner", "-loglevel", "error", "-y", "-threads", "1", "-ss", "1", "-i", output, "-frames:v", "1", "-vf", "scale=640:-2", "-q:v", "4", thumb],
            cancellationToken);
        if (thumbCode != 0 || !File.Exists(thumb))
        {
            // Vidéo très courte : première image.
            (thumbCode, _, thumbError) = await RunAsync("ffmpeg",
                ["-hide_banner", "-loglevel", "error", "-y", "-threads", "1", "-i", output, "-frames:v", "1", "-vf", "scale=640:-2", "-q:v", "4", thumb], cancellationToken);
            if (thumbCode != 0) throw new InvalidOperationException("Vignette impossible à générer : " + LastLine(thumbError));
        }

        var info = await ProbeAsync(output, cancellationToken) ?? throw new InvalidOperationException("Vidéo recompressée illisible.");
        return new TranscodedVideo(output, thumb, info.Width, info.Height, info.DurationSeconds);
    }

    private static async Task<(int Code, string Output, string Error)> RunAsync(string tool, IReadOnlyList<string> args, CancellationToken ct)
    {
        // Priorité basse : « nice -n 19 » sous Linux (image Docker), priorité « Idle » ailleurs.
        var useNice = OperatingSystem.IsLinux() && File.Exists("/usr/bin/nice");
        var start = new ProcessStartInfo(useNice ? "/usr/bin/nice" : tool)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        if (useNice)
        {
            start.ArgumentList.Add("-n");
            start.ArgumentList.Add("19");
            start.ArgumentList.Add(tool);
        }

        foreach (var a in args) start.ArgumentList.Add(a);
        using var process = Process.Start(start) ?? throw new InvalidOperationException($"{tool} introuvable.");
        if (!useNice)
        {
            try { process.PriorityClass = ProcessPriorityClass.Idle; } catch (Exception) { /* plateforme sans priorités */ }
        }

        var stdout = process.StandardOutput.ReadToEndAsync(ct);
        var stderr = process.StandardError.ReadToEndAsync(ct);
        try
        {
            await process.WaitForExitAsync(ct);
        }
        catch (OperationCanceledException)
        {
            try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
            throw;
        }

        return (process.ExitCode, await stdout, await stderr);
    }

    private static string LastLine(string text) =>
        text.Split('\n', StringSplitOptions.RemoveEmptyEntries).LastOrDefault()?.Trim() ?? "erreur inconnue";
}
