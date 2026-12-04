using Griffy.Domain.Common;
using Griffy.Domain.Competition;
using Griffy.Domain.Competition.Engine;
using Griffy.Domain.Matches;
using Griffy.Domain.Teams;
using Shouldly;

namespace Griffy.Domain.Tests.Teams;

/// <summary>M4 (D14, D16): teams, squads and eligibility of Clubs players.</summary>
public sealed class RosterTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid TeamA = Guid.CreateVersion7();
    private static readonly Guid TeamB = Guid.CreateVersion7();

    private static Season ClubsSeason(ClubsRules? rules = null, EventType type = EventType.MultiDay)
    {
        var season = Season.Create(new SeasonData("Clubs", "1", Guid.CreateVersion7(), null, null, null, false, ScoringRules.Default, null,
            Modality: Modality.Clubs, EventType: type, ClubsRules: rules), Now);
        season.SetRegistrations(season.Divisions.Single().Id,
            [new RegistrationData(TeamA, Guid.CreateVersion7(), null), new RegistrationData(TeamB, Guid.CreateVersion7(), null)]);
        return season;
    }

    [Fact]
    public void Team_validates_short_name_and_colors()
    {
        var team = Team.Create(new TeamData("  Griffy FC ", "gfc", "#c9a45c", null, Guid.CreateVersion7(), false), Now);
        team.Name.ShouldBe("Griffy FC");
        team.ShortName.ShouldBe("GFC");
        Should.Throw<DomainValidationException>(() => Team.Create(new TeamData("Griffy", "G", "#C9A45C", null, Guid.CreateVersion7(), false), Now));
        Should.Throw<DomainValidationException>(() => Team.Create(new TeamData("Griffy", "GFC", "red", null, Guid.CreateVersion7(), false), Now));
    }

    [Fact]
    public void A_player_in_two_teams_of_the_same_championship_is_rejected()
    {
        var season = ClubsSeason();
        var player = Guid.CreateVersion7();
        var entries = new List<RosterEntry> { RosterRules.Add(season, ClubsRules.Default, [], TeamA, player, PlayerPosition.Forward, Now) };

        var ex = Should.Throw<DomainValidationException>(() => RosterRules.Add(season, ClubsRules.Default, entries, TeamB, player, PlayerPosition.Forward, Now));
        ex.Errors["participantId"].ShouldContain("R3: O jogador já está em outro time neste campeonato.");
        Should.Throw<DomainValidationException>(() => RosterRules.Add(season, ClubsRules.Default, entries, Guid.CreateVersion7(), Guid.CreateVersion7(), PlayerPosition.Forward, Now));
    }

    [Fact]
    public void A_player_who_left_can_join_another_team()
    {
        var season = ClubsSeason();
        var player = Guid.CreateVersion7();
        var first = RosterRules.Add(season, ClubsRules.Default, [], TeamA, player, PlayerPosition.Defender, Now);
        RosterRules.Remove(season, ClubsRules.Default, [first], first, Now.AddMinutes(1));
        RosterRules.Add(season, ClubsRules.Default, [first], TeamB, player, PlayerPosition.Defender, Now.AddMinutes(2)).TeamId.ShouldBe(TeamB);
    }

    [Fact]
    public void Freeze_issues_list_minimum_goalkeeper_and_captain()
    {
        var rules = new ClubsRules(MinOnField: null, MinRoster: 2, MaxRoster: 3, GoalkeeperRequired: true, TransferWindowStart: null, TransferWindowEnd: null);
        var season = ClubsSeason(rules);
        var e = RosterRules.Add(season, rules, [], TeamA, Guid.CreateVersion7(), PlayerPosition.Forward, Now);
        RosterRules.Issues("Time A", rules, [e]).Count.ShouldBe(3);

        var gk = RosterRules.Add(season, rules, [e], TeamA, Guid.CreateVersion7(), PlayerPosition.Goalkeeper, Now);
        RosterRules.Update([e, gk], gk, PlayerPosition.Goalkeeper, RosterRole.Captain);
        RosterRules.Issues("Time A", rules, [e, gk]).ShouldBeEmpty();

        RosterRules.Update([e, gk], e, PlayerPosition.Forward, RosterRole.Captain); // new captain replaces the old one
        gk.Role.ShouldBe(RosterRole.Player);
        Should.Throw<DomainValidationException>(() => RosterRules.Remove(season, rules, [e, gk], e, Now));
    }

    [Fact]
    public void After_the_freeze_changes_follow_the_transfer_window()
    {
        var rules = new ClubsRules(null, null, null, false, new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 12));
        var season = ClubsSeason(rules);
        RosterRules.EnsureCanChange(season, rules, Now); // before the freeze: free
        season.CloseRegistrationAndFreeze(Now);
        Should.Throw<DomainValidationException>(() => RosterRules.EnsureCanChange(season, rules, Now));
        var lastMinute = LeagueTime.FromLocal(new DateTime(2026, 12, 12, 23, 59, 0, DateTimeKind.Unspecified));
        RosterRules.EnsureCanChange(season, rules, lastMinute);
        Should.Throw<DomainValidationException>(() => RosterRules.EnsureCanChange(season, rules, lastMinute.AddMinutes(1)));
    }

    [Fact]
    public void Eligibility_respects_the_deadline_before_a_long_event_match()
    {
        var season = ClubsSeason();
        var kickOff = LeagueTime.FromLocal(new DateTime(2026, 12, 10, 20, 0, 0, DateTimeKind.Unspecified));
        var match = Match.Schedule(season.Id, season.Divisions.Single().Id, MatchStage.League, null, 1, 1, TeamA, TeamB, null);
        match.ScheduleAt(kickOff);

        var onTime = RosterRules.Add(season, ClubsRules.Default, [], TeamA, Guid.CreateVersion7(), PlayerPosition.Forward, kickOff.AddHours(-2));
        var late = RosterRules.Add(season, ClubsRules.Default, [], TeamA, Guid.CreateVersion7(), PlayerPosition.Forward, kickOff.AddHours(-2).AddTicks(1));
        RosterRules.IsEligible(onTime, match, EventType.MultiDay, season.Schedule, null).ShouldBeTrue(); // exact limit counts
        RosterRules.IsEligible(late, match, EventType.MultiDay, season.Schedule, null).ShouldBeFalse();

        RosterRules.Remove(season, ClubsRules.Default, [onTime, late], onTime, kickOff.AddMinutes(-1));
        RosterRules.IsEligible(onTime, match, EventType.MultiDay, season.Schedule, null).ShouldBeFalse(); // left before kick-off
    }

    [Fact]
    public void Eligibility_in_a_short_tournament_closes_at_the_event_start()
    {
        var season = ClubsSeason(type: EventType.ShortTournament);
        var start = LeagueTime.FromLocal(new DateTime(2026, 12, 10, 14, 0, 0, DateTimeKind.Unspecified));
        var match = Match.Schedule(season.Id, season.Divisions.Single().Id, MatchStage.League, null, 3, 1, TeamA, TeamB, null);
        match.ScheduleAt(start.AddHours(2));

        var atStart = RosterRules.Add(season, ClubsRules.Default, [], TeamA, Guid.CreateVersion7(), PlayerPosition.Midfielder, start);
        var afterStart = RosterRules.Add(season, ClubsRules.Default, [], TeamA, Guid.CreateVersion7(), PlayerPosition.Midfielder, start.AddMinutes(1));
        RosterRules.IsEligible(atStart, match, EventType.ShortTournament, season.Schedule, start).ShouldBeTrue();
        RosterRules.IsEligible(afterStart, match, EventType.ShortTournament, season.Schedule, start).ShouldBeFalse();
    }

    [Fact]
    public void Clubs_rules_are_validated_and_only_exist_in_clubs()
    {
        Should.Throw<DomainValidationException>(() => ClubsSeason(new ClubsRules(null, 5, 3, false, null, null)));
        Should.Throw<DomainValidationException>(() => ClubsSeason(new ClubsRules(null, null, null, false, new DateOnly(2026, 12, 1), null)));
        Should.Throw<DomainValidationException>(() => Season.Create(new SeasonData("Liga", "1", Guid.CreateVersion7(), null, null, null, false, ScoringRules.Default, null,
            ClubsRules: new ClubsRules(null, 5, null, false, null, null)), Now));
    }
}
