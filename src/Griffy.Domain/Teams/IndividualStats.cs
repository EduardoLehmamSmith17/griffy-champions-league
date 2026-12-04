using Griffy.Domain.Matches;

namespace Griffy.Domain.Teams;

/// <summary>Individual numbers of one player in one or more championships (D17).</summary>
/// <param name="TeamId">Team of the player's latest sheet.</param>
public sealed record IndividualLine(
    Guid ParticipantId,
    Guid TeamId,
    int Matches,
    int Goals,
    int Assists,
    int ManOfTheMatch,
    int GoalkeeperMatches,
    int GoalsConceded);

/// <summary>A goalkeeper who qualifies for the "least conceded" ranking.</summary>
public sealed record GoalkeeperRank(Guid ParticipantId, Guid TeamId, int Matches, int GoalsConceded, decimal Average);

/// <summary>One slot of the team of the championship.</summary>
public sealed record AllStarPick(Guid ParticipantId, PlayerPosition Position);

public sealed record IndividualSummary(
    IReadOnlyList<IndividualLine> Players,
    IReadOnlyList<GoalkeeperRank> Goalkeepers,
    IReadOnlyList<AllStarPick> AllStars);

/// <summary>
/// D17 individual statistics. Pure: derived on every read from the sheets that add up to the current official score
/// (corrections and voids are reflected automatically). Decisions of 02/12/2026: least conceded goalkeeper by average
/// per match with at least half of the team's played matches (tiebreak: more matches); own goals count for the score
/// but for no player; the team of the championship is suggested from the numbers and the organizer may adjust it.
/// </summary>
public static class IndividualStatsCalculator
{
    /// <summary>Suggested formation of the team of the championship (4-3-3).</summary>
    public static IReadOnlyDictionary<PlayerPosition, int> Formation { get; } = new Dictionary<PlayerPosition, int>
    {
        [PlayerPosition.Goalkeeper] = 1,
        [PlayerPosition.Defender] = 4,
        [PlayerPosition.Midfielder] = 3,
        [PlayerPosition.Forward] = 3,
    };

    /// <param name="sheets">Sheets with their matches; inconsistent ones are skipped here.</param>
    /// <param name="teamPlayed">Played matches (confirmed score) of each team, for the goalkeeper minimum.</param>
    /// <param name="positions">Squad position of each player (latest entry), for the team of the championship.</param>
    public static IndividualSummary Calculate(
        IEnumerable<(MatchSheet Sheet, Match Match)> sheets,
        IReadOnlyDictionary<Guid, int> teamPlayed,
        IReadOnlyDictionary<Guid, PlayerPosition> positions)
    {
        var valid = sheets.Where(x => SheetRules.IsConsistent(x.Sheet, x.Match)).OrderBy(x => x.Match.FirstRecordedAt).ToList();
        var players = Lines(valid);

        var goalkeepers = players
            .Where(p => p.GoalkeeperMatches > 0 && p.GoalkeeperMatches * 2 >= teamPlayed.GetValueOrDefault(p.TeamId))
            .Select(p => new GoalkeeperRank(p.ParticipantId, p.TeamId, p.GoalkeeperMatches, p.GoalsConceded,
                Math.Round((decimal)p.GoalsConceded / p.GoalkeeperMatches, 2, MidpointRounding.AwayFromZero)))
            .OrderBy(g => (decimal)g.GoalsConceded / g.Matches)
            .ThenByDescending(g => g.Matches)
            .ThenBy(g => g.ParticipantId)
            .ToList();

        return new IndividualSummary(players, goalkeepers, AllStars(players, goalkeepers, positions));
    }

    /// <summary>Totals per player (no ranking logic): also used for the career across championships.</summary>
    public static IReadOnlyList<IndividualLine> Lines(IEnumerable<(MatchSheet Sheet, Match Match)> validSheets)
    {
        var totals = new Dictionary<Guid, IndividualLine>();
        foreach (var (sheet, match) in validSheets)
        {
            foreach (var line in sheet.Lines)
            {
                var conceded = line.Goalkeeper ? sheet.GoalsFor(match, line.TeamId == match.HomeId ? match.AwayId : match.HomeId) : 0;
                var current = totals.GetValueOrDefault(line.ParticipantId) ?? new IndividualLine(line.ParticipantId, line.TeamId, 0, 0, 0, 0, 0, 0);
                totals[line.ParticipantId] = current with
                {
                    TeamId = line.TeamId,
                    Matches = current.Matches + 1,
                    Goals = current.Goals + line.Goals,
                    Assists = current.Assists + line.Assists,
                    ManOfTheMatch = current.ManOfTheMatch + (sheet.ManOfTheMatchId == line.ParticipantId ? 1 : 0),
                    GoalkeeperMatches = current.GoalkeeperMatches + (line.Goalkeeper ? 1 : 0),
                    GoalsConceded = current.GoalsConceded + conceded,
                };
            }
        }

        return [.. totals.Values
            .OrderByDescending(p => p.Goals)
            .ThenByDescending(p => p.Assists)
            .ThenBy(p => p.Matches)
            .ThenBy(p => p.ParticipantId)];
    }

    /// <summary>
    /// Suggestion (4-3-3) by squad position: most man of the match awards, then goals + assists, then matches. The
    /// goalkeeper is the best of the least conceded ranking. Empty slots stay empty (nobody plays out of position).
    /// </summary>
    private static List<AllStarPick> AllStars(IReadOnlyList<IndividualLine> players, List<GoalkeeperRank> goalkeepers, IReadOnlyDictionary<Guid, PlayerPosition> positions)
    {
        var picks = new List<AllStarPick>();
        if (goalkeepers.Count > 0 && goalkeepers[0] is var keeper)
        {
            picks.Add(new AllStarPick(keeper.ParticipantId, PlayerPosition.Goalkeeper));
        }

        foreach (var (position, slots) in Formation.Where(f => f.Key != PlayerPosition.Goalkeeper))
        {
            picks.AddRange(players
                .Where(p => positions.TryGetValue(p.ParticipantId, out var at) && at == position)
                .OrderByDescending(p => p.ManOfTheMatch)
                .ThenByDescending(p => p.Goals + p.Assists)
                .ThenByDescending(p => p.Matches)
                .ThenBy(p => p.ParticipantId)
                .Take(slots)
                .Select(p => new AllStarPick(p.ParticipantId, position)));
        }

        return picks;
    }

    /// <summary>Validates the organizer's team of the championship: squad players only, no repeats, at most 11 and one goalkeeper.</summary>
    public static IReadOnlyList<AllStarPick> ValidateSelection(IReadOnlyList<AllStarPick> picks, IReadOnlySet<Guid> squadPlayers)
    {
        var v = new Common.Validator();
        v.Require(picks.Count is >= 1 and <= SheetRules.MaxLineup, "players", $"A seleção tem de 1 a {SheetRules.MaxLineup} jogadores.");
        v.Require(picks.Select(p => p.ParticipantId).Distinct().Count() == picks.Count, "players", "Jogador repetido na seleção.");
        v.Require(picks.All(p => Enum.IsDefined(p.Position)), "players", "Posição inválida.");
        v.Require(picks.Count(p => p.Position == PlayerPosition.Goalkeeper) <= 1, "players", "Só um goleiro na seleção.");
        v.Require(picks.All(p => squadPlayers.Contains(p.ParticipantId)), "players", "Só jogadores dos elencos do campeonato entram na seleção.");
        v.ThrowIfInvalid();
        return [.. picks];
    }
}

/// <summary>D17: the organizer's adjustment of the team of the championship (without it the suggestion is published).</summary>
public sealed class AllStarSelection
{
    private AllStarSelection()
    {
    }

    public Guid SeasonId { get; private set; }

    public List<AllStarPick> Players { get; private set; } = [];

    public DateTimeOffset UpdatedAt { get; private set; }

    public static AllStarSelection Create(Guid seasonId, IReadOnlyList<AllStarPick> players, DateTimeOffset now) =>
        new() { SeasonId = seasonId, Players = [.. players], UpdatedAt = now };

    public void Set(IReadOnlyList<AllStarPick> players, DateTimeOffset now)
    {
        Players = [.. players];
        UpdatedAt = now;
    }
}
