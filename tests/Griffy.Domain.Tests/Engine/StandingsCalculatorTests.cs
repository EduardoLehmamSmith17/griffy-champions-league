using Griffy.Domain.Common;
using Griffy.Domain.Competition.Engine;
using Shouldly;
using static Griffy.Domain.Tests.Engine.T;

namespace Griffy.Domain.Tests.Engine;

public sealed class StandingsCalculatorTests
{
    private static List<Guid> Order(IReadOnlyList<StandingRow> table) => table.Select(r => r.ParticipantId).ToList();

    [Fact]
    public void Scores_three_one_zero_and_counts_goals()
    {
        var table = StandingsCalculator.Calculate(Ids(1, 2, 3), [R(1, 2, 2, 0), R(2, 3, 1, 1), R(3, 1, 0, 3)], ScoringRules.Default);

        var first = table[0];
        first.ParticipantId.ShouldBe(P(1));
        (first.Played, first.Wins, first.Points, first.GoalsFor, first.GoalsAgainst, first.GoalDifference).ShouldBe((2, 2, 6, 5, 0, 5));
        table.Single(r => r.ParticipantId == P(2)).Points.ShouldBe(1);
        table.Single(r => r.ParticipantId == P(3)).Draws.ShouldBe(1);
    }

    [Fact]
    public void Custom_points_are_respected()
    {
        var rules = ScoringRules.Default with { PointsWin = 2, PointsDraw = 1 };
        var table = StandingsCalculator.Calculate(Ids(1, 2), [R(1, 2, 1, 0)], rules);
        table[0].Points.ShouldBe(2);
    }

    [Fact]
    public void Goal_difference_breaks_a_points_tie()
    {
        // Everyone wins once (3 points); goal difference +3, 0, -3 orders them.
        var table = StandingsCalculator.Calculate(Ids(1, 2, 3), [R(1, 3, 4, 0), R(2, 1, 1, 0), R(3, 2, 1, 0)], ScoringRules.Default);

        Order(table).ShouldBe(Ids(1, 2, 3));
        table[0].DecidedBy.ShouldBe(TieBreaker.GoalDifference);
    }

    [Fact]
    public void Goals_for_breaks_a_points_and_goal_difference_tie()
    {
        var table = StandingsCalculator.Calculate(Ids(1, 2), [R(1, 2, 3, 3)], T.Rules(TieBreaker.Points, TieBreaker.GoalDifference, TieBreaker.GoalsFor));
        // Same points, same difference, same goals: add a third participant to make goals for differ.
        var table3 = StandingsCalculator.Calculate(Ids(1, 2, 3), [R(1, 3, 3, 2), R(2, 3, 1, 0), R(1, 2, 0, 0)], ScoringRules.Default);

        table.ShouldAllBe(r => r.UnresolvedTie); // every configured criterion is exhausted
        Order(table3)[0].ShouldBe(P(1));
        table3[0].DecidedBy.ShouldBe(TieBreaker.GoalsFor);
    }

    [Fact]
    public void Head_to_head_decides_a_two_way_tie()
    {
        // 1 beats 2; 2 beats 3; 3 beats 1. 1 and 2 finish level on points, difference and goals; 3 scored fewer.
        var table = StandingsCalculator.Calculate(Ids(1, 2, 3), [R(1, 2, 2, 1), R(2, 3, 1, 0), R(3, 1, 1, 0)], ScoringRules.Default);

        Order(table).ShouldBe(Ids(1, 2, 3));
        table[0].DecidedBy.ShouldBe(TieBreaker.HeadToHead);
        table[1].DecidedBy.ShouldBe(TieBreaker.HeadToHead);
        table[2].DecidedBy.ShouldBe(TieBreaker.GoalsFor);
    }

    [Fact]
    public void Head_to_head_with_three_tied_uses_a_mini_league_among_them()
    {
        // DP-06. 1, 2 and 3 have 3 points each; the mini-league goal difference orders them 1, 2, 3.
        var rules = T.Rules(TieBreaker.Points, TieBreaker.HeadToHead, TieBreaker.PlayoffMatch);
        var table = StandingsCalculator.Calculate(Ids(1, 2, 3), [R(1, 2, 2, 0), R(2, 3, 2, 0), R(3, 1, 1, 0)], rules);

        Order(table).ShouldBe(Ids(1, 2, 3));
        table.ShouldAllBe(r => r.DecidedBy == TieBreaker.HeadToHead && !r.UnresolvedTie);
    }

    [Fact]
    public void Mini_league_only_counts_matches_among_the_tied()
    {
        // 1 and 2 finish on 4 points; 2 has a far better overall goal difference (9-0 over 4), but lost the direct match.
        var rules = T.Rules(TieBreaker.Points, TieBreaker.HeadToHead);
        var results = new[] { R(1, 2, 1, 0), R(3, 1, 1, 0), R(2, 4, 9, 0), R(3, 4, 0, 0), R(1, 4, 0, 0), R(2, 3, 0, 0) };
        var table = StandingsCalculator.Calculate(Ids(1, 2, 3, 4), results, rules);

        Order(table).ShouldBe(Ids(3, 1, 2, 4));
        table[1].DecidedBy.ShouldBe(TieBreaker.HeadToHead);
    }

    [Fact]
    public void Wins_criterion_prefers_more_victories()
    {
        // 1: one win, two losses (3 pts). 2: three draws (3 pts).
        var rules = T.Rules(TieBreaker.Points, TieBreaker.Wins);
        var results = new[] { R(1, 3, 1, 0), R(4, 1, 1, 0), R(5, 1, 1, 0), R(2, 3, 0, 0), R(2, 4, 0, 0), R(2, 5, 0, 0) };
        var table = StandingsCalculator.Calculate(Ids(1, 2, 3, 4, 5), results, rules);

        var one = table.Single(r => r.ParticipantId == P(1));
        var two = table.Single(r => r.ParticipantId == P(2));
        one.Position.ShouldBeLessThan(two.Position);
        one.DecidedBy.ShouldBe(TieBreaker.Wins);
    }

    [Fact]
    public void Unbreakable_ties_are_flagged_for_a_playoff()
    {
        var table = StandingsCalculator.Calculate(Ids(1, 2), [R(1, 2, 1, 1)], ScoringRules.Default);
        table.ShouldAllBe(r => r.UnresolvedTie);
    }

    [Fact]
    public void Results_involving_other_participants_are_ignored()
    {
        var table = StandingsCalculator.Calculate(Ids(1, 2), [R(1, 2, 1, 0), R(1, 9, 5, 0)], ScoringRules.Default);
        table[0].GoalsFor.ShouldBe(1);
        table[0].Played.ShouldBe(1);
    }

    [Fact]
    public void Same_input_gives_the_same_table()
    {
        var results = new[] { R(1, 2, 1, 1), R(3, 4, 2, 2), R(1, 3, 0, 0), R(2, 4, 0, 0) };
        var a = StandingsCalculator.Calculate(Ids(4, 3, 2, 1), results, ScoringRules.Default);
        var b = StandingsCalculator.Calculate(Ids(1, 2, 3, 4), results.Reverse().ToArray(), ScoringRules.Default);
        a.ShouldBe(b);
    }

    [Theory]
    [InlineData(new[] { TieBreaker.GoalDifference, TieBreaker.Points })]
    [InlineData(new[] { TieBreaker.Points, TieBreaker.PlayoffMatch, TieBreaker.Wins })]
    [InlineData(new[] { TieBreaker.Points, TieBreaker.Wins, TieBreaker.Wins })]
    public void Invalid_tie_breaker_lists_are_rejected(TieBreaker[] tieBreakers) =>
        Should.Throw<DomainValidationException>(() => T.Rules(tieBreakers).Validate());

    [Fact]
    public void Win_must_be_worth_more_than_draw() =>
        Should.Throw<DomainValidationException>(() => (ScoringRules.Default with { PointsWin = 1, PointsDraw = 1 }).Validate());

    [Fact]
    public void Default_rules_follow_the_initial_regulation()
    {
        ScoringRules.Default.Validate();
        (ScoringRules.Default.PointsWin, ScoringRules.Default.PointsDraw, ScoringRules.Default.PointsLoss).ShouldBe((3, 1, 0));
        (ScoringRules.Default.WalkoverWinnerGoals, ScoringRules.Default.WalkoverLoserGoals).ShouldBe((1, 0));
        ScoringRules.Default.TieBreakers.ShouldBe([TieBreaker.Points, TieBreaker.GoalDifference, TieBreaker.GoalsFor, TieBreaker.HeadToHead, TieBreaker.Wins, TieBreaker.PlayoffMatch]);
    }
}
