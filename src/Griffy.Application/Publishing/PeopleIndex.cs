using Griffy.Application.Common;
using Griffy.Domain.Competition;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Publishing;

/// <summary>The club a player is defending now (latest championship with a club), shown next to the photo everywhere.</summary>
public sealed record PublicClubBadge(string Name, string? CrestPath, string PrimaryColor);

/// <summary>Photo and current club of a player, for every list (stats, rankings, rivalries, games, calendar).</summary>
public sealed record PersonView(string Name, string? PhotoPath, PublicClubBadge? Club);

/// <summary>Builds the people index once; shared by participants.json and every admin view (no duplicated lookups).</summary>
public static class PeopleIndex
{
    public static async Task<Dictionary<Guid, PersonView>> BuildAsync(IAppDbContext db, bool includeDemo, CancellationToken ct)
    {
        var people = await db.Participants.AsNoTracking().Where(p => includeDemo || !p.IsDemo).ToListAsync(ct);
        var photoIds = people.Where(p => p.PhotoAssetId != null).Select(p => p.PhotoAssetId!.Value).ToList();

        // Latest championship (newest first) where the player has a club: that is the club "atuando no momento".
        var seasons = await db.Seasons.AsNoTracking()
            .Where(s => (includeDemo || !s.IsDemo) && s.ArchivedAt == null && s.Status != SeasonStatus.Draft)
            .OrderByDescending(s => s.CreatedAt)
            .ToListAsync(ct);
        var current = new Dictionary<Guid, Guid>();
        foreach (var registration in seasons.SelectMany(s => s.Divisions).SelectMany(d => d.Registrations))
        {
            if (registration.ClubEditionId is { } edition)
            {
                current.TryAdd(registration.ParticipantId, edition);
            }
        }

        var editionIds = current.Values.Distinct().ToList();
        var clubs = await db.ClubEditions.AsNoTracking().Where(e => editionIds.Contains(e.Id))
            .Join(db.Clubs.AsNoTracking(), e => e.ClubId, c => c.Id, (e, c) => new { e.Id, c.Name, c.CrestAssetId, c.PrimaryColor })
            .ToDictionaryAsync(x => x.Id, ct);
        var crestIds = clubs.Values.Where(c => c.CrestAssetId != null).Select(c => c.CrestAssetId!.Value);
        var assetIds = photoIds.Concat(crestIds).ToList();
        var assets = await db.Assets.AsNoTracking().Where(a => assetIds.Contains(a.Id)).ToDictionaryAsync(a => a.Id, a => a.StorageKey, ct);

        return people.ToDictionary(p => p.Id, p =>
        {
            var club = current.TryGetValue(p.Id, out var edition) ? clubs.GetValueOrDefault(edition) : null;
            return new PersonView(
                p.DisplayName,
                p.PhotoAssetId is { } photo ? assets.GetValueOrDefault(photo) : null,
                club is null ? null : new PublicClubBadge(club.Name, club.CrestAssetId is { } crest ? assets.GetValueOrDefault(crest) : null, club.PrimaryColor));
        });
    }
}
