using System.IO.Compression;

namespace FsmHub.Modules.Resources.Domain;

public static class ResourceLimits
{
    public const long MaxFileBytes = 20 * 1024 * 1024;
    public const int MaxPhotos = 20;
    public const int DailyDeposits = 20;

    /// <summary>Envois de fichiers par jour (un envoi peut être abandonné avant publication).</summary>
    public const int DailyFileUploads = 2 * DailyDeposits;

    public const int HourlyFileUrls = 100;
    public const int ReportsToHide = 3;
    public const int ImageMaxSide = 2400;
    public const int JpegQuality = 82;
    public static readonly TimeSpan UrlValidity = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan PendingFileLifetime = TimeSpan.FromHours(24);
}

public static class ResourceTypes
{
    /// <summary>Examen et Corrigé : année et session obligatoires.</summary>
    public static bool NeedsExamInfo(ResourceType type) => type is ResourceType.Examen or ResourceType.Corrige;
}

/// <summary>Détection du type réel d'un fichier d'après ses premiers octets (et son contenu pour DOCX / PPTX).</summary>
public static class FileSniffer
{
    private static ReadOnlySpan<byte> Pdf => "%PDF-"u8;
    private static ReadOnlySpan<byte> Jpeg => [0xFF, 0xD8, 0xFF];
    private static ReadOnlySpan<byte> Png => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static ReadOnlySpan<byte> Zip => [0x50, 0x4B, 0x03, 0x04];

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
        _ => "application/vnd.openxmlformats-officedocument.presentationml.presentation",
    };

    public static string Extension(FileKind kind) => kind switch
    {
        FileKind.Pdf => ".pdf",
        FileKind.Jpeg => ".jpg",
        FileKind.Png => ".png",
        FileKind.Docx => ".docx",
        _ => ".pptx",
    };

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

public static class DepositPolicy
{
    /// <summary>
    /// Enseignants : partout. Étudiants : leur filière, à leur niveau ou à un niveau inférieur
    /// (un L2 peut partager ses documents de L1).
    /// </summary>
    public static bool CanDeposit(bool isTeacher, string? userProgram, int? userLevel, string program, int level) =>
        isTeacher || (userProgram == program && userLevel is { } own && level >= 1 && level <= own);
}

public static class ModerationPolicy
{
    /// <summary>Admin : tout. Délégué vérifié : toute sa filière et tout son niveau.</summary>
    public static bool CanModerate(bool isAdmin, bool isDelegate, string? delegateProgram, int? delegateLevel, string program, int level) =>
        isAdmin || (isDelegate && delegateProgram == program && delegateLevel == level);
}

public static class UploaderNames
{
    public const string Anonymous = "Anonyme";

    /// <summary>« Yasmine B. » pour un étudiant, nom complet pour un enseignant.</summary>
    public static string Display(string firstName, string lastName, bool teacher) =>
        teacher ? $"{firstName} {lastName}".Trim()
            : string.IsNullOrWhiteSpace(lastName) ? firstName : $"{firstName} {char.ToUpperInvariant(lastName.Trim()[0])}.";
}
