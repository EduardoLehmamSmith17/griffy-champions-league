namespace Griffy.Domain.Competition.Engine;

public sealed record CampaignInput(Guid ParticipantId, int Played, int Points, int GoalDifference, int GoalsFor, int Wins);

public sealed record CampaignRank(int Position, Guid ParticipantId, bool UnresolvedTie);

/// <summary>
/// DP-16: compares campaigns across groups of different sizes. Order: points percentage (points ÷ possible points),
/// goal difference per match, goals for per match, wins. Exact rational comparisons (no floating point).
/// Remaining ties are flagged for the organizer; they are never broken silently.
/// </summary>
public static class Campaign
{
    public static IReadOnlyList<CampaignRank> Rank(IReadOnlyList<CampaignInput> campaigns, int pointsWin)
    {
        var sorted = campaigns.ToList();
        sorted.Sort((x, y) =>
        {
            var c = CompareRatio(y.Points, y.Played * pointsWin, x.Points, x.Played * pointsWin);
            if (c == 0)
            {
                c = CompareRatio(y.GoalDifference, y.Played, x.GoalDifference, x.Played);
            }

            if (c == 0)
            {
                c = CompareRatio(y.GoalsFor, y.Played, x.GoalsFor, x.Played);
            }

            if (c == 0)
            {
                c = y.Wins.CompareTo(x.Wins);
            }

            return c == 0 ? x.ParticipantId.CompareTo(y.ParticipantId) : c;
        });

        return sorted.Select((campaign, index) =>
        {
            bool Same(int other) => other >= 0 && other < sorted.Count && Equivalent(campaign, sorted[other], pointsWin);
            return new CampaignRank(index + 1, campaign.ParticipantId, Same(index - 1) || Same(index + 1));
        }).ToList();
    }

    private static bool Equivalent(CampaignInput a, CampaignInput b, int pointsWin) =>
        CompareRatio(a.Points, a.Played * pointsWin, b.Points, b.Played * pointsWin) == 0
        && CompareRatio(a.GoalDifference, a.Played, b.GoalDifference, b.Played) == 0
        && CompareRatio(a.GoalsFor, a.Played, b.GoalsFor, b.Played) == 0
        && a.Wins == b.Wins;

    /// <summary>Compares a/b with c/d; a zero denominator counts as zero.</summary>
    private static int CompareRatio(long a, long b, long c, long d)
    {
        if (b == 0)
        {
            a = 0;
            b = 1;
        }

        if (d == 0)
        {
            c = 0;
            d = 1;
        }

        return (a * d).CompareTo(c * b);
    }
}
