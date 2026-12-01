using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Unicode;

namespace Griffy.Application.Publishing;

public static class PublicJson
{
    public const string ContentType = "application/json; charset=utf-8";

    /// <summary>
    /// Manifest: browsers always revalidate and the Cloudflare edge keeps it for 10 s, so an open page sees a new
    /// publication within seconds while traffic spikes still hit the edge, not the bucket.
    /// </summary>
    public const string ManifestCacheControl = "public, max-age=0, s-maxage=10, must-revalidate";

    /// <summary>
    /// Data files: the site requests them with their content hash (?v=), so every publication is a
    /// new address. The edge keeps each version for a day; unchanged files are never downloaded again.
    /// </summary>
    public const string CacheControl = "public, max-age=60, s-maxage=86400";

    /// <summary>Link preview images (fixed address, read by WhatsApp and others): refreshed within 5 minutes.</summary>
    public const string PreviewCacheControl = "public, max-age=300";

    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        WriteIndented = false,
        // Accented names stay readable; HTML-sensitive characters (<, >, &, ', ") are still escaped.
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
    };

    public static byte[] Serialize<T>(T value) => JsonSerializer.SerializeToUtf8Bytes(value, Options);
}
