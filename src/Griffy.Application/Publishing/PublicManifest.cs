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
    IReadOnlyDictionary<string, PublicFileRef> Files)
{
    public const int CurrentSchemaVersion = 1;
    public const string Key = "manifest.json";
}

/// <summary>Brand from the organizer settings (PROMPT 09). Tagline is optional.</summary>
public sealed record PublicLeague(string Name, string? Tagline, string? LogoPath = null, string? Instagram = null);

public sealed record PublicFileRef(string Path, string Sha256);
