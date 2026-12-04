using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Common;

/// <summary>
/// ADR-006: a competitor id is a participant (real clubs, Ultimate Team) or a team (Clubs). Every place that shows a
/// competitor resolves names and images here, so teams appear wherever players do.
/// </summary>
public static class Competitors
{
    public static async Task<Dictionary<Guid, string>> NamesAsync(IAppDbContext db, IEnumerable<Guid> ids, CancellationToken ct)
    {
        var list = ids.Distinct().ToList();
        var names = await db.Participants.AsNoTracking().Where(p => list.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.DisplayName, ct);
        if (names.Count < list.Count)
        {
            foreach (var team in await db.Teams.AsNoTracking().Where(t => list.Contains(t.Id)).Select(t => new { t.Id, t.Name }).ToListAsync(ct))
            {
                names[team.Id] = team.Name;
            }
        }

        return names;
    }

    /// <summary>Every competitor name (public builders exclude demo players and demo teams).</summary>
    public static async Task<Dictionary<Guid, string>> AllNamesAsync(IAppDbContext db, bool includeDemo, CancellationToken ct)
    {
        var names = await db.Participants.AsNoTracking().Where(p => includeDemo || !p.IsDemo).ToDictionaryAsync(p => p.Id, p => p.DisplayName, ct);
        foreach (var team in await db.Teams.AsNoTracking().Where(t => includeDemo || !t.IsDemo).Select(t => new { t.Id, t.Name }).ToListAsync(ct))
        {
            names[team.Id] = team.Name;
        }

        return names;
    }

    /// <summary>Demo competitors (players and teams), never published.</summary>
    public static async Task<HashSet<Guid>> DemoIdsAsync(IAppDbContext db, CancellationToken ct)
    {
        var ids = await db.Participants.AsNoTracking().Where(p => p.IsDemo).Select(p => p.Id).ToListAsync(ct);
        ids.AddRange(await db.Teams.AsNoTracking().Where(t => t.IsDemo).Select(t => t.Id).ToListAsync(ct));
        return [.. ids];
    }

    /// <summary>Photo of a player or crest of a team (storage key), for the competitors that have one.</summary>
    public static async Task<Dictionary<Guid, string>> ImagesAsync(IAppDbContext db, IEnumerable<Guid> ids, CancellationToken ct)
    {
        var list = ids.Distinct().ToList();
        var photos = await db.Participants.AsNoTracking().Where(p => list.Contains(p.Id) && p.PhotoAssetId != null)
            .Join(db.Assets.AsNoTracking(), p => p.PhotoAssetId, a => a.Id, (p, a) => new { p.Id, a.StorageKey })
            .ToDictionaryAsync(x => x.Id, x => x.StorageKey, ct);
        var crests = await db.Teams.AsNoTracking().Where(t => list.Contains(t.Id) && t.CrestAssetId != null)
            .Join(db.Assets.AsNoTracking(), t => t.CrestAssetId, a => a.Id, (t, a) => new { t.Id, a.StorageKey })
            .ToListAsync(ct);
        foreach (var crest in crests)
        {
            photos[crest.Id] = crest.StorageKey;
        }

        return photos;
    }
}
