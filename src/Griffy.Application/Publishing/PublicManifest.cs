namespace Griffy.Application.Publishing;

/// <summary>
/// Root document of the public site. Contract defined in packages/contracts (manifest schema);
/// any change here must update the schema and the shared fixture.
/// </summary>
public sealed record PublicManifest(
    int SchemaVersion,
    DateTimeOffset GeneratedAt,
    PublicLeague League,
    string? CurrentSeason,
    IReadOnlyDictionary<string, PublicFileRef> Files,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    PublicWrite? PublicWrite = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyDictionary<string, bool>? Features = null)
{
    public const int CurrentSchemaVersion = 1;
    public const string Key = "manifest.json";
}

/// <summary>Brand from the organizer settings (PROMPT 09). Tagline is optional.</summary>
/// <param name="ContactEmail">E8 (LGPD): public e-mail for data requests, shown on the privacy page.</param>
public sealed record PublicLeague(string Name, string? Tagline, string? LogoPath = null, string? Instagram = null, string? ContactEmail = null);

public sealed record PublicFileRef(string Path, string Sha256);

/// <summary>
/// MVP 2 (ADR-007): where the invite pages send submissions and the Turnstile site key. Both are public values
/// (Publishing:InboxUrl, Publishing:TurnstileSiteKey); left out of the manifest until both are configured. The Worker
/// address is https, or http on loopback for the local test mode.
/// </summary>
public sealed record PublicWrite(string InboxUrl, string TurnstileSiteKey)
{
    public static PublicWrite? From(string? inboxUrl, string? siteKey) =>
        Uri.TryCreate(inboxUrl, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback))
            && !string.IsNullOrWhiteSpace(siteKey) && siteKey.Length is >= 10 and <= 100 && siteKey.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-')
            ? new PublicWrite(uri.GetLeftPart(UriPartial.Authority), siteKey)
            : null;
}

