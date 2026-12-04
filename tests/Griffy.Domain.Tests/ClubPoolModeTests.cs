using Griffy.Domain.Common;
using Griffy.Domain.Competition;
using Shouldly;

namespace Griffy.Domain.Tests;

/// <summary>E3: star band of a competition in a tiered event (decided on 03/12/2026: short band goes down half a star).</summary>
public sealed class ClubPoolModeTests
{
    private static readonly Guid Club = Guid.NewGuid();

    [Fact]
    public void Tiered_band_caps_at_the_maximum_and_has_no_floor()
    {
        var config = DivisionConfig.Default with { MinimumStarsTenths = 45, MaximumStarsTenths = 45 };

        config.AllowsClubInPool(Club, 50, tiered: true).ShouldBeFalse();
        config.AllowsClubInPool(Club, 45, tiered: true).ShouldBeTrue();
        config.AllowsClubInPool(Club, 40, tiered: true).ShouldBeTrue();
        config.PoolFloor(tiered: true).ShouldBe(0);
    }

    [Fact]
    public void Separate_pool_keeps_the_minimum_as_a_hard_floor()
    {
        var config = DivisionConfig.Default with { MinimumStarsTenths = 45, MaximumStarsTenths = 50 };

        config.AllowsClubInPool(Club, 40, tiered: false).ShouldBeFalse();
        config.AllowsClubInPool(Club, 50, tiered: false).ShouldBeTrue();
        config.PoolFloor(tiered: false).ShouldBe(45);
    }

    [Fact]
    public void Maximum_below_the_minimum_is_rejected()
    {
        var v = new Validator();
        (DivisionConfig.Default with { MinimumStarsTenths = 45, MaximumStarsTenths = 40 }).Validate(v, "d");
        Should.Throw<DomainValidationException>(v.ThrowIfInvalid);
    }
}
