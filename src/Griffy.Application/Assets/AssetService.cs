using Griffy.Application.Common;
using Griffy.Application.Publishing;
using Griffy.Domain.Assets;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Assets;

/// <summary>Stores validated images. Keys are derived from the content hash, never from the uploaded file name.</summary>
public sealed class AssetService(IAppDbContext db, IImageProcessor images, IObjectStorage storage, TimeProvider clock)
{
    public async Task<Asset> UploadAsync(Stream content, AssetKind kind, CancellationToken cancellationToken)
    {
        var image = await images.ProcessAsync(content, kind, cancellationToken);
        var folder = kind switch
        {
            AssetKind.ClubCrest => "crests",
            AssetKind.LeagueLogo => "brand",
            _ => "participants",
        };
        var key = $"images/{folder}/{image.Sha256}.{image.Extension}";

        var existing = await db.Assets.FirstOrDefaultAsync(a => a.StorageKey == key, cancellationToken);
        if (existing is not null)
        {
            return existing;
        }

        await storage.PutAsync(key, image.Content, image.ContentType, "public, max-age=31536000, immutable", cancellationToken);
        var asset = Asset.Create(kind, key, image.ContentType, image.Sha256, image.Width, image.Height, image.Content.LongLength, clock.GetUtcNow());
        db.Assets.Add(asset);
        await db.SaveChangesAsync(cancellationToken);
        return asset;
    }
}
