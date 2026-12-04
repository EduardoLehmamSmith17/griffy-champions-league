using Griffy.Application.Common;
using Griffy.Application.Publishing;
using Griffy.Domain.Competition;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Statistics;

public sealed record SeasonName(Guid Id, string Name, bool IsDemo);

/// <summary>Same numbers as the public stats.json (one builder), plus names for the admin screens.</summary>
public sealed record AdminStats(PublicStats Stats, IReadOnlyDictionary<Guid, string> Names, IReadOnlyList<SeasonName> Seasons, IReadOnlyDictionary<Guid, PersonView> People);

public sealed record RatingDto(Guid ParticipantId, int Rating, int Played);

public sealed record AdminDashboard(PublicDashboard Dashboard, SeasonName? Season, IReadOnlyDictionary<Guid, PersonView> People);

/// <summary>Admin views of the dashboard and statistics. Reuses the public builders so nothing is calculated twice.</summary>
public sealed class StatsService(IAppDbContext db, TimeProvider clock)
{
    public async Task<AdminStats> StatsAsync(CancellationToken ct)
    {
        var stats = await PublicStatsBuilder.BuildAsync(db, clock.GetUtcNow(), ct, includeDemo: true);
        var names = await db.Participants.AsNoTracking().ToDictionaryAsync(p => p.Id, p => p.DisplayName, ct);
        var seasons = await db.Seasons.AsNoTracking().Where(s => s.Status != SeasonStatus.Draft && s.ArchivedAt == null).OrderByDescending(s => s.CreatedAt)
            .Select(s => new SeasonName(s.Id, s.Name + " · " + s.Edition, s.IsDemo)).ToListAsync(ct);
        return new AdminStats(stats, names, seasons, await PeopleIndex.BuildAsync(db, includeDemo: true, ct));
    }

    /// <summary>E6 (DP-52): current Griffy Rating of a category, best first (for the zigzag distribution).</summary>
    public async Task<IReadOnlyList<RatingDto>> RatingsAsync(Modality modality, CancellationToken ct) =>
        (await PublicStatsBuilder.CurrentRatingsAsync(db, modality, ct)).Values
            .Select(e => new RatingDto(e.ParticipantId, (int)Math.Round(e.Rating, MidpointRounding.AwayFromZero), e.Played))
            .ToList();

    /// <summary>Admin panel: the newest championship that is open, in draw or in progress (demo included, flagged).</summary>
    public async Task<AdminDashboard> DashboardAsync(CancellationToken ct)
    {
        var current = await db.Seasons.AsNoTracking()
            .Where(s => s.ArchivedAt == null && (s.Status == SeasonStatus.Registration || s.Status == SeasonStatus.Draw || s.Status == SeasonStatus.InProgress))
            .OrderByDescending(s => s.CreatedAt)
            .Select(s => new SeasonName(s.Id, s.Name + " · " + s.Edition, s.IsDemo))
            .FirstOrDefaultAsync(ct);
        var dashboard = await PublicDashboardBuilder.BuildAsync(db, current?.Id, clock.GetUtcNow(), ct, includeDemo: true);
        return new AdminDashboard(dashboard, current, await PeopleIndex.BuildAsync(db, includeDemo: true, ct));
    }
}
