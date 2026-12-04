using Griffy.Application.Publishing;

namespace Griffy.Infrastructure.Storage;

/// <summary>Development storage: writes public objects to a local folder that the public app serves at /data.</summary>
public sealed class LocalFolderObjectStorage : IObjectStorage
{
    private readonly string _root;

    public LocalFolderObjectStorage(string rootPath)
    {
        _root = Path.GetFullPath(rootPath);
        Directory.CreateDirectory(_root);
    }

    public async Task PutAsync(string key, ReadOnlyMemory<byte> content, string contentType, string cacheControl, CancellationToken cancellationToken)
    {
        var path = ResolvePath(key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        await File.WriteAllBytesAsync(temp, content.ToArray(), cancellationToken);
        File.Move(temp, path, overwrite: true);
    }

    public async Task<byte[]?> GetAsync(string key, CancellationToken cancellationToken)
    {
        var path = ResolvePath(key);
        return File.Exists(path) ? await File.ReadAllBytesAsync(path, cancellationToken) : null;
    }

    public Task DeleteAsync(string key, CancellationToken cancellationToken)
    {
        File.Delete(ResolvePath(key)); // no error when it does not exist
        return Task.CompletedTask;
    }

    private string ResolvePath(string key)
    {
        ObjectKey.EnsureValid(key);
        var full = Path.GetFullPath(Path.Combine(_root, key));
        // Defense in depth: even a valid key must stay inside the root.
        return full.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            ? full
            : throw new ArgumentException("Invalid object key.", nameof(key));
    }
}
