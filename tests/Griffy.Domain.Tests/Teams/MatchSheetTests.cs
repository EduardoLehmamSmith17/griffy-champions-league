using Griffy.Domain.Common;
using Griffy.Domain.Competition;
using Griffy.Domain.Competition.Engine;
using Griffy.Domain.Matches;
using Griffy.Domain.Teams;
using Shouldly;

namespace Griffy.Domain.Tests.Teams;

/// <summary>M5 (D17): Clubs match sheets and individual statistics.</summary>
public sealed class MatchSheetTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid TeamA = Guid.CreateVersion7();
    private static readonly Guid TeamB = Guid.CreateVersion7();

    private sealed record Fixture(Season Season, List<RosterEntry> Entries, Guid[] A, Guid[] B);

    private static Fixture Setup(bool statsOn = true, int? minOnField = null)
    {
        var rules = new ClubsRules(MinOnField: minOnField, IndividualStats: statsOn);
        var season = Season.Create(new SeasonData("Clubs", "1", Guid.CreateVersion7(), null, null, null, false, ScoringRules.Default, null,
            Modality: Modality.Clubs, ClubsRules: rules), Now);
        season.SetRegistrations(season.Divisions.Single().Id,
            [new RegistrationData(TeamA, Guid.CreateVersion7(), null), new RegistrationData(TeamB, Guid.CreateVersion7(), null)]);
        var entries = new List<RosterEntry>();
        Guid[] Squad(Guid team, params PlayerPosition[] positions) => positions.Select(p =>
        {
            var e = RosterRules.Add(season, rules, entries, team, Guid.CreateVersion7(), p, Now);
            entries.Add(e);
            return e.ParticipantId;
        }).ToArray();
        var a = Squad(TeamA, PlayerPosition.Goalkeeper, PlayerPosition.Defender, PlayerPosition.Forward);
        var b = Squad(TeamB, PlayerPosition.Goalkeeper, PlayerPosition.Midfielder, PlayerPosition.Forward);
        return new Fixture(season, entries, a, b);
    }

    private static Match Played(Fixture f, int home, int away, int minutes = 60)
    {
        var match = Match.Schedule(f.Season.Id, f.Season.Divisions.Single().Id, MatchStage.League, null, 1, 1, TeamA, TeamB, null);
        match.Confirm(home, away, null, null, Now.AddMinutes(minutes));
        return match;
    }

    /// <summary>2 x 1: A's forward scores twice (one assisted by the defender), B scores with an own goal by A's defender.</summary>
    private static SheetInput TwoOne(Fixture f, Guid? motm = null) => new(
        [
            new SheetLine(f.A[0], TeamA, Goalkeeper: true),
            new SheetLine(f.A[1], TeamA, Assists: 1),
            new SheetLine(f.A[2], TeamA, Goals: 2),
            new SheetLine(f.B[0], TeamB, Goalkeeper: true),
            new SheetLine(f.B[1], TeamB),
            new SheetLine(f.B[2], TeamB),
        ],
        HomeOwnGoals: 1,
        AwayOwnGoals: 0,
        ManOfTheMatchId: motm ?? f.A[2]);

    [Fact]
    public void Championship_with_stats_off_has_no_sheet()
    {
        var f = Setup(statsOn: false);
        var ex = Should.Throw<DomainValidationException>(() => SheetRules.Save(f.Season, Played(f, 2, 1), f.Entries, null, null, TwoOne(f), Now));
        ex.Errors.ShouldContainKey("individualStats");
        SheetRules.IsOn(f.Season).ShouldBeFalse();
    }

    [Fact]
    public void Sheet_goals_plus_own_goals_must_match_the_score()
    {
        var f = Setup();
        var sheet = SheetRules.Save(f.Season, Played(f, 2, 1), f.Entries, null, null, TwoOne(f), Now);
        sheet.Lines.Count.ShouldBe(6);

        var ex = Should.Throw<DomainValidationException>(() => SheetRules.Save(f.Season, Played(f, 2, 0), f.Entries, null, null, TwoOne(f), Now));
        ex.Errors.ShouldContainKey("away.goals"); // the own goal makes it 1 for the away side
        var noOwnGoal = TwoOne(f) with { HomeOwnGoals = 0 };
        Should.Throw<DomainValidationException>(() => SheetRules.Save(f.Season, Played(f, 2, 1), f.Entries, null, null, noOwnGoal, Now))
            .Errors.ShouldContainKey("away.goals");
    }

    [Fact]
    public void Lineup_rules_are_checked()
    {
        var f = Setup(minOnField: 3);
        var match = Played(f, 2, 1);
        var twoKeepers = TwoOne(f) with { Lines = [.. TwoOne(f).Lines.Select(l => l.TeamId == TeamB ? l with { Goalkeeper = true } : l)] };
        Should.Throw<DomainValidationException>(() => SheetRules.Save(f.Season, match, f.Entries, null, null, twoKeepers, Now)).Errors.ShouldContainKey("away.goalkeeper");

        var stranger = TwoOne(f) with { Lines = [.. TwoOne(f).Lines.Where(l => l.ParticipantId != f.B[1]), new SheetLine(Guid.CreateVersion7(), TeamB)] };
        Should.Throw<DomainValidationException>(() => SheetRules.Save(f.Season, match, f.Entries, null, null, stranger, Now)).Errors.ShouldContainKey("away.lines");

        var short3 = TwoOne(f) with { Lines = [.. TwoOne(f).Lines.Where(l => l.ParticipantId != f.B[1])] };
        Should.Throw<DomainValidationException>(() => SheetRules.Save(f.Season, match, f.Entries, null, null, short3, Now)).Errors.ShouldContainKey("away.lines");

        Should.Throw<DomainValidationException>(() => SheetRules.Save(f.Season, match, f.Entries, null, null, TwoOne(f, Guid.CreateVersion7()), Now))
            .Errors.ShouldContainKey("manOfTheMatchId");
        var tooManyAssists = TwoOne(f) with { Lines = [.. TwoOne(f).Lines.Select(l => l.ParticipantId == f.A[0] ? l with { Assists = 2 } : l)] };
        Should.Throw<DomainValidationException>(() => SheetRules.Save(f.Season, match, f.Entries, null, null, tooManyAssists, Now)).Errors.ShouldContainKey("home.assists");
    }

    [Fact]
    public void A_player_who_joined_after_the_result_cannot_be_in_the_sheet()
    {
        var f = Setup();
        var match = Played(f, 2, 1, minutes: 60);
        var late = RosterRules.Add(f.Season, f.Season.ClubsRules!, f.Entries, TeamB, Guid.CreateVersion7(), PlayerPosition.Defender, Now.AddMinutes(61));
        f.Entries.Add(late);
        var input = TwoOne(f) with { Lines = [.. TwoOne(f).Lines, new SheetLine(late.ParticipantId, TeamB)] };
        Should.Throw<DomainValidationException>(() => SheetRules.Save(f.Season, match, f.Entries, null, null, input, Now)).Errors.ShouldContainKey("away.lines");
    }

    [Fact]
    public void Walkover_and_voided_matches_have_no_sheet()
    {
        var f = Setup();
        var wo = Match.Schedule(f.Season.Id, f.Season.Divisions.Single().Id, MatchStage.League, null, 1, 1, TeamA, TeamB, null);
        wo.Walkover(TeamA, f.Season.Rules, "Não compareceu", Now);
        Should.Throw<DomainValidationException>(() => SheetRules.Save(f.Season, wo, f.Entries, null, null, TwoOne(f), Now)).Errors.ShouldContainKey("match");
    }

    [Fact]
    public void Rankings_follow_corrections_and_voids()
    {
        var f = Setup();
        var match = Played(f, 2, 1);
        var sheet = SheetRules.Save(f.Season, match, f.Entries, null, null, TwoOne(f), Now);
        var played = new Dictionary<Guid, int> { [TeamA] = 1, [TeamB] = 1 };
        var positions = f.Entries.ToDictionary(e => e.ParticipantId, e => e.Position);

        var summary = IndividualStatsCalculator.Calculate([(sheet, match)], played, positions);
        var scorer = summary.Players[0];
        scorer.ParticipantId.ShouldBe(f.A[2]);
        scorer.Goals.ShouldBe(2);
        scorer.ManOfTheMatch.ShouldBe(1);
        summary.Players.Sum(p => p.Goals).ShouldBe(2); // the own goal counts for nobody
        summary.Players.Single(p => p.ParticipantId == f.A[1]).Assists.ShouldBe(1);
        summary.Goalkeepers.Select(g => g.ParticipantId).ShouldBe([f.A[0], f.B[0]]); // A conceded 1, B conceded 2

        match.Correct(3, 1, null, "Placar digitado errado", null, Now.AddHours(2));
        SheetRules.IsConsistent(sheet, match).ShouldBeFalse();
        IndividualStatsCalculator.Calculate([(sheet, match)], played, positions).Players.ShouldBeEmpty();

        match.Correct(2, 1, null, "Volta ao placar certo", null, Now.AddHours(3));
        IndividualStatsCalculator.Calculate([(sheet, match)], played, positions).Players.ShouldNotBeEmpty();
        match.Void("Partida anulada", Now.AddHours(4));
        IndividualStatsCalculator.Calculate([(sheet, match)], played, positions).Players.ShouldBeEmpty();
    }

    [Fact]
    public void Goalkeeper_ranking_needs_half_of_the_team_matches()
    {
        var f = Setup();
        var match = Played(f, 2, 1);
        var sheet = SheetRules.Save(f.Season, match, f.Entries, null, null, TwoOne(f), Now);
        var positions = f.Entries.ToDictionary(e => e.ParticipantId, e => e.Position);

        var summary = IndividualStatsCalculator.Calculate([(sheet, match)], new Dictionary<Guid, int> { [TeamA] = 2, [TeamB] = 3 }, positions);
        summary.Goalkeepers.Select(g => g.ParticipantId).ShouldBe([f.A[0]]); // 1 of 2 qualifies, 1 of 3 does not
        summary.Goalkeepers[0].Average.ShouldBe(1m);
    }

    [Fact]
    public void Team_of_the_championship_is_suggested_by_position_and_validated()
    {
        var f = Setup();
        var match = Played(f, 2, 1);
        var sheet = SheetRules.Save(f.Season, match, f.Entries, null, null, TwoOne(f), Now);
        var positions = f.Entries.ToDictionary(e => e.ParticipantId, e => e.Position);
        var summary = IndividualStatsCalculator.Calculate([(sheet, match)], new Dictionary<Guid, int> { [TeamA] = 1, [TeamB] = 1 }, positions);

        summary.AllStars.Count(p => p.Position == PlayerPosition.Goalkeeper).ShouldBe(1);
        summary.AllStars.ShouldContain(new AllStarPick(f.A[0], PlayerPosition.Goalkeeper)); // best goalkeeper
        summary.AllStars.ShouldContain(new AllStarPick(f.A[2], PlayerPosition.Forward));
        summary.AllStars.Count(p => p.Position == PlayerPosition.Forward).ShouldBe(2);

        var squad = f.Entries.Select(e => e.ParticipantId).ToHashSet();
        Should.Throw<DomainValidationException>(() => IndividualStatsCalculator.ValidateSelection(
            [new AllStarPick(f.A[0], PlayerPosition.Goalkeeper), new AllStarPick(f.B[0], PlayerPosition.Goalkeeper)], squad));
        Should.Throw<DomainValidationException>(() => IndividualStatsCalculator.ValidateSelection([new AllStarPick(Guid.CreateVersion7(), PlayerPosition.Forward)], squad));
        IndividualStatsCalculator.ValidateSelection([new AllStarPick(f.B[2], PlayerPosition.Forward)], squad).Count.ShouldBe(1);
    }
}
