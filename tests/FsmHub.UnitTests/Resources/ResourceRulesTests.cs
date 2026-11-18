using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using FsmHub.Modules.Resources.Domain;
using FsmHub.Modules.Resources.Infrastructure;
using SkiaSharp;

namespace FsmHub.UnitTests.Resources;

public sealed class ResourceRulesTests
{
    // ---------- Vrai type du fichier ----------

    [Fact]
    public void Real_file_types_are_detected_from_their_bytes()
    {
        Assert.Equal(FileKind.Pdf, FileSniffer.Detect(Encoding.ASCII.GetBytes("%PDF-1.7\n...")));
        Assert.Equal(FileKind.Jpeg, FileSniffer.Detect(Photo(40, 30, SKEncodedImageFormat.Jpeg)));
        Assert.Equal(FileKind.Png, FileSniffer.Detect(Photo(40, 30, SKEncodedImageFormat.Png)));
        Assert.Equal(FileKind.Docx, FileSniffer.Detect(Office("word/document.xml", macros: false)));
        Assert.Equal(FileKind.Pptx, FileSniffer.Detect(Office("ppt/presentation.xml", macros: false)));
    }

    [Theory]
    [InlineData("Bonjour, je ne suis pas un PDF")]     // texte renommé en .pdf
    [InlineData("MZ\u0090\u0000 exécutable")]           // exécutable Windows
    [InlineData("")]
    public void Renamed_or_unknown_files_are_rejected(string content) =>
        Assert.Null(FileSniffer.Detect(Encoding.Latin1.GetBytes(content)));

    [Fact]
    public void Office_documents_with_macros_and_plain_zips_are_rejected()
    {
        Assert.Null(FileSniffer.Detect(Office("word/document.xml", macros: true)));   // .docm
        Assert.Null(FileSniffer.Detect(Office("autre/fichier.xml", macros: false)));   // zip quelconque
    }

    // ---------- Droits ----------

    [Theory]
    [InlineData(false, "LSI", 2, "LSI", 2, true)]   // son niveau
    [InlineData(false, "LSI", 2, "LSI", 1, true)]   // niveau inférieur
    [InlineData(false, "LSI", 1, "LSI", 2, false)]  // niveau supérieur
    [InlineData(false, "LSI", 2, "LGLSI", 2, false)] // autre filière
    [InlineData(false, null, null, "LSI", 1, false)] // sans classe
    [InlineData(true, null, null, "MPSD", 1, true)]  // enseignant : partout
    public void Deposit_rules(bool teacher, string? userProgram, int? userLevel, string program, int level, bool allowed) =>
        Assert.Equal(allowed, DepositPolicy.CanDeposit(teacher, userProgram, userLevel, program, level));

    [Theory]
    [InlineData(true, false, null, null, "LSI", 1, true)]     // admin : tout
    [InlineData(false, true, "LSI", 1, "LSI", 1, true)]       // délégué : sa filière et son niveau (toutes les classes)
    [InlineData(false, true, "LSI", 1, "LSI", 2, false)]
    [InlineData(false, true, "LSI", 1, "LGLSI", 1, false)]
    [InlineData(false, false, "LSI", 1, "LSI", 1, false)]     // étudiant
    public void Moderation_rules(bool admin, bool @delegate, string? program, int? level, string resProgram, int resLevel, bool allowed) =>
        Assert.Equal(allowed, ModerationPolicy.CanModerate(admin, @delegate, program, level, resProgram, resLevel));

    [Fact]
    public void Uploader_names()
    {
        Assert.Equal("Yasmine B.", UploaderNames.Display("Yasmine", "Ben Salah", teacher: false));
        Assert.Equal("Nabil Jaziri", UploaderNames.Display("Nabil", "Jaziri", teacher: true));
        Assert.Equal("Anonyme", UploaderNames.Anonymous);
    }

    // ---------- Photos → PDF ----------

    [Fact]
    public void Several_photos_become_one_pdf_with_one_page_each_and_a_stable_fingerprint()
    {
        var processor = new SkiaDocumentProcessor();
        var photos = new[] { Photo(1200, 1600, SKEncodedImageFormat.Jpeg, SKColors.White), Photo(1600, 1200, SKEncodedImageFormat.Jpeg, SKColors.LightGray), Photo(800, 800, SKEncodedImageFormat.Png, SKColors.Beige) };

        var pdf = processor.PhotosToPdf(photos);
        var again = processor.PhotosToPdf(photos);
        var reordered = processor.PhotosToPdf([photos[1], photos[0], photos[2]]);

        Assert.Equal(FileKind.Pdf, pdf.Kind);
        Assert.Equal(FileKind.Pdf, FileSniffer.Detect(pdf.Content));
        Assert.Equal(3, pdf.PageCount);
        Assert.Equal(3, Regex.Matches(Encoding.Latin1.GetString(pdf.Content), @"/Type\s*/Page(?!s)").Count);
        // Même lot de photos → même PDF → même empreinte (anti-doublon) ; autre ordre → autre document.
        Assert.Equal(Sha(pdf.Content), Sha(again.Content));
        Assert.NotEqual(Sha(pdf.Content), Sha(reordered.Content));
    }

    [Fact]
    public void Images_are_resized_and_stripped_of_exif_metadata()
    {
        var withExif = AddExif(Photo(4000, 3000, SKEncodedImageFormat.Jpeg), "GPS 36.76N 10.83E");
        Assert.Contains("GPS 36.76N", Encoding.Latin1.GetString(withExif));

        var result = new SkiaDocumentProcessor().Prepare(withExif, FileKind.Jpeg);

        var text = Encoding.Latin1.GetString(result.Content);
        Assert.DoesNotContain("Exif", text);
        Assert.DoesNotContain("GPS 36.76N", text);
        using var bitmap = SKBitmap.Decode(result.Content);
        Assert.Equal(ResourceLimits.ImageMaxSide, Math.Max(bitmap.Width, bitmap.Height));
    }

    [Fact]
    public void Pdf_photos_are_also_stripped_of_exif()
    {
        var withExif = AddExif(Photo(600, 800, SKEncodedImageFormat.Jpeg), "Phone XYZ secret");
        var pdf = new SkiaDocumentProcessor().PhotosToPdf([withExif]);
        Assert.DoesNotContain("Phone XYZ secret", Encoding.Latin1.GetString(pdf.Content));
    }

    // ---------- Recherche ----------

    [Theory]
    [InlineData("Algèbre TD", "algebre:* & td:*")]
    [InlineData("  examen 2025 ", "examen:* & 2025:*")]
    [InlineData("C++ ; DROP TABLE", "c:* & drop:* & table:*")]
    [InlineData("!!!", null)]
    [InlineData(null, null)]
    public void Search_terms_become_safe_prefix_queries(string? text, string? expected) =>
        Assert.Equal(expected, ResourceSearch.ToPrefixQuery(text));

    // ---------- Utilitaires ----------

    internal static byte[] Photo(int width, int height, SKEncodedImageFormat format, SKColor? color = null)
    {
        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(color ?? SKColors.SteelBlue);
            using var paint = new SKPaint { Color = SKColors.Black };
            canvas.DrawRect(width / 4f, height / 4f, width / 2f, height / 10f, paint); // une « ligne de texte »
        }

        using var image = SKImage.FromBitmap(bitmap);
        return image.Encode(format, 90).ToArray();
    }

    /// <summary>Insère un segment APP1 « Exif » (métadonnées) juste après le début du JPEG.</summary>
    private static byte[] AddExif(byte[] jpeg, string secret)
    {
        var payload = Encoding.ASCII.GetBytes("Exif\0\0" + secret);
        var length = payload.Length + 2;
        var segment = new byte[] { 0xFF, 0xE1, (byte)(length >> 8), (byte)(length & 0xFF) }.Concat(payload);
        return jpeg.Take(2).Concat(segment).Concat(jpeg.Skip(2)).ToArray();
    }

    private static byte[] Office(string mainEntry, bool macros)
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            var types = zip.CreateEntry("[Content_Types].xml");
            using (var writer = new StreamWriter(types.Open()))
            {
                writer.Write(macros
                    ? "<Types><Override ContentType=\"application/vnd.ms-word.document.macroEnabled.main+xml\"/></Types>"
                    : "<Types><Override ContentType=\"application/vnd.openxmlformats-officedocument.main+xml\"/></Types>");
            }

            using var main = new StreamWriter(zip.CreateEntry(mainEntry).Open());
            main.Write("<document/>");
        }

        return buffer.ToArray();
    }

    private static string Sha(byte[] content) => Convert.ToHexString(SHA256.HashData(content));
}
