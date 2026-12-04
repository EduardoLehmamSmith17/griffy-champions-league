using Griffy.Domain.Competition;
using Griffy.Domain.Competition.Engine;
using Shouldly;

namespace Griffy.Domain.Tests;

/// <summary>MVP 3 E2 (D21, ADR-009): participation rules R2, R3 and R5, pure.</summary>
public sealed class ParticipationRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid A = Guid.CreateVersion7(), B = Guid.CreateVersion7(), C = Guid.CreateVersion7(), D = Guid.CreateVersion7(), E = Guid.CreateVersion7();

    private static Season Season(bool keepActive = false)
    {
        var season = Competition.Season.Create(new SeasonData("Liga", "1", Guid.CreateVersion7(), null, null, null, false, ScoringRules.Default, null,
            KeepActiveUntilFinished: keepActive), Now);
        var platform = Guid.CreateVersion7();
        season.SetRegistrations(season.Divisions[0].Id, new[] { A, B, C, D, E }.Select(p => new RegistrationData(p, platform, null)).ToList());
        return season;
    }

    private static List<SeasonMember> Members(Season season) =>
        season.Divisions[0].Registrations.Select(r => new SeasonMember(r.ParticipantId, r.ParticipantId)).ToList();

    [Fact]
    public void Without_a_knockout_nobody_is_eliminated_before_the_end()
    {
        var season = Season();
        ParticipationRules.Eliminated(season, _ => new Dictionary<string, TieState>()).ShouldBeEmpty();
        ParticipationRules.ActivePeople(season, Members(season), new HashSet<Guid>()).Count.ShouldBe(5);
    }

    [Fact]
    public void Non_qualified_and_losers_are_released_but_semifinal_losers_wait_for_the_third_place_match()
    {
        var season = Season();
        // A x B and C x D in the semifinals; E did not reach the knockout.
        season.Divisions[0].SetBracket([
            new BracketTie("S1-1", "Semifinal", 1, 1, new TieSlot(1, A, null, null), new TieSlot(4, B, null, null)),
            new BracketTie("S1-2", "Semifinal", 1, 1, new TieSlot(2, C, null, null), new TieSlot(3, D, null, null)),
            new BracketTie("F", "Final", 2, 1, new TieSlot(0, null, "S1-1", null), new TieSlot(0, null, "S1-2", null)),
            new BracketTie("3P", "3º lugar", 2, 1, new TieSlot(0, null, null, "S1-1"), new TieSlot(0, null, null, "S1-2")),
        ]);
        var states = new Dictionary<string, TieState>
        {
            ["S1-1"] = new("S1-1", A, B, A, B),
            ["S1-2"] = new("S1-2", C, D, C, D),
            ["F"] = new("F", A, C, null, null),
            ["3P"] = new("3P", B, D, null, null),
        };

        ParticipationRules.Eliminated(season, _ => states).ShouldBe([E], ignoreOrder: true);

        states["3P"] = new("3P", B, D, B, D);
        ParticipationRules.Eliminated(season, _ => states).ShouldBe([E, B, D], ignoreOrder: true);
    }

    [Fact]
    public void Eliminated_players_are_released_unless_the_championship_keeps_everyone_until_the_end()
    {
        var eliminated = new HashSet<Guid> { E };
        var free = Season();
        ParticipationRules.ActivePeople(free, Members(free), eliminated).ShouldNotContain(E);
        var kept = Season(keepActive: true);
        ParticipationRules.ActivePeople(kept, Members(kept), eliminated).ShouldContain(E);
    }

    [Fact]
    public void Archived_and_demo_championships_hold_nobody()
    {
        var season = Season();
        season.Archive(Now);
        ParticipationRules.Holds(season).ShouldBeFalse();
        ParticipationRules.ActivePeople(season, Members(season), new HashSet<Guid>()).ShouldBeEmpty();
    }

    [Fact]
    public void A_person_in_two_teams_of_the_same_championship_is_flagged()
    {
        var team1 = Guid.CreateVersion7();
        var team2 = Guid.CreateVersion7();
        ParticipationRules.Duplicated([new SeasonMember(A, team1), new SeasonMember(A, team2), new SeasonMember(B, team1)]).ShouldBe([A]);
        ParticipationRules.Duplicated([new SeasonMember(A, team1), new SeasonMember(B, team1)]).ShouldBeEmpty();
    }
}
