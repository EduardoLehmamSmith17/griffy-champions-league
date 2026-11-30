using Griffy.Application.Common;
using Griffy.Domain.Matches;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Publishing;

/// <summary>
/// Home panel (dashboard.json, PRD §9): summary of the current championship and organizer notices. Highlights and
/// standings live in stats.json and standings.json; recent and upcoming games reference matches.json by id.
/// No champion is shown until seasons can be closed (PROMPT 07): empty states, never invented data.
/// Contract: packages/contracts (dashboard schema) and fixtures/dashboard.example.json.
/// </summary>
public sealed record PublicDashboard(
    int SchemaVersion,
    DateTimeOffset GeneratedAt,
    PublicDashboardSeason? CurrentSeason,
    IReadOnlyList<PublicAnnouncement> Announcements)
{
    public const int CurrentSchemaVersion = 1;
    public const string Key = "dashboard.json";
    public const int CardCount = 5;
}

public sealed record PublicDashboardSeason(
    Guid SeasonId,
    int Participants,
    int Played,
    int Pending,
    int Goals,
    decimal AverageGoals,
    IReadOnlyList<Guid> RecentMatchIds,
    IReadOnlyList<Guid> UpcomingMatchIds);

public sealed record PublicAnnouncement(Guid Id, string Title, string Body, DateOnly? ExpiresOn);

public static class PublicDashboardBuilder
{
    public static async Task<PublicDashboard> BuildAsync(IAppDbContext db, Guid? currentSeasonId, DateTimeOffset now, CancellationToken ct, bool includeDemo = false)
    {
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var announcements = (await db.Announcements.AsNoTracking()
                .Where(a => (includeDemo || !a.IsDemo) && a.ArchivedAt == null && (a.ExpiresOn == null || a.ExpiresOn >= today))
                .OrderByDescending(a => a.CreatedAt)
                .ToListAsync(ct))
            .Select(a => new PublicAnnouncement(a.Id, a.Title, a.Body, a.ExpiresOn))
            .ToList();

        PublicDashboardSeason? current = null;
        var season = currentSeasonId is { } id ? await db.Seasons.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id, ct) : null;
        if (season is not null)
        {
            var matches = await db.Matches.AsNoTracking().Where(m => m.SeasonId == season.Id).ToListAsync(ct);
            var official = matches.Where(m => m.OfficialResult is not null).ToList();
            var goals = official.Sum(m => m.OfficialResult!.HomeGoals + m.OfficialResult.AwayGoals);
            current = new PublicDashboardSeason(
                season.Id,
                season.Divisions.Sum(d => d.Registrations.Count),
                official.Count,
                matches.Count(m => m.State == MatchState.Scheduled),
                goals,
                official.Count == 0 ? 0 : Math.Round((decimal)goals / official.Count, 2, MidpointRounding.AwayFromZero),
                official.OrderByDescending(m => m.LastRecordedAt).ThenBy(m => m.Id).Take(PublicDashboard.CardCount).Select(m => m.Id).ToList(),
                matches.Where(m => m.State == MatchState.Scheduled)
                    .OrderBy(m => m.Round).ThenBy(m => m.Deadline).ThenBy(m => m.GroupName).ThenBy(m => m.Id)
                    .Take(PublicDashboard.CardCount).Select(m => m.Id).ToList());
        }

        return new PublicDashboard(PublicDashboard.CurrentSchemaVersion, now, current, announcements);
    }
}
