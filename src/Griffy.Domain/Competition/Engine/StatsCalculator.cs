namespace Griffy.Domain.Competition.Engine;

/// <summary>
/// One official result for statistics. <see cref="Order"/> is the moment the result was first recorded: later
/// corrections change the score but not the position of the match in streaks. Penalty shootouts are not here:
/// for statistics a shootout decision is a draw (DP-08). Walkovers count like any result (DP-07).
/// </summary>
public sealed record StatMatch(
    Guid MatchId,
    Guid Home,
    Guid Away,
    int HomeGoals,
    int AwayGoals,
    DateTimeOffset Order,
    int PointsWin,
    int PointsDraw,
    int PointsLoss,
    bool BothLose = false);

public enum Outcome
{
    Win = 0,
    Draw = 1,
    Loss = 2,
}

/// <summary>A match seen from one player's side (used for biggest wins/losses).</summary>
public sealed record PlayerMatch(Guid MatchId, Guid ParticipantId, Guid OpponentId, int GoalsFor, int GoalsAgainst)
{
    public int Margin => GoalsFor - GoalsAgainst;
}

/// <summary>Numbers of one participant over a set of official results (season, career or game version).</summary>
public sealed record PlayerStats(
    Guid ParticipantId,
    int Played,
    int Wins,
    int Draws,
    int Losses,
    int GoalsFor,
    int GoalsAgainst,
    int Points,
    int PossiblePoints,
    decimal PointsPercentage,
    int LongestWinStreak,
    int LongestUnbeatenStreak,
    int LongestWinlessStreak,
    IReadOnlyList<Outcome> RecentForm,
    PlayerMatch? BiggestWin,
    PlayerMatch? BiggestLoss)
{
    public int GoalDifference => GoalsFor - GoalsAgainst;
}

/// <summary>Leader(s) of a category; ties are kept (every tied participant is listed).</summary>
public sealed record Leader(IReadOnlyList<Guid> ParticipantIds, int Value, int Played);

public sealed record Highlights(
    Leader? TopScorer,
    Leader? BestDefence,
    Leader? MostWins,
    Leader? MostPlayed,
    Leader? BestCampaign,
    Leader? LongestWinStreak,
    Leader? LongestUnbeatenStreak,
    PlayerMatch? BiggestWin,
    int Matches,
    int Goals);

/// <summary>
/// Pure statistics engine (PRD §10, DP-11/DP-12). Input: official results only; output: per-player numbers and
/// highlights. Everything is derived, so corrections and voids are reflected by simply recomputing.
/// </summary>
public static class StatsCalculator
{
    public const int RecentFormSize = 5;

    public static IReadOnlyList<PlayerStats> Players(IEnumerable<StatMatch> matches)
    {
        var ordered = matches.OrderBy(m => m.Order).ThenBy(m => m.MatchId).ToList();
        var byPlayer = new Dictionary<Guid, List<(StatMatch Match, PlayerMatch View, Outcome Outcome)>>();

        foreach (var m in ordered)
        {
            if (m.BothLose)
            {
                Add(m.Home, new PlayerMatch(m.MatchId, m.Home, m.Away, 0, MatchResult.DoubleDefeatGoals), m);
                Add(m.Away, new PlayerMatch(m.MatchId, m.Away, m.Home, 0, MatchResult.DoubleDefeatGoals), m);
                continue;
            }

            Add(m.Home, new PlayerMatch(m.MatchId, m.Home, m.Away, m.HomeGoals, m.AwayGoals), m);
            Add(m.Away, new PlayerMatch(m.MatchId, m.Away, m.Home, m.AwayGoals, m.HomeGoals), m);
        }

        return byPlayer.Select(kv => Build(kv.Key, kv.Value)).OrderBy(p => p.ParticipantId).ToList();

        void Add(Guid player, PlayerMatch view, StatMatch match)
        {
            if (!byPlayer.TryGetValue(player, out var list))
            {
                byPlayer[player] = list = [];
            }

            var outcome = view.Margin > 0 ? Outcome.Win : view.Margin == 0 ? Outcome.Draw : Outcome.Loss;
            list.Add((match, view, outcome));
        }
    }

    private static PlayerStats Build(Guid player, List<(StatMatch Match, PlayerMatch View, Outcome Outcome)> games)
    {
        var wins = games.Count(g => g.Outcome == Outcome.Win);
        var draws = games.Count(g => g.Outcome == Outcome.Draw);
        var losses = games.Count(g => g.Outcome == Outcome.Loss);
        var points = games.Sum(g => g.Outcome switch
        {
            Outcome.Win => g.Match.PointsWin,
            Outcome.Draw => g.Match.PointsDraw,
            _ => g.Match.PointsLoss,
        });
        var possible = games.Sum(g => g.Match.PointsWin);

        return new PlayerStats(
            player,
            games.Count,
            wins,
            draws,
            losses,
            games.Sum(g => g.View.GoalsFor),
            games.Sum(g => g.View.GoalsAgainst),
            points,
            possible,
            possible == 0 ? 0 : Math.Round(points * 100m / possible, 1, MidpointRounding.AwayFromZero),
            Longest(games, o => o == Outcome.Win),
            Longest(games, o => o != Outcome.Loss),
            Longest(games, o => o != Outcome.Win),
            games.TakeLast(RecentFormSize).Select(g => g.Outcome).ToList(),
            Biggest(games.Where(g => !g.Match.BothLose).Select(g => g.View).Where(v => v.Margin > 0), descending: true),
            Biggest(games.Where(g => !g.Match.BothLose).Select(g => g.View).Where(v => v.Margin < 0), descending: false));
    }

    private static int Longest(List<(StatMatch Match, PlayerMatch View, Outcome Outcome)> games, Func<Outcome, bool> keeps)
    {
        int best = 0, current = 0;
        foreach (var g in games)
        {
            current = keeps(g.Outcome) ? current + 1 : 0;
            best = Math.Max(best, current);
        }

        return best;
    }

    /// <summary>Largest margin; ties go to more goals scored, then to the earliest match (input order).</summary>
    private static PlayerMatch? Biggest(IEnumerable<PlayerMatch> views, bool descending)
    {
        PlayerMatch? best = null;
        foreach (var v in views)
        {
            if (best is null)
            {
                best = v;
                continue;
            }

            var margin = descending ? v.Margin.CompareTo(best.Margin) : best.Margin.CompareTo(v.Margin);
            if (margin > 0 || (margin == 0 && v.GoalsFor + v.GoalsAgainst > best.GoalsFor + best.GoalsAgainst))
            {
                best = v;
            }
        }

        return best;
    }

    public static Highlights Highlight(IReadOnlyList<PlayerStats> players)
    {
        var active = players.Where(p => p.Played > 0).ToList();
        var biggest = Biggest(active.Select(p => p.BiggestWin).OfType<PlayerMatch>(), descending: true);

        return new Highlights(
            Max(active, p => p.GoalsFor),
            BestDefence(active),
            Max(active, p => p.Wins),
            Max(active, p => p.Played),
            BestCampaign(active),
            Max(active, p => p.LongestWinStreak),
            Max(active, p => p.LongestUnbeatenStreak),
            biggest,
            active.Sum(p => p.Played) / 2,
            active.Sum(p => p.GoalsFor));
    }

    private static Leader? Max(List<PlayerStats> players, Func<PlayerStats, int> value)
    {
        if (players.Count == 0)
        {
            return null;
        }

        var top = players.Max(value);
        if (top == 0)
        {
            return null;
        }

        var leaders = players.Where(p => value(p) == top).ToList();
        return new Leader(leaders.Select(p => p.ParticipantId).ToList(), top, leaders.Max(p => p.Played));
    }

    /// <summary>Fewest goals conceded per match (exact ratio); among equals, more matches played wins.</summary>
    private static Leader? BestDefence(List<PlayerStats> players)
    {
        if (players.Count == 0)
        {
            return null;
        }

        var best = players
            .OrderBy(p => p, Comparer<PlayerStats>.Create((a, b) => ((long)a.GoalsAgainst * b.Played).CompareTo((long)b.GoalsAgainst * a.Played)))
            .ThenByDescending(p => p.Played)
            .First();
        var leaders = players.Where(p => p.Played == best.Played && p.GoalsAgainst == best.GoalsAgainst).ToList();
        return new Leader(leaders.Select(p => p.ParticipantId).ToList(), best.GoalsAgainst, best.Played);
    }

    /// <summary>Best points percentage (DP-16: comparable across group sizes); among equals, more matches played wins.</summary>
    private static Leader? BestCampaign(List<PlayerStats> players)
    {
        if (players.Count == 0)
        {
            return null;
        }

        var best = players
            .OrderBy(p => p, Comparer<PlayerStats>.Create((a, b) => ((long)b.Points * a.PossiblePoints).CompareTo((long)a.Points * b.PossiblePoints)))
            .ThenByDescending(p => p.Played)
            .First();
        var leaders = players.Where(p => p.Played == best.Played && p.Points == best.Points && p.PossiblePoints == best.PossiblePoints).ToList();
        return new Leader(leaders.Select(p => p.ParticipantId).ToList(), best.Points, best.Played);
    }
}
