using System.Collections.Concurrent;

namespace Griffy.Application.Publishing;

/// <summary>
/// What this process already sent to the public storage (one per API process). A publication only uploads files whose
/// content changed, so a typical save sends a handful of small files instead of every JSON and preview again.
/// Publications never overlap: <see cref="Gate"/> serializes them.
/// </summary>
public sealed class PublishedState
{
    private readonly ConcurrentDictionary<string, string> _sent = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, (string Content, string Sha)> _files = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, byte[]> _immutable = new(StringComparer.Ordinal);

    private readonly ConcurrentDictionary<string, long> _sizes = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, long> _uploadsByMonth = new(StringComparer.Ordinal);

    public SemaphoreSlim Gate { get; } = new(1, 1);

    /// <summary>E7: size of every public file of the last publication (for the free-tier and budget monitor).</summary>
    public void RecordSize(string key, long bytes) => _sizes[key] = bytes;

    public long PublishedBytes() => _sizes.Values.Sum();

    public (string? Key, long Bytes) LargestFile() =>
        _sizes.IsEmpty ? (null, 0) : _sizes.MaxBy(x => x.Value) is var largest ? (largest.Key, largest.Value) : (null, 0);

    /// <summary>E7: one more write to the public storage (counted per calendar month, UTC).</summary>
    public void CountUpload(DateTimeOffset now) => _uploadsByMonth.AddOrUpdate(now.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture), 1, (_, n) => n + 1);

    public long UploadsIn(DateTimeOffset now) => _uploadsByMonth.GetValueOrDefault(now.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture));

    public bool IsCurrent(string key, string hash) => _sent.TryGetValue(key, out var sent) && sent == hash;

    public void MarkSent(string key, string hash) => _sent[key] = hash;

    /// <summary>
    /// SHA-256 of the copy already published for this content (ignoring the generation time), or null when the
    /// content changed and the file must be uploaded again.
    /// </summary>
    public string? PublishedSha(string key, string contentHash) =>
        _files.TryGetValue(key, out var file) && file.Content == contentHash ? file.Sha : null;

    public void MarkPublished(string key, string contentHash, string sha) => _files[key] = (contentHash, sha);

    /// <summary>Forgets everything (e.g. after a failure), so the next publication uploads every file again.</summary>
    public void Reset()
    {
        _sent.Clear();
        _files.Clear();
    }

    /// <summary>Hash-named objects (logo, photos) never change: read them from storage once.</summary>
    public async Task<byte[]?> ImmutableAsync(IObjectStorage storage, string key, CancellationToken ct)
    {
        if (_immutable.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var bytes = await storage.GetAsync(key, ct);
        if (bytes is not null)
        {
            _immutable[key] = bytes;
        }

        return bytes;
    }
}
