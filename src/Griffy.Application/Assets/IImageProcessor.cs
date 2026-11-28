using Griffy.Domain.Assets;

namespace Griffy.Application.Assets;

/// <summary>
/// Validates and re-encodes uploaded images (D10): PNG/JPEG/WebP only, checked by signature, size and
/// dimension limits, decoded and re-encoded so embedded content and metadata (EXIF/GPS) are discarded.
/// Throws <see cref="Domain.Common.DomainValidationException"/> on any rejection.
/// </summary>
public interface IImageProcessor
{
    Task<ProcessedImage> ProcessAsync(Stream input, AssetKind kind, CancellationToken cancellationToken);
}

public sealed record ProcessedImage(byte[] Content, string ContentType, string Extension, int Width, int Height, string Sha256);

public static class ImageLimits
{
    public const long MaxUploadBytes = 5 * 1024 * 1024;
    public const int MaxInputDimension = 4096;
    public const int MinInputDimension = 16;
    public const int MaxOutputDimension = 512;
}
