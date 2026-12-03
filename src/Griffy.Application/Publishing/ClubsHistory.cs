using Griffy.Application.Common;
using Griffy.Domain.Competition;
using Griffy.Domain.Competition.Engine;
using Griffy.Domain.Honours;
using Griffy.Domain.Matches;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Publishing;

/// <summary>
/// DP-31 (03/12/2026): what each player who played receives from a Clubs championship (see <see cref="ClubsCredit"/>).
/// Loaded once per publication for the official Clubs championships.
/// </summary>
internal sealed record ClubsSeasonCredit(Season Season, IReadOnlyList<TeamAppearance> Appearances, IReadOnlyList<StatMatch> PlayerMatches)
{
    public IReadOnlySet<Guid> Players { get; } = Appearances.Select(a => a.PlayerId).ToHashSet();
}

internal static class ClubsHistory
{
    public static async Task<Dictionary<Guid, ClubsSeasonCredit>> LoadAsync(
        IAppDbContext db, IEnumerable<Season> seasons, IReadOnlyList<Match> matches, IReadOnlySet<Guid> excluded, CancellationToken ct)
    {
        var clubs = seasons.Where(s => s.Modality == Modality.Clubs).ToList();
        var ids = clubs.Select(s => s.Id).ToList();
        if (ids.Count == 0)
        {
            return [];
        }

        var roster = await db.RosterEntries.AsNoTracking().Where(e => ids.Contains(e.SeasonId)).ToListAsync(ct);
        var sheets = await db.MatchSheets.AsNoTracking().Where(s => ids.Contains(s.SeasonId)).ToDictionaryAsync(s => s.MatchId, ct);
        var result = new Dictionary<Guid, ClubsSeasonCredit>();
        foreach (var season in clubs)
        {
            var seasonMatches = matches.Where(m => m.SeasonId == season.Id).ToList();
            var appearances = ClubsCredit.Appearances(seasonMatches, roster.Where(e => e.SeasonId == season.Id && !excluded.Contains(e.ParticipantId)).ToList(),
                    sheets, season.EventType, season.Schedule)
                .Where(a => !excluded.Contains(a.PlayerId))
                .ToList();
            var teamMatches = PublicStatsBuilder.ToStatMatches(season, seasonMatches, excluded);
            result[season.Id] = new ClubsSeasonCredit(season, appearances, ClubsCredit.PlayerMatches(teamMatches, appearances));
        }

        return result;
    }
}
