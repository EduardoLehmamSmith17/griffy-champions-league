namespace Griffy.Application.Publishing;

/// <summary>S3-compatible object storage used to publish public read models (local folder in development, R2 in production).</summary>
public interface IObjectStorage
{
    Task PutAsync(string key, ReadOnlyMemory<byte> content, string contentType, string cacheControl, CancellationToken cancellationToken);

    Task<byte[]?> GetAsync(string key, CancellationToken cancellationToken);
}
