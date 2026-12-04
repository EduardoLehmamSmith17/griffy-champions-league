using Griffy.Domain.Common;
using Griffy.Domain.Competition;
using Shouldly;

namespace Griffy.Domain.Tests;

/// <summary>E4: slots of a final (top N, best N between competitions, declines, qualifier matches) and club conflicts.</summary>
public sealed class QualificationTests
{
    private static readonly IReadOnlyList<NormalizedCriterion> Criteria = QualificationRules.Default.Criteria;

    private static Guid Id(int n) => new($"00000000-0000-4000-8000-{n:D12}");

    private static NormalizedCampaign Camp(int id, int played, int points, int gf = 0, int ga = 0) => new(Id(id), played, points, 3, gf, ga);

    /// <summary>A finished competition ranked by the given campaigns (no podium, no knockout, no table).</summary>
    private static CompetitionRanking Source(int seasonId, params NormalizedCampaign[] campaigns)
    {
        var map = campaigns.ToDictionary(c => c.Id);
        return new CompetitionRanking(Id(seasonId), $"Chave {seasonId}", true, CompetitionRanking.Order([], new Dictionary<Guid, int>(), null, map, Criteria), map);
    }

    private static QualificationRules Rules(int per, int best = 0, params Guid[] invites) => QualificationRules.Default with { PerCompetition = per, BestOf = best, Invites = invites };

    [Fact]
    public void Champions_of_each_competition_qualify()
    {
        var a = Source(100, Camp(1, 4, 12), Camp(2, 4, 6));
        var b = Source(200, Camp(3, 6, 10), Camp(4, 6, 12));

        var slots = QualificationResolver.Resolve(Rules(1), [a, b], [], []);

        slots.Select(s => s.ParticipantId).ShouldBe([Id(1), Id(4)]);
        slots.ShouldAllBe(s => s.Kind == SlotKind.Position && !s.Substitute);
    }

    [Fact]
    public void Champion_and_runner_up_follow_podium_then_knockout_phase()
    {
        var campaigns = new[] { Camp(1, 4, 3), Camp(2, 4, 12), Camp(3, 4, 9), Camp(4, 4, 6) }.ToDictionary(c => c.Id);
        var tiers = CompetitionRanking.Order([Id(1)], new Dictionary<Guid, int> { [Id(4)] = 3, [Id(2)] = 2 }, null, campaigns, Criteria);
        var source = new CompetitionRanking(Id(100), "Chave A", true, tiers, campaigns);

        var slots = QualificationResolver.Resolve(Rules(2), [source], [], []);

        slots.Select(s => s.ParticipantId).ShouldBe([Id(1), Id(4)]); // podium first, then the furthest phase, never the best campaign
    }

    [Fact]
    public void Best_between_competitions_use_normalized_campaigns_and_wait_for_every_competition()
    {
        var a = Source(100, Camp(1, 4, 12), Camp(2, 4, 9)); // runner-up: 75%
        var b = Source(200, Camp(3, 10, 30), Camp(4, 10, 20)); // runner-up: 66.7%
        var open = new CompetitionRanking(Id(300), "Chave C", false, [], new Dictionary<Guid, NormalizedCampaign>());

        var waiting = QualificationResolver.Resolve(Rules(1, 1), [a, b, open], [], []);
        waiting.Single(s => s.Kind == SlotKind.Best).Pending.ShouldNotBeNull();

        var slots = QualificationResolver.Resolve(Rules(1, 1), [a, b], [], []);
        slots.Single(s => s.Kind == SlotKind.Best).ParticipantId.ShouldBe(Id(2));
    }

    [Fact]
    public void Griffy_rating_can_pick_the_best_between_competitions()
    {
        var a = Source(100, Camp(1, 4, 12), Camp(2, 4, 9) with { Rating = 1490.5m }); // runner-up: 75%, lower rating
        var b = Source(200, Camp(3, 10, 30), Camp(4, 10, 20) with { Rating = 1530.25m }); // runner-up: 66.7%, higher rating

        var byRating = QualificationResolver.Resolve(Rules(1, 1) with { Criteria = [NormalizedCriterion.GriffyRating, NormalizedCriterion.PointsRate] }, [a, b], [], []);
        byRating.Single(s => s.Kind == SlotKind.Best).ParticipantId.ShouldBe(Id(4));

        var byCampaign = QualificationResolver.Resolve(Rules(1, 1), [a, b], [], []);
        byCampaign.Single(s => s.Kind == SlotKind.Best).ParticipantId.ShouldBe(Id(2));
    }

    [Fact]
    public void A_decline_passes_the_slot_to_the_next_of_the_same_competition()
    {
        var a = Source(100, Camp(1, 4, 12), Camp(2, 4, 9), Camp(5, 4, 3));
        var b = Source(200, Camp(3, 4, 12), Camp(4, 4, 10));

        var slots = QualificationResolver.Resolve(Rules(1), [a, b], [new FinalDeclineData(Id(1), "viagem")], []);
        slots[0].ParticipantId.ShouldBe(Id(2));
        slots[0].Substitute.ShouldBeTrue();

        // A declined best-of pick is replaced by the next of its own competition, not by the next best overall.
        var c = Source(200, Camp(3, 4, 12), Camp(4, 4, 10), Camp(6, 4, 1));
        var best = QualificationResolver.Resolve(Rules(1, 1), [a, c], [new FinalDeclineData(Id(4), "viagem")], []);
        var slot = best.Single(s => s.Kind == SlotKind.Best);
        slot.ParticipantId.ShouldBe(Id(6));
        slot.Substitute.ShouldBeTrue();
    }

    [Fact]
    public void A_tie_on_everything_waits_for_a_qualifier_match()
    {
        var a = Source(100, Camp(1, 4, 9, 6, 2), Camp(2, 4, 9, 6, 2));

        var waiting = QualificationResolver.Resolve(Rules(1), [a], [], []);
        waiting[0].ParticipantId.ShouldBeNull();
        waiting[0].Tied.ShouldBe([Id(1), Id(2)], ignoreOrder: true);

        var decided = QualificationResolver.Resolve(Rules(1), [a], [], [new PlayoffDecision([Id(2), Id(1)], Id(2))]);
        decided[0].ParticipantId.ShouldBe(Id(2));
    }

    [Fact]
    public void Invites_are_their_own_slots()
    {
        var a = Source(100, Camp(1, 4, 12), Camp(2, 4, 9));
        var slots = QualificationResolver.Resolve(Rules(1, 0, Id(50)), [a], [], []);
        slots[^1].ShouldBe(new FinalSlot(SlotKind.Invite, null, 1, Id(50), false, null, []), new SlotComparer());
    }

    [Fact]
    public void Rules_are_validated()
    {
        var v = new Validator();
        Rules(0, 0).Validate(v);
        v.HasErrors.ShouldBeTrue(); // a final without slots
        Rules(1, 1, Id(9)).Slots(3).ShouldBe(5);
        v = new Validator();
        (QualificationRules.Default with { PerCompetition = 1, BestOf = 2, Criteria = [NormalizedCriterion.PointsRate, NormalizedCriterion.PointsRate] }).Validate(v);
        v.HasErrors.ShouldBeTrue();
    }

    [Theory]
    [InlineData(ClubConflictRule.Mirror, new int[0])]
    [InlineData(ClubConflictRule.GeneralRedraw, new int[0])]
    [InlineData(ClubConflictRule.ConflictDraw, new[] { 1, 2 })]
    [InlineData(ClubConflictRule.CampaignPriority, new[] { 1 })]
    public void Club_conflict_modes(ClubConflictRule rule, int[] expected)
    {
        var club = Guid.NewGuid();
        var finalists = new List<(Guid, Guid?, NormalizedCampaign)>
        {
            (Id(1), club, Camp(1, 4, 6)),
            (Id(2), club, Camp(2, 10, 25)), // better campaign keeps the club under CampaignPriority
            (Id(3), Guid.NewGuid(), Camp(3, 4, 12)),
        };

        ClubConflicts.NeedNewClub(rule, finalists, Criteria).ShouldBe(expected.Select(Id), ignoreOrder: true);
    }

    private sealed class SlotComparer : IEqualityComparer<FinalSlot>
    {
        public bool Equals(FinalSlot? x, FinalSlot? y) => x is not null && y is not null && x.Kind == y.Kind && x.ParticipantId == y.ParticipantId && x.Number == y.Number;

        public int GetHashCode(FinalSlot obj) => obj.Number;
    }
}
