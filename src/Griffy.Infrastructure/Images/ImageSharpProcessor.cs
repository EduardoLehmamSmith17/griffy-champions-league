using System.Security.Cryptography;
using Griffy.Application.Assets;
using Griffy.Domain.Assets;
using Griffy.Domain.Common;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.Processing;

namespace Griffy.Infrastructure.Images;

public sealed class ImageSharpProcessor : IImageProcessor
{
    private const string Field = "file";

    // Only the three allowed decoders are registered: nothing else (SVG, GIF, BMP, TIFF…) can ever be parsed.
    private static readonly Configuration AllowedFormats = new(
        new PngConfigurationModule(),
        new JpegConfigurationModule(),
        new WebpConfigurationModule());

    private static readonly DecoderOptions Decoder = new() { Configuration = AllowedFormats, MaxFrames = 1 };

    public async Task<ProcessedImage> ProcessAsync(Stream input, AssetKind kind, CancellationToken cancellationToken)
    {
        var bytes = await ReadLimitedAsync(input, cancellationToken);

        if (!HasAllowedSignature(bytes))
        {
            throw new DomainValidationException(Field, "Formato não suportado. Envie PNG, JPEG ou WebP.");
        }

        ImageInfo info;
        try
        {
            info = await Image.IdentifyAsync(Decoder, new MemoryStream(bytes, writable: false), cancellationToken);
        }
        catch (Exception ex) when (ex is ImageFormatException or UnknownImageFormatException or InvalidImageContentException)
        {
            throw new DomainValidationException(Field, "Arquivo de imagem inválido ou corrompido.");
        }

        // Checked before decoding pixels: protects against decompression bombs.
        if (info.Width > ImageLimits.MaxInputDimension || info.Height > ImageLimits.MaxInputDimension)
        {
            throw new DomainValidationException(Field, $"Imagem muito grande: máximo de {ImageLimits.MaxInputDimension}×{ImageLimits.MaxInputDimension} pixels.");
        }

        if (info.Width < ImageLimits.MinInputDimension || info.Height < ImageLimits.MinInputDimension)
        {
            throw new DomainValidationException(Field, $"Imagem muito pequena: mínimo de {ImageLimits.MinInputDimension}×{ImageLimits.MinInputDimension} pixels.");
        }

        Image image;
        try
        {
            image = await Image.LoadAsync(Decoder, new MemoryStream(bytes, writable: false), cancellationToken);
        }
        catch (Exception ex) when (ex is ImageFormatException or UnknownImageFormatException or InvalidImageContentException)
        {
            throw new DomainValidationException(Field, "Arquivo de imagem inválido ou corrompido.");
        }

        using (image)
        {
            image.Mutate(context => context.AutoOrient().Resize(new ResizeOptions
            {
                Mode = ResizeMode.Max,
                Size = new Size(ImageLimits.MaxOutputDimension, ImageLimits.MaxOutputDimension),
            }));

            // Drop every metadata block (EXIF/GPS, ICC, XMP, IPTC).
            image.Metadata.ExifProfile = null;
            image.Metadata.IccProfile = null;
            image.Metadata.XmpProfile = null;
            image.Metadata.IptcProfile = null;
            image.Metadata.CicpProfile = null;

            using var output = new MemoryStream();
            var encoder = new WebpEncoder
            {
                FileFormat = kind == AssetKind.ClubCrest ? WebpFileFormatType.Lossless : WebpFileFormatType.Lossy,
                Quality = 85,
                SkipMetadata = true,
            };
            await image.SaveAsync(output, encoder, cancellationToken);
            var content = output.ToArray();
            var sha = Convert.ToHexStringLower(SHA256.HashData(content));
            return new ProcessedImage(content, "image/webp", "webp", image.Width, image.Height, sha);
        }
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
