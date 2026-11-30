namespace Griffy.Domain.Competition.Engine;

/// <summary>One official result between two players, with where it happened (for the "where they met" list).</summary>
public sealed record H2HMatch(Guid MatchId, Guid Home, Guid Away, int HomeGoals, int AwayGoals, DateTimeOffset Order, Guid SeasonId, string GameVersion);

public enum RivalryLabel
{
    None = 0,

    /// <summary>Difference in wins of at most one.</summary>
    Balanced = 1,

    /// <summary>One side has at least 70% of the wins of the rivalry: it is the "carrasco", the other the "freguês".</summary>
    Dominance = 2,
}

/// <summary>A score from player A's side (A is the pair's first id).</summary>
public sealed record ScoreLine(int GoalsA, int GoalsB);

public sealed record Rivalry(
    Guid PlayerA,
    Guid PlayerB,
    int Matches,
    int WinsA,
    int WinsB,
    int Draws,
    int GoalsA,
    int GoalsB,
    IReadOnlyList<ScoreLine> Recent,
    ScoreLine? BiggestWinA,
    ScoreLine? BiggestWinB,
    IReadOnlyList<(ScoreLine Score, int Count)> FrequentScores,
    IReadOnlyList<Guid> Seasons,
    IReadOnlyList<string> GameVersions,
    RivalryLabel Label,
    Guid? Dominant);

/// <summary>
/// Head-to-head and rivalry labels (PRD §10, rules decided on 28/11/2026): only pairs with at least the configured
/// minimum of matches get a label; balanced = a difference of at most one win; otherwise dominance
/// (freguesia/carrasco) when one side has at least 70% of the decided matches. Every label comes with the numbers that support it.
/// </summary>
public static class HeadToHead
{
    public const int DominancePercent = 70;
    public const int RecentSize = 5;

    public static IReadOnlyList<Rivalry> Compute(IEnumerable<H2HMatch> matches, int minimumMatches)
    {
        return matches
            .GroupBy(m => m.Home.CompareTo(m.Away) < 0 ? (m.Home, m.Away) : (m.Away, m.Home))
            .Select(g => Build(g.Key.Item1, g.Key.Item2, g.OrderBy(m => m.Order).ThenBy(m => m.MatchId).ToList(), minimumMatches))
            .OrderByDescending(r => r.Matches)
            .ThenBy(r => r.PlayerA)
            .ThenBy(r => r.PlayerB)
            .ToList();
    }

    private static Rivalry Build(Guid a, Guid b, List<H2HMatch> games, int minimumMatches)
    {
        var lines = games.Select(m => m.Home == a ? new ScoreLine(m.HomeGoals, m.AwayGoals) : new ScoreLine(m.AwayGoals, m.HomeGoals)).ToList();
        var winsA = lines.Count(l => l.GoalsA > l.GoalsB);
        var winsB = lines.Count(l => l.GoalsB > l.GoalsA);
        var (label, dominant) = Label(a, b, lines.Count, winsA, winsB, minimumMatches);

        return new Rivalry(
            a,
            b,
            lines.Count,
            winsA,
            winsB,
            lines.Count - winsA - winsB,
            lines.Sum(l => l.GoalsA),
            lines.Sum(l => l.GoalsB),
            lines.TakeLast(RecentSize).ToList(),
            Biggest(lines.Where(l => l.GoalsA > l.GoalsB), l => l.GoalsA - l.GoalsB),
            Biggest(lines.Where(l => l.GoalsB > l.GoalsA), l => l.GoalsB - l.GoalsA),
            lines.GroupBy(l => l).Select(x => (x.Key, x.Count())).OrderByDescending(x => x.Item2).ThenByDescending(x => x.Key.GoalsA + x.Key.GoalsB).Take(3).ToList(),
            games.Select(m => m.SeasonId).Distinct().ToList(),
            games.Select(m => m.GameVersion).Distinct().ToList(),
            label,
            dominant);
    }

    public static (RivalryLabel Label, Guid? Dominant) Label(Guid a, Guid b, int matches, int winsA, int winsB, int minimumMatches)
    {
        if (matches < minimumMatches)
        {
            return (RivalryLabel.None, null);
        }

        // Balanced first: a one-win difference is never dominance (e.g. 1 x 0 with draws).
        if (Math.Abs(winsA - winsB) <= 1)
        {
            return (RivalryLabel.Balanced, null);
        }

        var top = Math.Max(winsA, winsB);
        return top * 100 >= DominancePercent * (winsA + winsB)
            ? (RivalryLabel.Dominance, winsA > winsB ? a : b)
            : (RivalryLabel.None, null);
    }

    /// <summary>Largest margin; ties go to more goals, then to the earliest.</summary>
    private static ScoreLine? Biggest(IEnumerable<ScoreLine> lines, Func<ScoreLine, int> margin)
    {
        ScoreLine? best = null;
        foreach (var l in lines)
        {
            if (best is null || margin(l) > margin(best) || (margin(l) == margin(best) && l.GoalsA + l.GoalsB > best.GoalsA + best.GoalsB))
            {
                best = l;
            }
        }

        return best;
    }
}
