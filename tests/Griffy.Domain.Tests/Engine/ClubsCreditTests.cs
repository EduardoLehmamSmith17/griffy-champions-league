using Griffy.Domain.Competition.Engine;
using Griffy.Domain.Honours;
using Shouldly;

namespace Griffy.Domain.Tests.Engine;

/// <summary>DP-31 (03/12/2026): Clubs titles and numbers go to each player who played, never to the team as a person.</summary>
public sealed class ClubsCreditTests
{
    private static readonly Guid TeamA = Guid.CreateVersion7();
    private static readonly Guid TeamB = Guid.CreateVersion7();
    private static readonly Guid Ana = Guid.CreateVersion7();
    private static readonly Guid Bia = Guid.CreateVersion7();
    private static readonly Guid Caio = Guid.CreateVersion7();

    [Fact]
    public void Each_player_receives_the_team_result_of_the_matches_they_played()
    {
        var first = new StatMatch(Guid.CreateVersion7(), TeamA, TeamB, 2, 0, DateTimeOffset.UnixEpoch, 3, 1, 0);
        var second = new StatMatch(Guid.CreateVersion7(), TeamB, TeamA, 1, 1, DateTimeOffset.UnixEpoch.AddDays(1), 3, 1, 0);
        TeamAppearance[] appearances =
        [
            new(Ana, TeamA, first.MatchId),
            new(Ana, TeamA, second.MatchId),
            new(Bia, TeamA, second.MatchId),
            new(Caio, TeamB, first.MatchId),
        ];

        var stats = StatsCalculator.Players(ClubsCredit.PlayerMatches([first, second], appearances)).ToDictionary(s => s.ParticipantId);
        (stats[Ana].Played, stats[Ana].Wins, stats[Ana].Draws, stats[Ana].Points).ShouldBe((2, 1, 1, 4));
        (stats[Bia].Played, stats[Bia].Draws).ShouldBe((1, 1));
        (stats[Caio].Played, stats[Caio].Losses, stats[Caio].GoalsAgainst).ShouldBe((1, 1, 2));
    }

    [Fact]
    public void Team_title_is_credited_once_to_each_player_who_played()
    {
        var title = new Honour(TeamA, "Liga · 1", "Única", 1, 5, false);
        var match = Guid.CreateVersion7();
        TeamAppearance[] appearances = [new(Ana, TeamA, match), new(Ana, TeamA, Guid.CreateVersion7()), new(Caio, TeamB, match)];

        var credited = ClubsCredit.Honours(title, appearances);
        credited.ShouldHaveSingleItem().ParticipantId.ShouldBe(Ana);
        credited[0].Weight.ShouldBe(5);
        ClubsCredit.Honours(title, []).ShouldBeEmpty(); // nobody played: the title stays only on the team podium
    }
}
