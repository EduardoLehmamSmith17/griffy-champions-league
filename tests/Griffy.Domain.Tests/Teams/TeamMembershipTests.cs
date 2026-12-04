using Griffy.Domain.Competition;
using Griffy.Domain.Competition.Engine;
using Griffy.Domain.Teams;
using Shouldly;

namespace Griffy.Domain.Tests.Teams;

/// <summary>Permanent Pro Clubs squads (decided on 03/12/2026): one team at a time, copied when the team registers.</summary>
public sealed class TeamMembershipTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid TeamA = Guid.CreateVersion7();
    private static readonly Guid TeamB = Guid.CreateVersion7();

    private static Season ClubsSeason(ClubsRules rules)
    {
        var season = Season.Create(new SeasonData("Clubs", "1", Guid.CreateVersion7(), null, null, null, false, ScoringRules.Default, null,
            Modality: Modality.Clubs, ClubsRules: rules), Now);
        season.SetRegistrations(season.Divisions.Single().Id,
            [new RegistrationData(TeamA, Guid.CreateVersion7(), null), new RegistrationData(TeamB, Guid.CreateVersion7(), null)]);
        return season;
    }

    [Fact]
    public void Player_may_belong_to_several_teams_and_sync_leaves_the_missing_ones()
    {
        var player = Guid.CreateVersion7();
        var first = TeamMembership.Join([], player, TeamA, PlayerPosition.Forward, Now).ShouldNotBeNull();

        TeamMembership.Join([first], player, TeamA, PlayerPosition.Midfielder, Now).ShouldBeNull();
        first.Position.ShouldBe(PlayerPosition.Midfielder);

        var second = TeamMembership.Join([first], player, TeamB, PlayerPosition.Forward, Now.AddDays(1)).ShouldNotBeNull();
        first.IsActive.ShouldBeTrue();
        second.TeamId.ShouldBe(TeamB);

        TeamMembership.Sync([first, second], player, [TeamB], PlayerPosition.Defender, Now.AddDays(2)).ShouldBeEmpty();
        first.IsActive.ShouldBeFalse();
        second.IsActive.ShouldBeTrue();
        second.Position.ShouldBe(PlayerPosition.Defender);

        var back = TeamMembership.Sync([first, second], player, [TeamA, TeamB], PlayerPosition.Defender, Now.AddDays(3)).ShouldHaveSingleItem();
        back.TeamId.ShouldBe(TeamA);

        TeamMembership.Sync([first, second, back], player, [], PlayerPosition.Defender, Now.AddDays(4)).ShouldBeEmpty();
        second.IsActive.ShouldBeFalse();
        back.IsActive.ShouldBeFalse();
    }

    [Fact]
    public void New_captain_replaces_the_previous_one()
    {
        var a = TeamMembership.Join([], Guid.CreateVersion7(), TeamA, PlayerPosition.Forward, Now)!;
        var b = TeamMembership.Join([], Guid.CreateVersion7(), TeamA, PlayerPosition.Defender, Now)!;
        TeamMembership.Update([a, b], a, PlayerPosition.Forward, RosterRole.Captain);
        TeamMembership.Update([a, b], b, PlayerPosition.Defender, RosterRole.Captain);

        a.Role.ShouldBe(RosterRole.Player);
        b.Role.ShouldBe(RosterRole.Captain);
    }

    [Fact]
    public void Registering_the_team_copies_its_squad_once()
    {
        var season = ClubsSeason(new ClubsRules(MaxRoster: 2));
        var captain = TeamMembership.Join([], Guid.CreateVersion7(), TeamA, PlayerPosition.Goalkeeper, Now.AddMinutes(5))!;
        var early = TeamMembership.Join([], Guid.CreateVersion7(), TeamA, PlayerPosition.Forward, Now)!;
        var late = TeamMembership.Join([], Guid.CreateVersion7(), TeamA, PlayerPosition.Defender, Now.AddMinutes(9))!;
        TeamMembership.Update([captain, early, late], captain, PlayerPosition.Goalkeeper, RosterRole.Captain);

        var seeded = TeamMembership.SeedRoster(season, season.ClubsRules!, [], TeamA, [captain, early, late], Now);

        seeded.Count.ShouldBe(2);
        seeded[0].ParticipantId.ShouldBe(captain.ParticipantId);
        seeded[0].Role.ShouldBe(RosterRole.Captain);
        seeded[1].ParticipantId.ShouldBe(early.ParticipantId);
        TeamMembership.SeedRoster(season, season.ClubsRules!, seeded, TeamA, [captain, early, late], Now).ShouldBeEmpty();
    }

    [Fact]
    public void Player_already_in_another_team_of_the_championship_is_skipped()
    {
        var season = ClubsSeason(new ClubsRules());
        var player = Guid.CreateVersion7();
        var inB = RosterRules.Add(season, season.ClubsRules!, [], TeamB, player, PlayerPosition.Forward, Now);
        var member = TeamMembership.Join([], player, TeamA, PlayerPosition.Forward, Now)!;

        TeamMembership.SeedRoster(season, season.ClubsRules!, [inB], TeamA, [member], Now).ShouldBeEmpty();
    }
}
