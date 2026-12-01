namespace Griffy.Domain.Assets;

public enum AssetKind
{
    ClubCrest = 0,
    ParticipantPhoto = 1,

    /// <summary>League logo: site icon, header and a small mark on every art.</summary>
    LeagueLogo = 2,
}

/// <summary>
/// An uploaded image after validation and re-encoding. The storage key is derived from the content hash,
/// never from the uploaded file name.
/// </summary>
public sealed class Asset
{
    private Asset()
    {
    }

    public Guid Id { get; private set; }

    public AssetKind Kind { get; private set; }

    public string StorageKey { get; private set; } = string.Empty;

    public string ContentType { get; private set; } = string.Empty;

    public string Sha256 { get; private set; } = string.Empty;

    public int Width { get; private set; }

    public int Height { get; private set; }

    public long ByteSize { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static Asset Create(AssetKind kind, string storageKey, string contentType, string sha256, int width, int height, long byteSize, DateTimeOffset createdAt) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            Kind = kind,
            StorageKey = storageKey,
            ContentType = contentType,
            Sha256 = sha256,
            Width = width,
            Height = height,
            ByteSize = byteSize,
            CreatedAt = createdAt,
        };
}
