using FsmHub.Modules.Resources.Application;
using FsmHub.Modules.Resources.Domain;
using SkiaSharp;

namespace FsmHub.Modules.Resources.Infrastructure;

/// <summary>
/// Traitement des images avec SkiaSharp (licence MIT) : l'image est décodée, remise à l'endroit selon son
/// orientation EXIF, réduite (côté le plus long ≤ 2 400 px) puis réencodée — ce qui supprime toutes les
/// métadonnées (EXIF, position GPS). Les photos multiples deviennent un PDF, une page par photo.
/// </summary>
internal sealed class SkiaDocumentProcessor : IDocumentProcessor
{
    public ProcessedFile Prepare(byte[] content, FileKind kind)
    {
        if (!FileSniffer.IsImage(kind))
        {
            return new ProcessedFile(content, kind, kind == FileKind.Pdf ? CountPdfPages(content) : null);
        }

        using var bitmap = DecodeUpright(content);
        using var image = SKImage.FromBitmap(bitmap);
        // PNG (captures d'écran, schémas) : sans perte ; photos : JPEG.
        using var data = kind == FileKind.Png
            ? image.Encode(SKEncodedImageFormat.Png, 100)
            : image.Encode(SKEncodedImageFormat.Jpeg, ResourceLimits.JpegQuality);
        return new ProcessedFile(data.ToArray(), kind, 1);
    }

    public ProcessedFile PhotosToPdf(IReadOnlyList<byte[]> photos)
    {
        using var output = new MemoryStream();
        using (var document = SKDocument.CreatePdf(output, new SKDocumentPdfMetadata
        {
            // Pas de date ni d'auteur : le même lot de photos donne exactement le même PDF (empreinte stable).
            Creation = null,
            Modified = null,
            Producer = "myFsm",
            RasterDpi = 150,
            EncodingQuality = ResourceLimits.JpegQuality,
        }))
        {
            foreach (var photo in photos)
            {
                using var bitmap = DecodeUpright(photo);
                // Recompression JPEG avant insertion : pages légères, aucune métadonnée.
                using var jpeg = SKImage.FromBitmap(bitmap).Encode(SKEncodedImageFormat.Jpeg, ResourceLimits.JpegQuality);
                using var compressed = SKImage.FromEncodedData(jpeg);
                var canvas = document.BeginPage(bitmap.Width, bitmap.Height);
                canvas.DrawImage(compressed, 0, 0, SKSamplingOptions.Default);
                document.EndPage();
            }

            document.Close();
        }

        return new ProcessedFile(output.ToArray(), FileKind.Pdf, photos.Count);
    }

    /// <summary>Décode, applique l'orientation EXIF et réduit si besoin.</summary>
    private static SKBitmap DecodeUpright(byte[] content)
    {
        using var codec = SKCodec.Create(new MemoryStream(content))
            ?? throw new ResourceException(415, "unreadable_image", "Image illisible.");
        var info = new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var decoded = new SKBitmap(info);
        if (codec.GetPixels(info, decoded.GetPixels()) is not (SKCodecResult.Success or SKCodecResult.IncompleteInput))
        {
            throw new ResourceException(415, "unreadable_image", "Image illisible.");
        }

        using var upright = Orient(decoded, codec.EncodedOrigin);
        var scale = Math.Min(1.0, (double)ResourceLimits.ImageMaxSide / Math.Max(upright.Width, upright.Height));
        if (scale >= 1.0)
        {
            return upright.Copy();
        }

        var target = new SKImageInfo(Math.Max(1, (int)(upright.Width * scale)), Math.Max(1, (int)(upright.Height * scale)),
            SKColorType.Rgba8888, SKAlphaType.Premul);
        return upright.Resize(target, new SKSamplingOptions(SKCubicResampler.Mitchell));
    }

    private static SKBitmap Orient(SKBitmap source, SKEncodedOrigin origin)
    {
        var swap = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var result = new SKBitmap(swap ? source.Height : source.Width, swap ? source.Width : source.Height, source.ColorType, source.AlphaType);
        using var canvas = new SKCanvas(result);
        var (w, h) = (source.Width, source.Height);
        switch (origin)
        {
            case SKEncodedOrigin.TopRight: canvas.Scale(-1, 1, w / 2f, 0); break;
            case SKEncodedOrigin.BottomRight: canvas.RotateDegrees(180, w / 2f, h / 2f); break;
            case SKEncodedOrigin.BottomLeft: canvas.Scale(1, -1, 0, h / 2f); break;
            case SKEncodedOrigin.LeftTop: canvas.Translate(h, 0); canvas.RotateDegrees(90); canvas.Scale(1, -1, 0, h / 2f); break;
            case SKEncodedOrigin.RightTop: canvas.Translate(h, 0); canvas.RotateDegrees(90); break;
            case SKEncodedOrigin.RightBottom: canvas.Translate(h, 0); canvas.RotateDegrees(90); canvas.Scale(-1, -1, w / 2f, h / 2f); break;
            case SKEncodedOrigin.LeftBottom: canvas.Translate(0, w); canvas.RotateDegrees(270); break;
        }

        using var sourceImage = SKImage.FromBitmap(source);
        canvas.DrawImage(sourceImage, 0, 0, SKSamplingOptions.Default);
        return result;
    }

    /// <summary>Nombre de pages approximatif (objets /Type /Page), pour l'affichage seulement.</summary>
    private static int? CountPdfPages(byte[] content)
    {
        var text = System.Text.Encoding.Latin1.GetString(content);
        var count = System.Text.RegularExpressions.Regex.Matches(text, @"/Type\s*/Page(?!s)").Count;
        return count > 0 ? count : null;
    }
}
