namespace Griffy.Domain.Competition.Engine;

/// <summary>One rating change caused by one match (rounded only when published).</summary>
public sealed record RatingChange(Guid MatchId, Guid OpponentId, double Before, double After);

public sealed record RatingEntry(Guid ParticipantId, double Rating, int Played, int Wins, int Draws, int Losses, IReadOnlyList<RatingChange> History);

/// <summary>
/// Griffy Rating (MVP 3 E6, DP-49 to DP-51): classic Elo per category, recalculated from official results only.
/// Everyone starts at <see cref="Initial"/>; after each match the rating moves by <see cref="K"/> × (score − expected),
/// where score is 1 for a win, 0.5 for a draw and 0 for a loss and expected = 1 / (1 + 10^((opponent − own) / 400)).
/// A penalty shootout is a draw (the score of the match is the regular one); a double defeat counts as a loss for both;
/// the margin never changes the gain. Walkovers and friendlies count; voided matches never reach this calculator.
/// Matches are applied in the order their result was first recorded, then by match id, so the same results always
/// give the same ratings (corrections change the score, not the position).
/// Mirror: packages/contracts/src/rating.ts, checked against packages/contracts/test-vectors/rating.
/// </summary>
public static class GriffyRating
{
    public const double Initial = 1500;
    public const double K = 32;

    public static double Expected(double own, double opponent) => 1 / (1 + Math.Pow(10, (opponent - own) / 400));

    public static IReadOnlyList<RatingEntry> Calculate(IEnumerable<StatMatch> matches)
    {
        var state = new Dictionary<Guid, Competitor>();
        Competitor Of(Guid id)
        {
            if (!state.TryGetValue(id, out var c))
            {
                c = new Competitor();
                state[id] = c;
            }

            return c;
        }

        foreach (var m in matches.OrderBy(m => m.Order).ThenBy(m => m.MatchId))
        {
            var home = Of(m.Home);
            var away = Of(m.Away);
            var (homeScore, awayScore) = m.BothLose ? (0d, 0d)
                : m.HomeGoals > m.AwayGoals ? (1d, 0d)
                : m.HomeGoals < m.AwayGoals ? (0d, 1d)
                : (0.5d, 0.5d);
            var homeAfter = home.Rating + (K * (homeScore - Expected(home.Rating, away.Rating)));
            var awayAfter = away.Rating + (K * (awayScore - Expected(away.Rating, home.Rating)));
            home.Apply(homeScore, new RatingChange(m.MatchId, m.Away, home.Rating, homeAfter));
            away.Apply(awayScore, new RatingChange(m.MatchId, m.Home, away.Rating, awayAfter));
        }

        return state
            .Select(x => new RatingEntry(x.Key, x.Value.Rating, x.Value.History.Count, x.Value.Wins, x.Value.Draws, x.Value.Losses, x.Value.History))
            .OrderByDescending(e => e.Rating)
            .ThenBy(e => e.ParticipantId)
            .ToList();
    }

    private sealed class Competitor
    {
        public double Rating { get; private set; } = Initial;

        public int Wins { get; private set; }

        public int Draws { get; private set; }

        public int Losses { get; private set; }

        public List<RatingChange> History { get; } = [];

        public void Apply(double score, RatingChange change)
        {
            Rating = change.After;
            History.Add(change);
            if (score == 1)
            {
                Wins++;
            }
            else if (score == 0.5)
            {
                Draws++;
            }
            else
            {
                Losses++;
            }
        }
    }
}
