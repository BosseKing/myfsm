using System.IO.Compression;

namespace FsmHub.SharedKernel.Files;

/// <summary>Type réel d'un fichier, lu dans ses octets (jamais d'après l'extension).</summary>
public enum FileKind
{
    Pdf,
    Jpeg,
    Png,
    Docx,
    Pptx,

    /// <summary>Archive ZIP : seulement pour les rendus de projets (Classroom), jamais décompressée ni exécutée.</summary>
    Zip,
}

/// <summary>Règles communes aux fichiers déposés (ressources, pièces jointes d'annonces).</summary>
public static class FileLimits
{
    public const long MaxFileBytes = 20 * 1024 * 1024;

    /// <summary>Anti-aspiration : URL d'aperçu / téléchargement par heure et par compte, tous modules confondus.</summary>
    public const int HourlyFileUrls = 100;

    public const int ImageMaxSide = 2400;
    public const int JpegQuality = 82;
    public static readonly TimeSpan UrlValidity = TimeSpan.FromMinutes(5);

    /// <summary>Fichier envoyé mais jamais publié : supprimé au bout de 24 h.</summary>
    public static readonly TimeSpan PendingFileLifetime = TimeSpan.FromHours(24);

    public const string AcceptedFormats = "PDF, JPG, PNG, DOCX, PPTX";
}

/// <summary>Détection du type réel d'un fichier d'après ses premiers octets (et son contenu pour DOCX / PPTX).</summary>
public static class FileSniffer
{
    private static ReadOnlySpan<byte> Pdf => "%PDF-"u8;
    private static ReadOnlySpan<byte> Jpeg => [0xFF, 0xD8, 0xFF];
    private static ReadOnlySpan<byte> Png => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static ReadOnlySpan<byte> Zip => [0x50, 0x4B, 0x03, 0x04];
    private static ReadOnlySpan<byte> EmptyZip => [0x50, 0x4B, 0x05, 0x06];

    /// <summary>Null si le format n'est pas autorisé (y compris DOCX / PPTX avec macros, ou faux fichier renommé).</summary>
    public static FileKind? Detect(byte[] content)
    {
        var head = content.AsSpan(0, Math.Min(content.Length, 16));
        if (head.StartsWith(Pdf)) return FileKind.Pdf;
        if (head.StartsWith(Jpeg)) return FileKind.Jpeg;
        if (head.StartsWith(Png)) return FileKind.Png;
        return head.StartsWith(Zip) ? DetectOfficeDocument(content) : null;
    }

    public static string ContentType(FileKind kind) => kind switch
    {
        FileKind.Pdf => "application/pdf",
        FileKind.Jpeg => "image/jpeg",
        FileKind.Png => "image/png",
        FileKind.Docx => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        FileKind.Zip => "application/zip",
        _ => "application/vnd.openxmlformats-officedocument.presentationml.presentation",
    };

    public static string Extension(FileKind kind) => kind switch
    {
        FileKind.Pdf => ".pdf",
        FileKind.Jpeg => ".jpg",
        FileKind.Png => ".png",
        FileKind.Docx => ".docx",
        FileKind.Zip => ".zip",
        _ => ".pptx",
    };

    /// <summary>
    /// Rendus de devoirs : formats habituels, plus le ZIP pour les projets. Un fichier nommé « .zip » qui commence par
    /// la signature ZIP est accepté tel quel, sans être ouvert (ni décompressé, ni inspecté) ; les autres suivent
    /// <see cref="Detect"/> (DOCX / PPTX vérifiés, macros refusées).
    /// </summary>
    public static FileKind? DetectSubmission(byte[] content, string fileName)
    {
        var head = content.AsSpan(0, Math.Min(content.Length, 16));
        if (fileName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) && (head.StartsWith(Zip) || head.StartsWith(EmptyZip)))
        {
            return FileKind.Zip;
        }

        return Detect(content);
    }

    public static bool IsImage(FileKind kind) => kind is FileKind.Jpeg or FileKind.Png;

    /// <summary>Aperçu dans le navigateur : PDF et images seulement.</summary>
    public static bool IsPreviewable(FileKind kind) => kind is FileKind.Pdf or FileKind.Jpeg or FileKind.Png;

    private static FileKind? DetectOfficeDocument(byte[] content)
    {
        try
        {
            using var zip = new ZipArchive(new MemoryStream(content, writable: false), ZipArchiveMode.Read);
            var types = zip.GetEntry("[Content_Types].xml");
            if (types is null)
            {
                return null;
            }

            using (var reader = new StreamReader(types.Open()))
            {
                // .docm / .pptm (macros) refusés : le type de contenu principal contient « macroEnabled ».
                if (reader.ReadToEnd().Contains("macroEnabled", StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }
            }

            if (zip.GetEntry("word/document.xml") is not null) return FileKind.Docx;
            if (zip.GetEntry("ppt/presentation.xml") is not null) return FileKind.Pptx;
            return null;
        }
        catch (InvalidDataException)
        {
            return null;
        }
    }
}

/// <summary>Image WebP produite pour l'affichage (photo de profil, bannière, image de publication).</summary>
public sealed record WebpImage(byte[] Content, int Width, int Height);

/// <summary>Fichier prêt à stocker : images compressées (sans EXIF), photos assemblées en PDF.</summary>
public sealed record ProcessedFile(byte[] Content, FileKind Kind, int? PageCount);

public interface IDocumentProcessor
{
    /// <summary>Images : orientation appliquée, côté le plus long ≤ 2 400 px, métadonnées supprimées. Autres : inchangés.</summary>
    ProcessedFile Prepare(byte[] content, FileKind kind);

    /// <summary>Une page par photo (dans l'ordre), après compression et suppression des EXIF.</summary>
    ProcessedFile PhotosToPdf(IReadOnlyList<byte[]> photos);

    /// <summary>
    /// WebP sans métadonnées, orientation appliquée. height null : côté le plus long ≤ width (proportions gardées,
    /// jamais agrandie) ; sinon recadrage centré au format width × height, à exactement cette taille.
    /// </summary>
    WebpImage ToWebp(byte[] content, int width, int? height = null);
}

/// <summary>Anti-aspiration : au plus 100 URL d'aperçu / téléchargement par heure et par compte.</summary>
public interface IFileUrlLimiter
{
    Task<bool> TryAcquireAsync(Guid userId);
}

/// <summary>Image impossible à décoder (fichier corrompu) : renvoyé en 415 unreadable_image.</summary>
public sealed class UnreadableFileException() : Exception("Image illisible.");
