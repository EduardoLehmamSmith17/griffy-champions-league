using Griffy.Domain.Competition.Engine;
using Shouldly;

namespace Griffy.Domain.Tests.Engine;

public sealed class StatsCalculatorTests
{
    private static readonly Guid A = new("00000000-0000-0000-0000-00000000000a");
    private static readonly Guid B = new("00000000-0000-0000-0000-00000000000b");
    private static readonly Guid C = new("00000000-0000-0000-0000-00000000000c");
    private static readonly DateTimeOffset Start = new(2026, 12, 1, 20, 0, 0, TimeSpan.Zero);

    private static StatMatch M(Guid home, Guid away, int hg, int ag, int minute, int win = 3, int draw = 1) =>
        new(Guid.CreateVersion7(), home, away, hg, ag, Start.AddMinutes(minute), win, draw, 0);

    private static PlayerStats Of(IReadOnlyList<PlayerStats> stats, Guid id) => stats.Single(s => s.ParticipantId == id);

    [Fact]
    public void Counts_results_goals_and_points_percentage()
    {
        var stats = StatsCalculator.Players([M(A, B, 3, 1, 1), M(B, A, 2, 2, 2), M(A, C, 0, 1, 3)]);
        var a = Of(stats, A);

        a.Played.ShouldBe(3);
        (a.Wins, a.Draws, a.Losses).ShouldBe((1, 1, 1));
        (a.GoalsFor, a.GoalsAgainst, a.GoalDifference).ShouldBe((5, 4, 1));
        (a.Points, a.PossiblePoints).ShouldBe((4, 9));
        a.PointsPercentage.ShouldBe(44.4m);
        a.RecentForm.ShouldBe([Outcome.Win, Outcome.Draw, Outcome.Loss]);
    }

    [Fact]
    public void Streaks_follow_the_order_results_were_first_recorded()
    {
        // Recorded out of input order on purpose: order is by time, not by list position.
        var stats = StatsCalculator.Players([
            M(A, B, 1, 0, 3), M(A, B, 1, 0, 1), M(A, B, 1, 1, 2), M(A, B, 0, 2, 4), M(A, B, 2, 0, 5), M(A, B, 3, 0, 6),
        ]);
        var a = Of(stats, A); // W D W L W W
        a.LongestWinStreak.ShouldBe(2);
        a.LongestUnbeatenStreak.ShouldBe(3);
        Of(stats, B).LongestWinlessStreak.ShouldBe(3); // B: L D L W L L → 3 = L D L
    }

    [Fact]
    public void Biggest_win_and_loss_prefer_margin_then_goals()
    {
        var stats = StatsCalculator.Players([M(A, B, 2, 0, 1), M(A, C, 4, 2, 2), M(C, A, 3, 0, 3)]);
        var a = Of(stats, A);
        a.BiggestWin!.GoalsFor.ShouldBe(4); // same margin as 2x0, more goals
        a.BiggestLoss!.GoalsAgainst.ShouldBe(3);
        a.BiggestLoss.OpponentId.ShouldBe(C);
    }

    [Fact]
    public void Season_rules_drive_points_and_draws_count_for_everyone()
    {
        var stats = StatsCalculator.Players([M(A, B, 1, 1, 1, win: 2, draw: 1)]);
        Of(stats, A).PointsPercentage.ShouldBe(50m);
        Of(stats, B).Draws.ShouldBe(1);
    }

    [Fact]
    public void Highlights_keep_ties_and_use_ratios()
    {
        var stats = StatsCalculator.Players([M(A, B, 3, 0, 1), M(C, B, 3, 1, 2), M(A, C, 0, 0, 3)]);
        var h = StatsCalculator.Highlight(stats);

        h.TopScorer!.ParticipantIds.ShouldBe([A, C], ignoreOrder: true);
        h.TopScorer.Value.ShouldBe(3);
        h.BestDefence!.ParticipantIds.ShouldBe([A]); // 0 conceded in 2
        h.BestCampaign!.ParticipantIds.ShouldBe([A, C], ignoreOrder: true); // 4 of 6 points
        h.BiggestWin!.ParticipantId.ShouldBe(A);
        (h.Matches, h.Goals).ShouldBe((3, 7));
    }

    [Fact]
    public void Empty_input_has_no_invented_highlights()
    {
        var h = StatsCalculator.Highlight(StatsCalculator.Players([]));
        h.TopScorer.ShouldBeNull();
        h.BiggestWin.ShouldBeNull();
        (h.Matches, h.Goals).ShouldBe((0, 0));
    }
}
