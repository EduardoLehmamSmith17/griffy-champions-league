using Griffy.Domain.Competition;
using Griffy.Domain.Competition.Engine;
using Shouldly;

namespace Griffy.Domain.Tests.Engine;

public sealed class PrizeSplitTests
{
    [Fact]
    public void Eight_players_at_ten_reais_split_fifty_thirty_twenty()
    {
        var prize = PrizeSplit.Calculate(1000, 8)!;

        prize.TotalCents.ShouldBe(8000);
        prize.ChampionCents.ShouldBe(4000);
        prize.RunnerUpCents.ShouldBe(2400);
        prize.AdministrationCents.ShouldBe(1600);
    }

    [Fact]
    public void Leftover_cents_go_to_the_administration_and_parts_add_up()
    {
        var prize = PrizeSplit.Calculate(333, 7)!;

        (prize.ChampionCents + prize.RunnerUpCents + prize.AdministrationCents).ShouldBe(prize.TotalCents);
        prize.ChampionCents.ShouldBe(1165);
        prize.RunnerUpCents.ShouldBe(699);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    public void No_fee_means_no_prize(int? fee) => PrizeSplit.Calculate(fee, 8).ShouldBeNull();

    [Fact]
    public void Club_selection_limits_the_draw_on_top_of_the_minimum_stars()
    {
        var chosen = Guid.NewGuid();
        var config = DivisionConfig.Default with { MinimumStarsTenths = 45, ClubPool = [chosen] };

        config.AllowsClub(chosen, 50).ShouldBeTrue();
        config.AllowsClub(Guid.NewGuid(), 50).ShouldBeFalse();
        config.AllowsClub(chosen, 40).ShouldBeFalse();
        (DivisionConfig.Default with { MinimumStarsTenths = 45 }).AllowsClub(Guid.NewGuid(), 45).ShouldBeTrue();
    }
}
