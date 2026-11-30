using Griffy.Domain.Competition.Engine;
using Shouldly;

namespace Griffy.Domain.Tests.Engine;

/// <summary>DP-27 (double defeat in the knockout → repechage) and DP-23 (direct knockout stages).</summary>
public sealed class KnockoutRulesTests
{
    private static Guid P(int n) => new($"00000000-0000-0000-0000-{n:D12}");

    private static TieLegs Win(Guid home, Guid away, int hg, int ag) => new([new LegResult(home, away, hg, ag)], true, null);

    private static TieLegs Fixed() => new([], true, null, DoubleDefeat: true);

    private static readonly KnockoutConfig Single = new(TwoLeggedRounds: false, SingleLegFinal: true, ThirdPlaceMatch: false);

    [Fact]
    public void Double_defeat_in_the_quarterfinals_opens_a_repechage_between_the_two_best_losers()
    {
        var bracket = Knockout.Build([P(1), P(2), P(3), P(4), P(5), P(6), P(7), P(8)], Single).Ties.ToList();
        var quarters = bracket.Where(t => t.RoundOrder == 1).ToList();
        var results = new Dictionary<string, TieLegs>();
        // First quarter: fixed result, both out. The others: the better seed wins.
        results[quarters[0].Id] = Fixed();
        foreach (var q in quarters.Skip(1))
        {
            results[q.Id] = Win(q.Home.ParticipantId!.Value, q.Away.ParticipantId!.Value, 2, 0);
        }

        var states = BracketProgress.Resolve(bracket, results);
        states[quarters[0].Id].DoubleDefeat.ShouldBeTrue();
        var repechage = BracketProgress.MissingRepechages(bracket, states).Single();
        repechage.Id.ShouldBe(BracketProgress.RepechageId(quarters[0].Id));

        // The two best losers (by seed) play for the vacant place.
        var losers = quarters.Skip(1).Select(q => q.Away).OrderBy(s => s.Seed).Take(2).Select(s => s.ParticipantId).ToList();
        new[] { repechage.Home.ParticipantId, repechage.Away.ParticipantId }.ShouldBe(losers);

        bracket.Add(repechage);
        results[repechage.Id] = Win(repechage.Home.ParticipantId!.Value, repechage.Away.ParticipantId!.Value, 1, 0);
        states = BracketProgress.Resolve(bracket, results);
        states[quarters[0].Id].Winner.ShouldBe(repechage.Home.ParticipantId); // the repechage winner takes the place
        bracket.Where(t => t.RoundOrder == 2).ShouldContain(t => states[t.Id].Home == repechage.Home.ParticipantId || states[t.Id].Away == repechage.Home.ParticipantId);
    }

    [Fact]
    public void With_a_single_other_loser_the_place_is_given_directly()
    {
        var bracket = Knockout.Build([P(1), P(2), P(3), P(4)], Single).Ties.ToList();
        var semis = bracket.Where(t => t.RoundOrder == 1).ToList();
        var results = new Dictionary<string, TieLegs>
        {
            [semis[0].Id] = Fixed(),
            [semis[1].Id] = Win(semis[1].Home.ParticipantId!.Value, semis[1].Away.ParticipantId!.Value, 3, 1),
        };
        var states = BracketProgress.Resolve(bracket, results);
        var repechage = BracketProgress.MissingRepechages(bracket, states).Single();
        repechage.Away.ParticipantId.ShouldBeNull();
        bracket.Add(repechage);

        states = BracketProgress.Resolve(bracket, results);
        var final = BracketProgress.Final(bracket)!;
        (states[final.Id].Home, states[final.Id].Away).ShouldBe((semis[1].Away.ParticipantId, semis[1].Home.ParticipantId));
    }

    [Fact]
    public void Direct_knockout_draws_again_before_the_quarterfinals_and_fixes_the_bracket_from_there()
    {
        var twelve = Enumerable.Range(1, 12).Select(P).ToList();
        var (ties, byes) = KnockoutStages.Stage(twelve, Single, stage: 1, roundBase: 0);
        ties.Count.ShouldBe(4); // preliminary round only
        byes.Count.ShouldBe(4); // the first drawn go straight to the next stage
        ties.ShouldAllBe(t => t.Id.StartsWith("S1-", StringComparison.Ordinal) && t.RoundOrder == 0);

        var sixteen = Enumerable.Range(1, 16).Select(P).ToList();
        var (round, none) = KnockoutStages.Stage(sixteen, Single, stage: 1, roundBase: 0);
        round.Count.ShouldBe(8);
        none.ShouldBeEmpty();
        round.ShouldAllBe(t => t.RoundName == "Oitavas de final");

        var eight = Enumerable.Range(1, 8).Select(P).ToList();
        var (bracket, _) = KnockoutStages.Stage(eight, Single, stage: 2, roundBase: 1);
        bracket.ShouldContain(t => t.RoundName == "Final");
        bracket.Where(t => t.RoundName == "Semifinal").ShouldAllBe(t => t.Home.WinnerOf!.StartsWith("S2-", StringComparison.Ordinal));
        bracket.Min(t => t.RoundOrder).ShouldBe(1);
    }
}
