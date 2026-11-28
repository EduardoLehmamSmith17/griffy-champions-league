using Griffy.Domain.Competition.Engine;
using Shouldly;
using static Griffy.Domain.Tests.Engine.T;

namespace Griffy.Domain.Tests.Engine;

public sealed class GroupPlannerTests
{
    private static readonly Guid Ps5 = P(101);
    private static readonly Guid Xbox = P(102);
    private static readonly Guid Pc = P(103);
    private static readonly Guid Switch = P(104);
    private static readonly IReadOnlyCollection<Guid>[] Crossplay = [new[] { Ps5, Xbox, Pc }];

    private static List<Entrant> Entrants(int ps5, int xbox, int pc, int sw = 0)
    {
        var list = new List<Entrant>();
        var n = 1;
        foreach (var (platform, count) in new[] { (Ps5, ps5), (Xbox, xbox), (Pc, pc), (Switch, sw) })
        {
            for (var i = 0; i < count; i++)
            {
                list.Add(new Entrant(P(n++), platform));
            }
        }

        return list;
    }

    [Fact]
    public void Same_platform_creates_one_pool_per_platform()
    {
        var plan = GroupPlanner.Plan(Entrants(8, 4, 0), PlatformPolicy.SamePlatform, 4, Crossplay, []);

        plan.IsFeasible.ShouldBeTrue();
        plan.Pools.Count.ShouldBe(2);
        plan.Pools.Single(p => p.PlatformIds.Contains(Ps5)).GroupSizes.ShouldBe([4, 4]);
        plan.Pools.Single(p => p.PlatformIds.Contains(Xbox)).GroupSizes.ShouldBe([4]);
    }

    [Fact]
    public void A_lonely_platform_blocks_the_plan_instead_of_being_resolved_silently()
    {
        // D1 + DP-02: one PC player cannot form a group alone.
        var plan = GroupPlanner.Plan(Entrants(6, 4, 1), PlatformPolicy.SamePlatform, 4, Crossplay, []);

        plan.IsFeasible.ShouldBeFalse();
        plan.Issues.Single().ShouldBe(new PlanIssue(PlanIssueCode.InsufficientEntrants, [Pc]), new PlanIssueComparer());
    }

    [Fact]
    public void Authorized_merge_with_a_compatible_platform_makes_it_feasible()
    {
        var plan = GroupPlanner.Plan(Entrants(6, 4, 1), PlatformPolicy.SamePlatform, 4, Crossplay, [new[] { Xbox, Pc }]);

        plan.IsFeasible.ShouldBeTrue();
        plan.Pools.Single(p => p.PlatformIds.Contains(Pc)).ParticipantIds.Count.ShouldBe(5);
    }

    [Fact]
    public void Merges_outside_the_compatibility_group_are_rejected()
    {
        var plan = GroupPlanner.Plan(Entrants(4, 0, 0, 1), PlatformPolicy.SamePlatform, 4, Crossplay, [new[] { Ps5, Switch }]);

        plan.Issues.ShouldContain(i => i.Code == PlanIssueCode.MergeNotCompatible);
        plan.Issues.ShouldContain(i => i.Code == PlanIssueCode.InsufficientEntrants && i.PlatformIds.Contains(Switch));
    }

    [Fact]
    public void Compatible_policy_pools_the_whole_crossplay_group()
    {
        var plan = GroupPlanner.Plan(Entrants(3, 2, 1), PlatformPolicy.CompatiblePlatforms, 3, Crossplay, []);
        plan.Pools.Single().ParticipantIds.Count.ShouldBe(6);
        plan.Pools.Single().GroupSizes.ShouldBe([3, 3]);
    }

    [Fact]
    public void Free_policy_uses_a_single_pool_even_across_generations()
    {
        var plan = GroupPlanner.Plan(Entrants(2, 0, 0, 2), PlatformPolicy.Free, 4, Crossplay, []);
        plan.Pools.Single().ParticipantIds.Count.ShouldBe(4);
    }

    [Theory]
    [InlineData(8, 4, new[] { 4, 4 })]
    [InlineData(9, 4, new[] { 5, 4 })]
    [InlineData(10, 4, new[] { 4, 3, 3 })]
    [InlineData(5, 4, new[] { 5 })]
    [InlineData(3, 4, new[] { 3 })]
    [InlineData(2, 4, new[] { 2 })]
    [InlineData(7, 2, new[] { 3, 2, 2 })]
    public void Group_sizes_are_balanced_and_never_below_two(int entrants, int target, int[] expected) =>
        GroupPlanner.GroupSizes(entrants, target).ShouldBe(expected);

    [Fact]
    public void Group_size_below_two_is_invalid() =>
        GroupPlanner.Plan(Entrants(4, 0, 0), PlatformPolicy.SamePlatform, 1, Crossplay, []).Issues.Single().Code.ShouldBe(PlanIssueCode.InvalidGroupSize);

    private sealed class PlanIssueComparer : IEqualityComparer<PlanIssue>
    {
        public bool Equals(PlanIssue? x, PlanIssue? y) =>
            x is not null && y is not null && x.Code == y.Code && x.PlatformIds.SequenceEqual(y.PlatformIds);

        public int GetHashCode(PlanIssue obj) => obj.Code.GetHashCode();
    }
}

public sealed class ClubPoolTests
{
    private static List<ClubCandidate> Catalog() =>
    [
        new(P(1), 50), new(P(2), 50),
        new(P(3), 45), new(P(4), 45), new(P(5), 45),
        new(P(6), 40), new(P(7), 40), new(P(8), 40), new(P(9), 40), new(P(10), 40),
        new(P(11), 35),
    ];

    [Fact]
    public void Starts_at_five_stars_and_draws_inside_the_cutoff_band()
    {
        var pool = ClubPoolBuilder.Build(Catalog(), slots: 4)!;

        pool.Guaranteed.Select(c => c.ClubEditionId).ShouldBe(Ids(1, 2));
        pool.CutoffStarsTenths.ShouldBe(45);
        pool.CutoffBand.Count.ShouldBe(3);
        pool.CutoffSlots.ShouldBe(2);
        pool.Total.ShouldBe(4);
    }

    [Fact]
    public void Whole_bands_that_fit_need_no_draw()
    {
        var pool = ClubPoolBuilder.Build(Catalog(), slots: 5)!;
        pool.Guaranteed.Count.ShouldBe(5);
        pool.CutoffBand.ShouldBeEmpty();
        pool.CutoffStarsTenths.ShouldBeNull();
    }

    [Fact]
    public void Descends_half_a_star_at_a_time()
    {
        var pool = ClubPoolBuilder.Build(Catalog(), slots: 7)!;
        pool.Guaranteed.Select(c => c.StarsTenths).Distinct().ShouldBe([50, 45]);
        pool.CutoffStarsTenths.ShouldBe(40);
        pool.CutoffSlots.ShouldBe(2);
    }

    [Fact]
    public void Not_enough_clubs_returns_null() => ClubPoolBuilder.Build(Catalog(), slots: 12).ShouldBeNull();

    [Fact]
    public void Minimum_stars_filter_is_respected() => ClubPoolBuilder.Build(Catalog(), slots: 11, minimumStarsTenths: 40).ShouldBeNull();
}
