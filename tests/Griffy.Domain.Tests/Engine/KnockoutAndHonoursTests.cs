using Griffy.Domain.Common;
using Griffy.Domain.Competition;
using Griffy.Domain.Competition.Engine;
using Griffy.Domain.Honours;
using Shouldly;

namespace Griffy.Domain.Tests.Engine;

public sealed class KnockoutAndHonoursTests
{
    private static Guid P(int n) => new($"00000000-0000-0000-0000-{n:D12}");

    private static StandingRow Row(int position, Guid id, int points, int gd = 0, int played = 3, bool tie = false) =>
        new(position, id, played, points / 3, 0, played - (points / 3), 5 + gd, 5, points, null, tie);

    [Fact]
    public void Two_groups_cross_first_against_second_of_the_other_group()
    {
        var groups = new[]
        {
            new GroupStanding("A", [Row(1, P(1), 9), Row(2, P(2), 6), Row(3, P(3), 0)]),
            new GroupStanding("B", [Row(1, P(4), 7), Row(2, P(5), 4), Row(3, P(6), 1)]),
        };
        var (bracket, qualifiers) = KnockoutSeeding.FromGroups(groups, 2, 3, KnockoutConfig.Default);

        qualifiers.Count.ShouldBe(4);
        var semis = bracket.Ties.Where(t => t.RoundName == "Semifinal").ToList();
        semis.Count.ShouldBe(2);
        // 1º A x 2º B and 1º B x 2º A: never the same group in the first round.
        semis.ShouldContain(t => t.Home.ParticipantId == P(1) && t.Away.ParticipantId == P(5));
        semis.ShouldContain(t => t.Home.ParticipantId == P(4) && t.Away.ParticipantId == P(2));
        bracket.Ties.ShouldContain(t => t.Id == BracketProgress.ThirdPlaceId);
    }

    [Fact]
    public void Unresolved_tie_on_the_qualification_line_blocks_the_knockout()
    {
        var groups = new[] { new GroupStanding("A", [Row(1, P(1), 6), Row(2, P(2), 3, tie: true), Row(3, P(3), 3, tie: true)]) };
        Should.Throw<DomainValidationException>(() => KnockoutSeeding.FromGroups(groups, 2, 3, KnockoutConfig.Default));
    }

    [Fact]
    public void Bracket_progresses_by_aggregate_and_shootout()
    {
        var bracket = Knockout.Build([P(1), P(2), P(3), P(4)], new KnockoutConfig(TwoLeggedRounds: true, SingleLegFinal: true, ThirdPlaceMatch: true));
        var semi1 = bracket.Ties.Single(t => t.Id == "R1-1"); // 1 x 4
        var semi2 = bracket.Ties.Single(t => t.Id == "R1-2"); // 2 x 3
        var results = new Dictionary<string, TieLegs>
        {
            // 1 v 4: 1x2 away, 1x0 home → 2x2 on aggregate, 1 wins on penalties.
            [semi1.Id] = new([new LegResult(P(4), P(1), 2, 1), new LegResult(P(1), P(4), 1, 0)], true, P(1)),
            // 2 v 3: 3 wins 3x1 on aggregate.
            [semi2.Id] = new([new LegResult(P(3), P(2), 2, 0), new LegResult(P(2), P(3), 1, 1)], true, null),
        };

        var states = BracketProgress.Resolve(bracket.Ties, results);
        states[semi1.Id].Winner.ShouldBe(P(1));
        states[semi2.Id].Winner.ShouldBe(P(3));
        var final = BracketProgress.Final(bracket.Ties)!;
        (states[final.Id].Home, states[final.Id].Away).ShouldBe((P(1), P(3)));
        (states[BracketProgress.ThirdPlaceId].Home, states[BracketProgress.ThirdPlaceId].Away).ShouldBe((P(2), P(4)));
        states[final.Id].Winner.ShouldBeNull(); // not played yet
    }

    [Fact]
    public void Level_aggregate_without_shootout_is_undecided()
    {
        var bracket = Knockout.Build([P(1), P(2)], KnockoutConfig.Default);
        var final = bracket.Ties.Single();
        var states = BracketProgress.Resolve(bracket.Ties, new Dictionary<string, TieLegs>
        {
            [final.Id] = new([new LegResult(P(1), P(2), 1, 1)], true, null),
        });
        states[final.Id].Winner.ShouldBeNull();
    }

    private static H2HMatch Game(Guid home, Guid away, int hg, int ag, int minute) =>
        new(Guid.CreateVersion7(), home, away, hg, ag, DateTimeOffset.UnixEpoch.AddMinutes(minute), P(99), "FC 27");

    [Fact]
    public void Seven_wins_against_three_is_dominance_with_the_numbers()
    {
        var games = Enumerable.Range(0, 7).Select(i => Game(P(1), P(2), 2, 0, i))
            .Concat(Enumerable.Range(7, 3).Select(i => Game(P(2), P(1), 1, 0, i)));
        var rivalry = HeadToHead.Compute(games, minimumMatches: 10).Single();

        (rivalry.WinsA, rivalry.WinsB, rivalry.Draws).ShouldBe((7, 3, 0));
        rivalry.Label.ShouldBe(RivalryLabel.Dominance);
        rivalry.Dominant.ShouldBe(P(1));
        rivalry.Recent.Count.ShouldBe(HeadToHead.RecentSize);
        rivalry.FrequentScores[0].Score.ShouldBe(new ScoreLine(2, 0));
    }

    [Fact]
    public void Labels_need_the_minimum_and_follow_the_decided_rules()
    {
        HeadToHead.Label(P(1), P(2), 9, 7, 2, 10).Label.ShouldBe(RivalryLabel.None); // below the minimum
        HeadToHead.Label(P(1), P(2), 10, 5, 4, 10).Label.ShouldBe(RivalryLabel.Balanced);
        HeadToHead.Label(P(1), P(2), 10, 6, 4, 10).Label.ShouldBe(RivalryLabel.None); // 60%: no label
        HeadToHead.Label(P(1), P(2), 10, 1, 0, 10).Label.ShouldBe(RivalryLabel.Balanced); // one win apart is never dominance
        HeadToHead.Label(P(1), P(2), 10, 2, 7, 10).ShouldBe((RivalryLabel.Dominance, P(2)));
    }

    [Fact]
    public void Champions_rank_by_weighted_titles_and_list_where_they_come_from()
    {
        var honours = new[]
        {
            new Honour(P(1), "Liga · T1", "Divisão 1", 1, 5, true),
            new Honour(P(2), "Liga · T1", "Divisão 2", 1, 4, true),
            new Honour(P(2), "Copa · T1", "Única", 1, 3, true),
            new Honour(P(1), "Copa · T1", "Única", 2, 3, true),
        };
        var rankings = HallOfFame.Compute(honours, [], minimumMatches: 1);
        var champions = rankings.Single(r => r.Key == HallOfFame.Champions).Entries;

        champions[0].ParticipantId.ShouldBe(P(2)); // 4 + 3 = 7 points (two titles) beats one division-1 title (5)
        champions[0].Value.ShouldBe(7);
        champions[0].Composition.Count.ShouldBe(2);
        champions[1].ParticipantId.ShouldBe(P(1));
        rankings.Single(r => r.Key == HallOfFame.Finals).Entries.Single(e => e.ParticipantId == P(1)).Value.ShouldBe(2);
    }

    [Fact]
    public void Best_percentage_respects_the_minimum_matches()
    {
        var many = StatsCalculator.Players(Enumerable.Range(0, 10).Select(i => new StatMatch(Guid.CreateVersion7(), P(1), P(2), 1, 0, DateTimeOffset.UnixEpoch.AddMinutes(i), 3, 1, 0)));
        var participations = many.Select(s => new Participation(s.ParticipantId, "Liga · T1", s)).ToList();

        var strict = HallOfFame.Compute([], participations, minimumMatches: 11).Single(r => r.Key == HallOfFame.Percentage);
        strict.Entries.ShouldBeEmpty();
        var open = HallOfFame.Compute([], participations, minimumMatches: 10).Single(r => r.Key == HallOfFame.Percentage);
        open.Entries[0].ParticipantId.ShouldBe(P(1));
        open.Entries[0].Value.ShouldBe(100m);
    }

    [Fact]
    public void Friendlies_never_give_titles_and_reasons_are_required_for_organizer_choices()
    {
        Should.Throw<DomainValidationException>(() => TitleRecord.Create(null, null, "Amistoso", "Única", "FC 27",
            CompetitionCategory.Friendly, 5, 1, P(1), false, TitleSource.Computed, null, DateTimeOffset.UnixEpoch));
        Should.Throw<DomainValidationException>(() => TitleRecord.Create(null, null, "Liga", "Única", "FC 27",
            CompetitionCategory.Main, 5, 1, P(1), false, TitleSource.Organizer, null, DateTimeOffset.UnixEpoch));
        var record = TitleRecord.Create(null, null, "Liga", "Única", "FC 27",
            CompetitionCategory.Main, 5, 1, P(1), false, TitleSource.Historical, "Importado do histórico do grupo.", DateTimeOffset.UnixEpoch);
        record.Revoke("Reaberto para correção.", DateTimeOffset.UnixEpoch);
        record.IsActive.ShouldBeFalse();
    }
}
