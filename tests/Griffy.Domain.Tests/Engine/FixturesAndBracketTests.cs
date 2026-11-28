using Griffy.Domain.Competition.Engine;
using Shouldly;
using static Griffy.Domain.Tests.Engine.T;

namespace Griffy.Domain.Tests.Engine;

public sealed class RoundRobinTests
{
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(8)]
    [InlineData(9)]
    public void Every_pair_meets_exactly_once_per_leg_and_nobody_plays_twice_in_a_round(int n)
    {
        var ids = Enumerable.Range(1, n).Select(P).ToList();
        var rounds = RoundRobin.Generate(ids, homeAndAway: false);

        rounds.Count.ShouldBe(n % 2 == 0 ? n - 1 : n);
        var pairs = rounds.SelectMany(r => r.Pairings).Select(p => (Min(p), Max(p))).ToList();
        pairs.Count.ShouldBe(n * (n - 1) / 2);
        pairs.Distinct().Count().ShouldBe(pairs.Count);
        pairs.Count.ShouldBe(RoundRobin.MatchCount(n, homeAndAway: false));
        foreach (var round in rounds)
        {
            var playing = round.Pairings.SelectMany(p => new[] { p.Home, p.Away }).ToList();
            playing.Distinct().Count().ShouldBe(playing.Count);
        }
    }

    [Theory]
    [InlineData(5)]
    [InlineData(7)]
    public void Odd_counts_give_each_participant_exactly_one_bye(int n)
    {
        var ids = Enumerable.Range(1, n).Select(P).ToList();
        var byes = RoundRobin.Generate(ids, homeAndAway: false).Select(r => r.Bye).ToList();
        byes.ShouldAllBe(b => b != null);
        byes.Distinct().Count().ShouldBe(n);
    }

    [Fact]
    public void Second_leg_swaps_home_and_away()
    {
        var ids = Enumerable.Range(1, 4).Select(P).ToList();
        var rounds = RoundRobin.Generate(ids, homeAndAway: true);

        rounds.Count.ShouldBe(6);
        var first = rounds.Where(r => r.Leg == 1).SelectMany(r => r.Pairings).ToList();
        var second = rounds.Where(r => r.Leg == 2).SelectMany(r => r.Pairings).ToList();
        second.ShouldBe(first.Select(p => new Pairing(p.Away, p.Home)), ignoreOrder: true);
        rounds.Select(r => r.Number).ShouldBe([1, 2, 3, 4, 5, 6]);
    }

    [Fact]
    public void Home_games_are_balanced_within_one()
    {
        var ids = Enumerable.Range(1, 6).Select(P).ToList();
        var pairings = RoundRobin.Generate(ids, homeAndAway: false).SelectMany(r => r.Pairings).ToList();
        foreach (var id in ids)
        {
            var home = pairings.Count(p => p.Home == id);
            var away = pairings.Count(p => p.Away == id);
            Math.Abs(home - away).ShouldBeLessThanOrEqualTo(1);
        }
    }

    [Fact]
    public void Rejects_too_few_or_duplicated_participants()
    {
        Should.Throw<ArgumentException>(() => RoundRobin.Generate([P(1)], false));
        Should.Throw<ArgumentException>(() => RoundRobin.Generate([P(1), P(1)], false));
    }

    private static Guid Min(Pairing p) => p.Home.CompareTo(p.Away) < 0 ? p.Home : p.Away;

    private static Guid Max(Pairing p) => p.Home.CompareTo(p.Away) < 0 ? p.Away : p.Home;
}

public sealed class KnockoutTests
{
    private static List<Guid> Seeds(int n) => Enumerable.Range(1, n).Select(P).ToList();

    [Fact]
    public void Standard_seeding_order()
    {
        Knockout.SeedOrder(2).ShouldBe([1, 2]);
        Knockout.SeedOrder(4).ShouldBe([1, 4, 2, 3]);
        Knockout.SeedOrder(8).ShouldBe([1, 8, 4, 5, 2, 7, 3, 6]);
    }

    [Fact]
    public void Four_qualifiers_two_legged_semis_single_final_and_third_place()
    {
        var bracket = Knockout.Build(Seeds(4), KnockoutConfig.Default);

        var semis = bracket.Ties.Where(t => t.RoundName == "Semifinal").ToList();
        semis.Select(t => (t.Home.Seed, t.Away.Seed)).ShouldBe([(1, 4), (2, 3)]);
        semis.ShouldAllBe(t => t.Legs == 2);

        var final = bracket.Ties.Single(t => t.RoundName == "Final");
        final.Legs.ShouldBe(1);
        (final.Home.WinnerOf, final.Away.WinnerOf).ShouldBe(("R1-1", "R1-2"));

        var third = bracket.Ties.Single(t => t.Id == "3P");
        third.Legs.ShouldBe(1);
        new[] { third.Home.LoserOf, third.Away.LoserOf }.ShouldBe(["R1-2", "R1-1"], ignoreOrder: true);
        bracket.Byes.ShouldBeEmpty();
    }

    [Fact]
    public void Better_seed_is_home_so_it_hosts_the_second_leg()
    {
        var bracket = Knockout.Build(Seeds(8), KnockoutConfig.Default);
        bracket.Ties.Where(t => t.RoundOrder == 1).ShouldAllBe(t => t.Home.Seed < t.Away.Seed);
        bracket.Ties.Where(t => t.RoundOrder == 1).Select(t => (t.Home.Seed, t.Away.Seed)).ShouldBe([(1, 8), (4, 5), (2, 7), (3, 6)]);
        bracket.Ties.Count(t => t.RoundName == "Quartas de final").ShouldBe(4);
    }

    [Fact]
    public void Six_qualifiers_give_byes_to_the_two_best_campaigns()
    {
        // DP-18: 6 → bracket of 4. Seeds 1 and 2 skip the preliminary round; 3v6 and 4v5 play it.
        var seeds = Seeds(6);
        var bracket = Knockout.Build(seeds, KnockoutConfig.Default);

        bracket.Byes.ShouldBe([seeds[0], seeds[1]]);
        var preliminary = bracket.Ties.Where(t => t.RoundName == "Fase preliminar").ToList();
        preliminary.Select(t => (t.Home.Seed, t.Away.Seed)).ShouldBe([(3, 6), (4, 5)]);

        var semis = bracket.Ties.Where(t => t.RoundName == "Semifinal").ToList();
        semis[0].Home.ParticipantId.ShouldBe(seeds[0]);
        semis[0].Away.WinnerOf.ShouldBe("P2");
        semis[1].Home.ParticipantId.ShouldBe(seeds[1]);
        semis[1].Away.WinnerOf.ShouldBe("P1");
    }

    [Fact]
    public void Three_qualifiers_top_seed_waits_in_the_final()
    {
        var bracket = Knockout.Build(Seeds(3), KnockoutConfig.Default);
        bracket.Byes.ShouldBe([P(1)]);
        bracket.Ties.Single(t => t.RoundName == "Fase preliminar").Home.Seed.ShouldBe(2);
        var final = bracket.Ties.Single(t => t.RoundName == "Final");
        final.Home.ParticipantId.ShouldBe(P(1));
        final.Away.WinnerOf.ShouldBe("P1");
        bracket.Ties.ShouldNotContain(t => t.Id == "3P");
    }

    [Fact]
    public void Two_qualifiers_play_only_the_final()
    {
        var bracket = Knockout.Build(Seeds(2), KnockoutConfig.Default with { SingleLegFinal = false });
        bracket.Ties.Single().Legs.ShouldBe(2);
    }

    [Fact]
    public void Aggregate_decides_otherwise_the_shootout()
    {
        var a = P(1);
        var b = P(2);
        TieOutcome.Winner(a, b, [new LegResult(b, a, 1, 0), new LegResult(a, b, 2, 0)], null).ShouldBe(a);
        TieOutcome.Winner(a, b, [new LegResult(b, a, 1, 0), new LegResult(a, b, 1, 0)], null).ShouldBeNull();
        TieOutcome.Winner(a, b, [new LegResult(b, a, 1, 0), new LegResult(a, b, 1, 0)], b).ShouldBe(b);
        TieOutcome.Winner(a, b, [new LegResult(a, b, 1, 1)], P(9)).ShouldBeNull();
    }
}

public sealed class CampaignTests
{
    [Fact]
    public void Points_percentage_is_fair_across_group_sizes()
    {
        // DP-16: 6 of 6 possible points beats 7 of 9.
        var ranks = Campaign.Rank(
            [new CampaignInput(P(1), 3, 7, 5, 8, 2), new CampaignInput(P(2), 2, 6, 2, 3, 2)],
            pointsWin: 3);
        ranks.Select(r => r.ParticipantId).ShouldBe(Ids(2, 1));
        ranks.ShouldAllBe(r => !r.UnresolvedTie);
    }

    [Fact]
    public void Goal_difference_per_match_is_the_second_criterion()
    {
        var ranks = Campaign.Rank(
            [new CampaignInput(P(1), 3, 6, 3, 6, 2), new CampaignInput(P(2), 2, 4, 3, 4, 1)],
            pointsWin: 3);
        ranks[0].ParticipantId.ShouldBe(P(2)); // same 66.7%; 1.5 goal difference per match beats 1.0
    }

    [Fact]
    public void Identical_campaigns_are_flagged_not_broken_silently()
    {
        var ranks = Campaign.Rank(
            [new CampaignInput(P(1), 2, 3, 0, 2, 1), new CampaignInput(P(2), 2, 3, 0, 2, 1), new CampaignInput(P(3), 2, 0, -2, 0, 0)],
            pointsWin: 3);
        ranks.Where(r => r.UnresolvedTie).Select(r => r.ParticipantId).ShouldBe(Ids(1, 2), ignoreOrder: true);
        ranks[2].UnresolvedTie.ShouldBeFalse();
    }
}
