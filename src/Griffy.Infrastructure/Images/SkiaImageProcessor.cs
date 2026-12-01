using System.Security.Cryptography;
using Griffy.Application.Assets;
using Griffy.Domain.Assets;
using Griffy.Domain.Common;
using SkiaSharp;

namespace Griffy.Infrastructure.Images;

/// <summary>
/// SkiaSharp (MIT) implementation of the D10 upload rules. The signature check runs before any decoder,
/// so only PNG, JPEG and WebP ever reach Skia; the image is decoded to raw pixels and re-encoded as WebP,
/// which drops every metadata block (EXIF/GPS, XMP, ICC) and any embedded content.
/// </summary>
public sealed class SkiaImageProcessor : IImageProcessor
{
    private const string Field = "file";

    public async Task<ProcessedImage> ProcessAsync(Stream input, AssetKind kind, CancellationToken cancellationToken)
    {
        var bytes = await ReadLimitedAsync(input, cancellationToken);

        if (!HasAllowedSignature(bytes))
        {
            throw new DomainValidationException(Field, "Formato não suportado. Envie PNG, JPEG ou WebP.");
        }

        using var data = SKData.CreateCopy(bytes);
        using var codec = SKCodec.Create(data)
            ?? throw new DomainValidationException(Field, "Arquivo de imagem inválido ou corrompido.");

        if (codec.EncodedFormat is not (SKEncodedImageFormat.Png or SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Webp))
        {
            throw new DomainValidationException(Field, "Formato não suportado. Envie PNG, JPEG ou WebP.");
        }

        // Header dimensions are checked before decoding pixels: protects against decompression bombs.
        var width = codec.Info.Width;
        var height = codec.Info.Height;
        if (width > ImageLimits.MaxInputDimension || height > ImageLimits.MaxInputDimension)
        {
            throw new DomainValidationException(Field, $"Imagem muito grande: máximo de {ImageLimits.MaxInputDimension}×{ImageLimits.MaxInputDimension} pixels.");
        }

        if (width < ImageLimits.MinInputDimension || height < ImageLimits.MinInputDimension)
        {
            throw new DomainValidationException(Field, $"Imagem muito pequena: mínimo de {ImageLimits.MinInputDimension}×{ImageLimits.MinInputDimension} pixels.");
        }

        var info = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var decoded = new SKBitmap(info);
        var result = codec.GetPixels(info, decoded.GetPixels());
        if (result != SKCodecResult.Success)
        {
            throw new DomainValidationException(Field, "Arquivo de imagem inválido ou corrompido.");
        }

        using var oriented = ApplyOrientation(decoded, codec.EncodedOrigin);
        using var resized = Resize(oriented ?? decoded);
        using var image = SKImage.FromBitmap(resized);
        var quality = kind is AssetKind.ClubCrest or AssetKind.LeagueLogo ? 100 : 85;
        using var encoded = image.Encode(SKEncodedImageFormat.Webp, quality)
            ?? throw new InvalidOperationException("WebP encoding failed.");

        var content = encoded.ToArray();
        var sha = Convert.ToHexStringLower(SHA256.HashData(content));
        return new ProcessedImage(content, "image/webp", "webp", resized.Width, resized.Height, sha);
    }

    public static bool HasAllowedSignature(ReadOnlySpan<byte> bytes)
    {
        ReadOnlySpan<byte> png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        ReadOnlySpan<byte> jpeg = [0xFF, 0xD8, 0xFF];
        if (bytes.StartsWith(png) || bytes.StartsWith(jpeg))
        {
            return true;
        }

        return bytes.Length >= 12
            && bytes[..4].SequenceEqual("RIFF"u8)
            && bytes.Slice(8, 4).SequenceEqual("WEBP"u8);
    }

    private static SKBitmap Resize(SKBitmap source)
    {
        var max = ImageLimits.MaxOutputDimension;
        var scale = Math.Min(1.0, Math.Min((double)max / source.Width, (double)max / source.Height));
        var width = Math.Max(1, (int)Math.Round(source.Width * scale));
        var height = Math.Max(1, (int)Math.Round(source.Height * scale));
        return source.Resize(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul), new SKSamplingOptions(SKCubicResampler.Mitchell))
            ?? throw new InvalidOperationException("Resize failed.");
    }

    /// <summary>Bakes the EXIF orientation into the pixels, since the metadata itself is discarded.</summary>
    private static SKBitmap? ApplyOrientation(SKBitmap source, SKEncodedOrigin origin)
    {
        if (origin is SKEncodedOrigin.TopLeft)
        {
            return null;
        }

        var swap = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var width = swap ? source.Height : source.Width;
        var height = swap ? source.Width : source.Height;
        var result = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(result);
        var matrix = OriginMatrix(origin, source.Width, source.Height);
        canvas.Concat(in matrix);
        using var image = SKImage.FromBitmap(source);
        canvas.DrawImage(image, 0, 0, new SKSamplingOptions(SKFilterMode.Linear));
        return result;
    }

    private static SKMatrix OriginMatrix(SKEncodedOrigin origin, int w, int h) => origin switch
    {
        SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, w, 0, 1, 0, 0, 0, 1),
        SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, w, 0, -1, h, 0, 0, 1),
        SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, h, 0, 0, 1),
        SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightTop => new SKMatrix(0, -1, h, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, h, -1, 0, w, 0, 0, 1),
        SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, w, 0, 0, 1),
        _ => SKMatrix.Identity,
    };

    private static async Task<byte[]> ReadLimitedAsync(Stream input, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await input.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > ImageLimits.MaxUploadBytes)
            {
                throw new DomainValidationException(Field, $"Arquivo muito grande: máximo de {ImageLimits.MaxUploadBytes / (1024 * 1024)} MB.");
            }

            buffer.Write(chunk, 0, read);
        }

        if (buffer.Length == 0)
        {
            throw new DomainValidationException(Field, "Arquivo vazio.");
        }

        return buffer.ToArray();
    }
}
