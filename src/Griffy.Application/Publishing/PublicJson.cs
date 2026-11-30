using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Unicode;

namespace Griffy.Application.Publishing;

public static class PublicJson
{
    public const string ContentType = "application/json; charset=utf-8";

    /// <summary>
    /// PROMPT 11: browsers and the Cloudflare edge keep published data for 60 s (then serve it stale for up to 2 min
    /// while revalidating). Traffic spikes hit the edge cache, not the bucket, and a new publication shows up in about
    /// a minute. Images use immutable keys (content hash) and stay cached for a year.
    /// </summary>
    public const string CacheControl = "public, max-age=60, stale-while-revalidate=120";

    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        WriteIndented = false,
        // Accented names stay readable; HTML-sensitive characters (<, >, &, ', ") are still escaped.
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
    };

    public static byte[] Serialize<T>(T value) => JsonSerializer.SerializeToUtf8Bytes(value, Options);
}
