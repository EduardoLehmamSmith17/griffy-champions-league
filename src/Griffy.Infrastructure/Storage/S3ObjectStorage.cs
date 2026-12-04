using Amazon.S3;
using Amazon.S3.Model;
using Griffy.Application.Publishing;

namespace Griffy.Infrastructure.Storage;

/// <summary>Production storage: Cloudflare R2 through the S3 API. Credentials come only from user-secrets or environment.</summary>
public sealed class S3ObjectStorage(IAmazonS3 client, string bucket) : IObjectStorage
{
    public async Task PutAsync(string key, ReadOnlyMemory<byte> content, string contentType, string cacheControl, CancellationToken cancellationToken)
    {
        ObjectKey.EnsureValid(key);
        using var stream = new MemoryStream(content.ToArray(), writable: false);
        var request = new PutObjectRequest
        {
            BucketName = bucket,
            Key = key,
            InputStream = stream,
            ContentType = contentType,
            DisablePayloadSigning = true,
        };
        request.Headers.CacheControl = cacheControl;
        await client.PutObjectAsync(request, cancellationToken);
    }

    public async Task<byte[]?> GetAsync(string key, CancellationToken cancellationToken)
    {
        ObjectKey.EnsureValid(key);
        try
        {
            using var response = await client.GetObjectAsync(bucket, key, cancellationToken);
            using var buffer = new MemoryStream();
            await response.ResponseStream.CopyToAsync(buffer, cancellationToken);
            return buffer.ToArray();
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task DeleteAsync(string key, CancellationToken cancellationToken)
    {
        ObjectKey.EnsureValid(key);
        await client.DeleteObjectAsync(bucket, key, cancellationToken); // R2 answers 204 for a missing key too
    }
}
