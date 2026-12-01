using System.Security.Cryptography;
using Griffy.Application.Common;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Publishing;

/// <summary>
/// Regenerates every public read model from the database and publishes them. Data files are written first
/// and the manifest last, so readers never see a manifest pointing to files that do not exist yet.
/// </summary>
public sealed class ManifestPublisher(IObjectStorage storage, TimeProvider timeProvider, IAppDbContext? db = null, Griffy.Application.Arts.IArtRenderer? renderer = null)
{
    public const string LeagueName = "Griffy Champions League";

    public async Task<PublicManifest> PublishAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var files = new Dictionary<string, PublicFileRef>();
        Guid? currentSeason = null;
        var league = new PublicLeague(LeagueName, null);

        if (db is not null)
        {
            var settings = await db.LeagueSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Id == Domain.Honours.LeagueSettings.SingletonId, cancellationToken);
            league = new PublicLeague(settings?.LeagueName ?? LeagueName, settings?.Tagline,
                await Honours.HonoursService.LogoKeyAsync(db, settings?.LogoAssetId, cancellationToken), settings?.Instagram);

            var participants = await BuildParticipantsAsync(db, now, cancellationToken);
            files["participants"] = await PutJsonAsync(PublicParticipants.Key, participants, cancellationToken);

            var (seasons, current) = await PublicSeasonsBuilder.BuildAsync(db, now, cancellationToken);
            files["seasons"] = await PutJsonAsync(PublicSeasons.Key, seasons, cancellationToken);
            currentSeason = current;

            var transparency = await PublicTransparencyBuilder.BuildAsync(db, now, cancellationToken);
            files["transparency"] = await PutJsonAsync(PublicTransparency.Key, transparency, cancellationToken);

            var (matches, standings) = await PublicResultsBuilder.BuildAsync(db, now, cancellationToken);
            files["matches"] = await PutJsonAsync(PublicMatches.Key, matches, cancellationToken);
            files["standings"] = await PutJsonAsync(PublicStandings.Key, standings, cancellationToken);

            var stats = await PublicStatsBuilder.BuildAsync(db, now, cancellationToken);
            files["stats"] = await PutJsonAsync(PublicStats.Key, stats, cancellationToken);

            var dashboard = await PublicDashboardBuilder.BuildAsync(db, currentSeason, now, cancellationToken);
            files["dashboard"] = await PutJsonAsync(PublicDashboard.Key, dashboard, cancellationToken);

            var hallOfFame = await PublicHonoursBuilder.BuildHallOfFameAsync(db, now, cancellationToken);
            files["hallOfFame"] = await PutJsonAsync(PublicHallOfFame.Key, hallOfFame, cancellationToken);

            var rivalries = await PublicHonoursBuilder.BuildRivalriesAsync(db, now, cancellationToken);
            files["rivalries"] = await PutJsonAsync(PublicRivalries.Key, rivalries, cancellationToken);

            var regulations = await PublicRegulationsBuilder.BuildAsync(db, now, cancellationToken);
            files["regulations"] = await PutJsonAsync(PublicRegulations.Key, regulations, cancellationToken);

            // Link previews of the public pages (fixed keys, never cached for long).
            if (renderer is not null)
            {
                var names = participants.Participants.ToDictionary(p => p.Id, p => p.DisplayName);
                var brand = await Arts.ArtService.BrandAsync(db, storage, cancellationToken);
                foreach (var (key, card) in OpenGraphImages.Cards(league.Name, dashboard, seasons, names))
                {
                    await storage.PutAsync(key, renderer.Render(card, Griffy.Application.Arts.ArtFormat.OpenGraph, brand), "image/png", PublicJson.PreviewCacheControl, cancellationToken);
                }
            }
        }

        var manifest = new PublicManifest(
            PublicManifest.CurrentSchemaVersion,
            now,
            league,
            CurrentSeason: currentSeason?.ToString(),
            Files: files);

        await storage.PutAsync(PublicManifest.Key, PublicJson.Serialize(manifest), PublicJson.ContentType, PublicJson.ManifestCacheControl, cancellationToken);
        return manifest;
    }

    public static async Task<PublicParticipants> BuildParticipantsAsync(IAppDbContext db, DateTimeOffset now, CancellationToken ct)
    {
        var platforms = await db.Platforms.AsNoTracking().ToDictionaryAsync(p => p.Id, ct);
        var participants = await db.Participants.AsNoTracking().Where(p => !p.IsDemo).OrderBy(p => p.DisplayName).ToListAsync(ct);
        var people = await PeopleIndex.BuildAsync(db, includeDemo: false, ct);

        var list = participants.Select(p => new PublicParticipant(
            p.Id,
            p.DisplayName,
            people.GetValueOrDefault(p.Id)?.PhotoPath,
            p.PlatformIds.Where(platforms.ContainsKey)
                .Select(id => platforms[id])
                .OrderBy(pl => pl.Name, StringComparer.Ordinal)
                .Select(pl => new PublicPlatform(pl.Code, pl.Name)).ToList(),
            p.Identities.Where(i => i.PublicConsent)
                .Select(i => new PublicIdentity(i.Kind.ToString(), i.Value)).ToList(),
            people.GetValueOrDefault(p.Id)?.Club,
            p.ArchivedAt is not null)).ToList();

        return new PublicParticipants(PublicParticipants.CurrentSchemaVersion, now, list);
    }

    private async Task<PublicFileRef> PutJsonAsync<T>(string key, T value, CancellationToken ct)
    {
        var bytes = PublicJson.Serialize(value);
        await storage.PutAsync(key, bytes, PublicJson.ContentType, PublicJson.CacheControl, ct);
        return new PublicFileRef(key, Convert.ToHexStringLower(SHA256.HashData(bytes)));
    }
}
