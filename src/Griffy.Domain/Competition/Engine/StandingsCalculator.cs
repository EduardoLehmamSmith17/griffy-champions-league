namespace Griffy.Domain.Competition.Engine;

public sealed record StandingRow(
    int Position,
    Guid ParticipantId,
    int Played,
    int Wins,
    int Draws,
    int Losses,
    int GoalsFor,
    int GoalsAgainst,
    int Points,
    TieBreaker? DecidedBy,
    bool UnresolvedTie,
    int PenaltyPoints = 0)
{
    public int GoalDifference => GoalsFor - GoalsAgainst;
}

/// <summary>
/// Pure standings calculation for one group/league table. Deterministic: same inputs, same output.
/// <see cref="StandingRow.DecidedBy"/> tells which criterion separated a participant from those level on points;
/// <see cref="StandingRow.UnresolvedTie"/> marks ties no configured criterion could break (play-off or organizer decision).
/// </summary>
public static class StandingsCalculator
{
    private sealed class Stats(Guid id)
    {
        public Guid Id { get; } = id;
        public int Played { get; set; }
        public int Wins { get; set; }
        public int Draws { get; set; }
        public int Losses { get; set; }
        public int GoalsFor { get; set; }
        public int GoalsAgainst { get; set; }
        public int Points { get; set; }
        public int GoalDifference => GoalsFor - GoalsAgainst;
    }

    /// <param name="penalties">Points removed from the table (punishments with a public reason), applied before ordering.</param>
    public static IReadOnlyList<StandingRow> Calculate(
        IReadOnlyCollection<Guid> participants, IEnumerable<MatchResult> results, ScoringRules rules, IReadOnlyDictionary<Guid, int>? penalties = null)
    {
        ArgumentNullException.ThrowIfNull(rules);
        var set = participants.ToHashSet();
        var relevant = results.Where(r => set.Contains(r.Home) && set.Contains(r.Away) && r.Home != r.Away).ToList();
        var stats = Accumulate(set, relevant, rules);
        foreach (var (id, points) in penalties ?? new Dictionary<Guid, int>())
        {
            if (stats.TryGetValue(id, out var s))
            {
                s.Points -= points;
            }
        }

        var decidedBy = new Dictionary<Guid, TieBreaker?>();
        var unresolved = new HashSet<Guid>();
        var ordered = Resolve([.. set.OrderBy(id => id)], 0, stats, relevant, rules, decidedBy, unresolved);

        return ordered.Select((id, index) =>
        {
            var s = stats[id];
            return new StandingRow(index + 1, id, s.Played, s.Wins, s.Draws, s.Losses, s.GoalsFor, s.GoalsAgainst, s.Points,
                decidedBy.GetValueOrDefault(id), unresolved.Contains(id), penalties?.GetValueOrDefault(id) ?? 0);
        }).ToList();
    }

    private static Dictionary<Guid, Stats> Accumulate(IEnumerable<Guid> participants, IEnumerable<MatchResult> results, ScoringRules rules)
    {
        var stats = participants.ToDictionary(id => id, id => new Stats(id));
        foreach (var r in results)
        {
            var home = stats[r.Home];
            var away = stats[r.Away];
            home.Played++;
            away.Played++;
            if (r.BothLose)
            {
                foreach (var side in new[] { home, away })
                {
                    side.Losses++;
                    side.GoalsAgainst += MatchResult.DoubleDefeatGoals;
                    side.Points += rules.PointsLoss;
                }

                continue;
            }

            home.GoalsFor += r.HomeGoals;
            home.GoalsAgainst += r.AwayGoals;
            away.GoalsFor += r.AwayGoals;
            away.GoalsAgainst += r.HomeGoals;
            if (r.HomeGoals > r.AwayGoals)
            {
                home.Wins++;
                away.Losses++;
                home.Points += rules.PointsWin;
                away.Points += rules.PointsLoss;
            }
            else if (r.HomeGoals < r.AwayGoals)
            {
                away.Wins++;
                home.Losses++;
                away.Points += rules.PointsWin;
                home.Points += rules.PointsLoss;
            }
            else
            {
                home.Draws++;
                away.Draws++;
                home.Points += rules.PointsDraw;
                away.Points += rules.PointsDraw;
            }
        }

        return stats;
    }

    private static List<Guid> Resolve(
        List<Guid> cluster,
        int criterionIndex,
        Dictionary<Guid, Stats> stats,
        List<MatchResult> results,
        ScoringRules rules,
        Dictionary<Guid, TieBreaker?> decidedBy,
        HashSet<Guid> unresolved)
    {
        if (cluster.Count <= 1)
        {
            return cluster;
        }

        if (criterionIndex >= rules.TieBreakers.Count || rules.TieBreakers[criterionIndex] == TieBreaker.PlayoffMatch)
        {
            unresolved.UnionWith(cluster);
            return cluster;
        }

        var criterion = rules.TieBreakers[criterionIndex];
        var groups = criterion == TieBreaker.HeadToHead
            ? SplitHeadToHead(cluster, results, rules)
            : SplitBy(cluster, id => Key(criterion, stats[id]));

        if (groups.Count == 1)
        {
            return Resolve(cluster, criterionIndex + 1, stats, results, rules, decidedBy, unresolved);
        }

        var ordered = new List<Guid>();
        foreach (var group in groups)
        {
            if (criterion != TieBreaker.Points)
            {
                foreach (var id in group)
                {
                    decidedBy[id] = criterion;
                }
            }

            ordered.AddRange(Resolve(group, criterionIndex + 1, stats, results, rules, decidedBy, unresolved));
        }

        return ordered;
    }

    private static long Key(TieBreaker criterion, Stats s) => criterion switch
    {
        TieBreaker.Points => s.Points,
        TieBreaker.GoalDifference => s.GoalDifference,
        TieBreaker.GoalsFor => s.GoalsFor,
        TieBreaker.Wins => s.Wins,
        _ => 0,
    };

    private static List<List<Guid>> SplitBy(List<Guid> cluster, Func<Guid, long> key) =>
        cluster.GroupBy(key).OrderByDescending(g => g.Key).Select(g => g.OrderBy(id => id).ToList()).ToList();

    /// <summary>
    /// DP-06 mini-league: points, goal difference and goals for counting only matches among the tied participants.
    /// Sub-groups that remain tied get a new mini-league among themselves, until nothing else separates.
    /// </summary>
    private static List<List<Guid>> SplitHeadToHead(List<Guid> cluster, List<MatchResult> results, ScoringRules rules)
    {
        var members = cluster.ToHashSet();
        var mini = Accumulate(cluster, results.Where(r => members.Contains(r.Home) && members.Contains(r.Away)), rules);
        var groups = cluster
            .GroupBy(id => (mini[id].Points, mini[id].GoalDifference, mini[id].GoalsFor))
            .OrderByDescending(g => g.Key.Points).ThenByDescending(g => g.Key.GoalDifference).ThenByDescending(g => g.Key.GoalsFor)
            .Select(g => g.OrderBy(id => id).ToList())
            .ToList();

        if (groups.Count == 1)
        {
            return groups;
        }

        var refined = new List<List<Guid>>();
        foreach (var group in groups)
        {
            refined.AddRange(group.Count > 1 ? SplitHeadToHead(group, results, rules) : [group]);
        }

        return refined;
    }
}
