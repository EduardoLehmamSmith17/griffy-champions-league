namespace Griffy.Application.Publishing;

/// <summary>Publishes the public manifest. The manifest is always written last so readers never see a half-published state.</summary>
public sealed class ManifestPublisher(IObjectStorage storage, TimeProvider timeProvider)
{
    public const string LeagueName = "Griffy Champions League";

    public async Task<PublicManifest> PublishAsync(CancellationToken cancellationToken)
    {
        var manifest = new PublicManifest(
            PublicManifest.CurrentSchemaVersion,
            timeProvider.GetUtcNow(),
            new PublicLeague(LeagueName),
            CurrentSeason: null,
            Files: new Dictionary<string, PublicFileRef>());

        await storage.PutAsync(
            PublicManifest.Key,
            PublicJson.Serialize(manifest),
            PublicJson.ContentType,
            cacheControl: "no-cache",
            cancellationToken);

        return manifest;
    }
}
