using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Griffy.Application.Common;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Publishing;

/// <summary>
/// Regenerates every public read model from the database and publishes them. Only files whose content changed are
/// uploaded, in parallel; the manifest is written last, so readers never see a manifest pointing to files that do
/// not exist yet. Link previews are rendered again only when what they show changed.
/// </summary>
public sealed class ManifestPublisher(
    IObjectStorage storage,
    TimeProvider timeProvider,
    IAppDbContext? db = null,
    Griffy.Application.Arts.IArtRenderer? renderer = null,
    PublishedState? state = null,
    PublicWrite? publicWrite = null,
    FeatureFlags? features = null)
{
    public const string LeagueName = "Griffy Champions League";

    /// <summary>Uploads at the same time (R2 answers each upload in about half a second from Brazil).</summary>
    private const int ParallelUploads = 8;

    private readonly PublishedState _state = state ?? new PublishedState();

    public async Task<PublicManifest> PublishAsync(CancellationToken cancellationToken)
    {
        await _state.Gate.WaitAsync(cancellationToken);
        try
        {
            return await PublishCoreAsync(cancellationToken);
        }
        catch
        {
            _state.Reset(); // unknown storage state: next publication sends everything again
            throw;
        }
        finally
        {
            _state.Gate.Release();
        }
    }

    private async Task<PublicManifest> PublishCoreAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var files = new Dictionary<string, PublicFileRef>();
        var uploads = new List<Upload>();
        Guid? currentSeason = null;
        var league = new PublicLeague(LeagueName, null);

        if (db is not null)
        {
            var settings = await db.LeagueSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Id == Domain.Honours.LeagueSettings.SingletonId, cancellationToken);
            var logoKey = await Honours.HonoursService.LogoKeyAsync(db, settings?.LogoAssetId, cancellationToken);
            league = new PublicLeague(settings?.LeagueName ?? LeagueName, settings?.Tagline, logoKey, settings?.Instagram, settings?.ContactEmail);

            var participants = await BuildParticipantsAsync(db, now, cancellationToken);
            files["participants"] = Json(uploads, PublicParticipants.Key, participants);

            // D14: teams.json only exists once a Clubs championship is published (MVP 1 data keeps the same files).
            var teams = await PublicTeamsBuilder.BuildAsync(db, now, cancellationToken);
            if (teams.Teams.Count > 0)
            {
                files["teams"] = Json(uploads, PublicTeams.Key, teams);
            }

            var (seasons, current) = await PublicSeasonsBuilder.BuildAsync(db, now, cancellationToken);
            files["seasons"] = Json(uploads, PublicSeasons.Key, seasons);
            currentSeason = current;

            // D20 (ADR-010): events.json only exists with the events flag on; the site then shows the events hub.
            if (features?.IsEnabled(FeatureFlags.Events) == true)
            {
                files["events"] = Json(uploads, PublicEvents.Key, await PublicEventsBuilder.BuildAsync(db, now, cancellationToken));
            }

            files["transparency"] = Json(uploads, PublicTransparency.Key, await PublicTransparencyBuilder.BuildAsync(db, now, cancellationToken));

            var (matches, standings) = await PublicResultsBuilder.BuildAsync(db, now, cancellationToken);
            files["matches"] = Json(uploads, PublicMatches.Key, matches);
            files["standings"] = Json(uploads, PublicStandings.Key, standings);

            files["stats"] = Json(uploads, PublicStats.Key, await PublicStatsBuilder.BuildAsync(db, now, cancellationToken));

            var dashboard = await PublicDashboardBuilder.BuildAsync(db, currentSeason, now, cancellationToken);
            files["dashboard"] = Json(uploads, PublicDashboard.Key, dashboard);

            files["hallOfFame"] = Json(uploads, PublicHallOfFame.Key, await PublicHonoursBuilder.BuildHallOfFameAsync(db, now, cancellationToken));
            files["rivalries"] = Json(uploads, PublicRivalries.Key, await PublicHonoursBuilder.BuildRivalriesAsync(db, now, cancellationToken));
            files["regulations"] = Json(uploads, PublicRegulations.Key, await PublicRegulationsBuilder.BuildAsync(db, now, cancellationToken));

            // D18: .ics calendars (championship, team and player) of the matches with a set time.
            foreach (var calendar in await PublicCalendarsBuilder.BuildAsync(db, now, cancellationToken))
            {
                files[calendar.Name] = Text(uploads, calendar.Key, calendar.Content, IcsCalendar.StableContent(calendar.Content), IcsCalendar.ContentType);
            }

            // Link previews of the public pages (fixed keys, never cached for long): rendered only when they change.
            if (renderer is not null)
            {
                var names = participants.Participants.ToDictionary(p => p.Id, p => p.DisplayName);
                Griffy.Application.Arts.ArtBrand? brand = null;
                foreach (var (key, card) in OpenGraphImages.Cards(league.Name, dashboard, seasons, names))
                {
                    var identity = JsonSerializer.Serialize(new { card, league.Name, league.Instagram, logoKey });
                    var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(identity)));
                    if (_state.IsCurrent(key, hash))
                    {
                        continue;
                    }

                    brand ??= new Griffy.Application.Arts.ArtBrand(league.Name,
                        logoKey is null ? null : await _state.ImmutableAsync(storage, logoKey, cancellationToken), league.Instagram);
                    uploads.Add(new Upload(key, renderer.Render(card, Griffy.Application.Arts.ArtFormat.OpenGraph, brand), "image/png", PublicJson.PreviewCacheControl, hash,
                        () => _state.MarkSent(key, hash)));
                }
            }
        }

        await Parallel.ForEachAsync(
            uploads,
            new ParallelOptions { MaxDegreeOfParallelism = ParallelUploads, CancellationToken = cancellationToken },
            async (upload, ct) =>
            {
                await storage.PutAsync(upload.Key, upload.Content, upload.ContentType, upload.CacheControl, ct);
                _state.CountUpload(now);
                upload.Published?.Invoke();
            });

        var manifest = new PublicManifest(
            PublicManifest.CurrentSchemaVersion,
            now,
            league,
            CurrentSeason: currentSeason?.ToString(),
            Files: files,
            PublicWrite: publicWrite,
            Features: features?.Snapshot());

        await storage.PutAsync(PublicManifest.Key, PublicJson.Serialize(manifest), PublicJson.ContentType, PublicJson.ManifestCacheControl, cancellationToken);
        _state.CountUpload(now);
        return manifest;
    }

    public static async Task<PublicParticipants> BuildParticipantsAsync(IAppDbContext db, DateTimeOffset now, CancellationToken ct)
    {
        var platforms = await db.Platforms.AsNoTracking().ToDictionaryAsync(p => p.Id, ct);
        var participants = await db.Participants.AsNoTracking().Where(p => !p.IsDemo).OrderBy(p => p.DisplayName).ToListAsync(ct);
        var people = await PeopleIndex.BuildAsync(db, includeDemo: false, ct);
        var versions = await db.GameVersions.AsNoTracking().ToDictionaryAsync(v => v.Id, v => v.Name, ct);
        var teams = (await UltimateTeamIndex.BuildAsync(db, ct)).All
            .GroupBy(t => t.ParticipantId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<PublicUltimateTeam>)g
                .Select(t => new PublicUltimateTeam(versions.GetValueOrDefault(t.GameVersionId, "?"), t.Team.Name, t.Team.CrestPath))
                .OrderBy(t => t.GameVersion, StringComparer.Ordinal)
                .ToList());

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
            p.ArchivedAt is not null,
            teams.GetValueOrDefault(p.Id))).ToList();

        return new PublicParticipants(PublicParticipants.CurrentSchemaVersion, now, list);
    }

    /// <summary>
    /// Every file carries its generation time, so "changed" compares the content without it. An unchanged file keeps
    /// the copy (and the hash) already published.
    /// </summary>
    private PublicFileRef Json<T>(List<Upload> uploads, string key, T value)
    {
        var bytes = PublicJson.Serialize(value);
        _state.RecordSize(key, bytes.Length);
        var node = JsonNode.Parse(bytes)!.AsObject();
        node.Remove("generatedAt");
        var contentHash = Hex(Encoding.UTF8.GetBytes(node.ToJsonString()));
        if (_state.PublishedSha(key, contentHash) is { } published)
        {
            return new PublicFileRef(key, published);
        }

        var sha = Hex(bytes);
        uploads.Add(new Upload(key, bytes, PublicJson.ContentType, PublicJson.CacheControl, sha, () => _state.MarkPublished(key, contentHash, sha)));
        return new PublicFileRef(key, sha);
    }

    /// <summary>Text file (calendars): "changed" compares <paramref name="stable"/>, the content without volatile lines.</summary>
    private PublicFileRef Text(List<Upload> uploads, string key, string content, string stable, string contentType)
    {
        ObjectKey.EnsureValid(key);
        _state.RecordSize(key, Encoding.UTF8.GetByteCount(content));
        var contentHash = Hex(Encoding.UTF8.GetBytes(stable));
        if (_state.PublishedSha(key, contentHash) is { } published)
        {
            return new PublicFileRef(key, published);
        }

        var bytes = Encoding.UTF8.GetBytes(content);
        var sha = Hex(bytes);
        uploads.Add(new Upload(key, bytes, contentType, PublicJson.CacheControl, sha, () => _state.MarkPublished(key, contentHash, sha)));
        return new PublicFileRef(key, sha);
    }

    private static string Hex(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    private sealed record Upload(string Key, byte[] Content, string ContentType, string CacheControl, string Hash, Action? Published = null);
}
