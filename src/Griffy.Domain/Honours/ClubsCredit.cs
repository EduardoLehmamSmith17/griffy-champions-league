using Griffy.Domain.Competition;
using Griffy.Domain.Competition.Engine;
using Griffy.Domain.Matches;
using Griffy.Domain.Teams;

namespace Griffy.Domain.Honours;

/// <summary>One official Clubs match a player took part in, for a team.</summary>
public sealed record TeamAppearance(Guid PlayerId, Guid TeamId, Guid MatchId);

/// <summary>
/// DP-31 (decided on 03/12/2026): titles and numbers of a Clubs championship count for every squad player who played
/// at least one match. "Played" means: listed in the match sheet for the team when the match has one (D17 on);
/// otherwise eligible for that match (registered in time and still in the squad at kick-off, D14/D16). The numbers a
/// player receives are the team's results in the matches that player played.
/// </summary>
public static class ClubsCredit
{
    public static IReadOnlyList<TeamAppearance> Appearances(
        IEnumerable<Match> matches,
        IReadOnlyList<RosterEntry> roster,
        IReadOnlyDictionary<Guid, MatchSheet> sheets,
        EventType eventType,
        ScheduleSettings schedule)
    {
        var official = matches.Where(m => m.OfficialResult is not null).ToList();
        var eventStart = official.Concat(matches).Where(m => m.ScheduledAt != null).Select(m => m.ScheduledAt).Min();
        var result = new List<TeamAppearance>();
        foreach (var match in official)
        {
            foreach (var team in new[] { match.HomeId, match.AwayId })
            {
                IEnumerable<Guid> players = sheets.TryGetValue(match.Id, out var sheet)
                    ? sheet.Lines.Where(l => l.TeamId == team).Select(l => l.ParticipantId)
                    : roster.Where(e => e.TeamId == team && RosterRules.IsEligible(e, match, eventType, schedule, eventStart)).Select(e => e.ParticipantId);
                result.AddRange(players.Distinct().Select(p => new TeamAppearance(p, team, match.Id)));
            }
        }

        return result;
    }

    /// <summary>
    /// The team's official results seen from each player who played: the team id is replaced by the player id, so the
    /// usual <see cref="StatsCalculator"/> gives the player's Clubs numbers (opponent stays the other team).
    /// </summary>
    public static List<StatMatch> PlayerMatches(IEnumerable<StatMatch> teamMatches, IReadOnlyList<TeamAppearance> appearances)
    {
        var byMatch = appearances.ToLookup(a => a.MatchId);
        var result = new List<StatMatch>();
        foreach (var match in teamMatches)
        {
            foreach (var a in byMatch[match.MatchId])
            {
                if (a.TeamId == match.Home)
                {
                    result.Add(match with { Home = a.PlayerId });
                }
                else if (a.TeamId == match.Away)
                {
                    result.Add(match with { Away = a.PlayerId });
                }
            }
        }

        return result;
    }

    /// <summary>A team podium place credited to each player of that team who played at least one match.</summary>
    public static IReadOnlyList<Honour> Honours(Honour teamHonour, IReadOnlyList<TeamAppearance> appearances) =>
        appearances.Where(a => a.TeamId == teamHonour.ParticipantId)
            .Select(a => a.PlayerId)
            .Distinct()
            .Select(p => teamHonour with { ParticipantId = p })
            .ToList();
}
