using System.Text;
using FsmHub.Modules.Communities.Application;

namespace FsmHub.IntegrationTests.Infrastructure;

/// <summary>
/// Remplace ffprobe / ffmpeg dans les tests. Fichier « VIDEO:duration=30 » : vidéo de 30 s ; contenu sans « VIDEO » :
/// illisible ; « FAIL » : la recompression échoue. La vidéo « recompressée » fait la moitié de la taille d'origine.
/// </summary>
internal sealed class FakeVideoTranscoder : IVideoTranscoder
{
    public static byte[] Video(int seconds, bool fail = false, int padding = 1000) =>
        Encoding.ASCII.GetBytes($"VIDEO:duration={seconds}{(fail ? ":FAIL" : string.Empty)}:" + new string('x', padding));

    public async Task<VideoInfo?> ProbeAsync(string path, CancellationToken cancellationToken)
    {
        var text = await File.ReadAllTextAsync(path, cancellationToken);
        if (!text.StartsWith("VIDEO:duration=", StringComparison.Ordinal)) return null;
        var seconds = int.Parse(text["VIDEO:duration=".Length..].Split(':')[0]);
        return new VideoInfo(seconds, 1920, 1080);
    }

    public async Task<TranscodedVideo> TranscodeAsync(string inputPath, string workDirectory, CancellationToken cancellationToken)
    {
        var bytes = await File.ReadAllBytesAsync(inputPath, cancellationToken);
        if (Encoding.ASCII.GetString(bytes).Contains(":FAIL", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("La vidéo n'a pas pu être recompressée : flux vidéo corrompu.");
        }

        var output = Path.Combine(workDirectory, "video.mp4");
        var thumb = Path.Combine(workDirectory, "thumb.jpg");
        await File.WriteAllBytesAsync(output, bytes[..(bytes.Length / 2)], cancellationToken);
        await File.WriteAllBytesAsync(thumb, [0xFF, 0xD8, 0xFF, 0xD9], cancellationToken);
        var info = await ProbeAsync(inputPath, cancellationToken);
        return new TranscodedVideo(output, thumb, 1280, 720, info!.DurationSeconds);
    }
}
