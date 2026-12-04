using Griffy.Domain.Common;
using Griffy.Domain.Competition;
using Griffy.Domain.Competition.Engine;
using Shouldly;

namespace Griffy.Domain.Tests;

/// <summary>MVP 2 (D12, D13, ADR-006): modality and competitor foundation.</summary>
public sealed class ModalityTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);

    private static SeasonData Data(Modality modality, SquadRules? rules = null) =>
        new("Liga", "1", Guid.CreateVersion7(), null, null, null, false, ScoringRules.Default, null, Modality: modality, SquadRules: rules);

    [Fact]
    public void Existing_championships_are_real_clubs_and_compete_as_players()
    {
        var season = Season.Create(Data(Modality.RealClubs), Now);
        season.Modality.ShouldBe(Modality.RealClubs);
        season.CompetitorKind.ShouldBe(CompetitorKind.Participant);
        Modality.UltimateTeam.CompetitorKind().ShouldBe(CompetitorKind.Participant);
        Modality.Clubs.CompetitorKind().ShouldBe(CompetitorKind.Team);
    }

    [Fact]
    public void Unknown_modalities_are_rejected_and_clubs_is_accepted_since_m4()
    {
        Season.Create(Data(Modality.Clubs), Now).ClubsRules.ShouldBe(Griffy.Domain.Teams.ClubsRules.Default);
        Should.Throw<DomainValidationException>(() => Season.Create(Data((Modality)7), Now));
    }

    [Fact]
    public void Squad_rules_are_trimmed_and_empty_rules_mean_no_restriction()
    {
        var season = Season.Create(Data(Modality.UltimateTeam, new SquadRules(Rarity: "  Ouro  ")), Now);
        season.SquadRules!.Rarity.ShouldBe("Ouro");
        Season.Create(Data(Modality.UltimateTeam, new SquadRules(League: " ")), Now).SquadRules.ShouldBeNull();
        Should.Throw<DomainValidationException>(() => Season.Create(Data(Modality.UltimateTeam, new SquadRules(AboveOverall: 88)), Now));
    }

    [Fact]
    public void Ultimate_team_registrations_never_carry_a_catalog_club()
    {
        var season = Season.Create(Data(Modality.UltimateTeam), Now);
        var division = season.Divisions.Single().Id;
        Should.Throw<DomainValidationException>(() =>
            season.SetRegistrations(division, [new RegistrationData(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7())]));
    }

    [Fact]
    public void Ultimate_team_snapshot_freezes_the_modality_and_squad_rules()
    {
        var season = Season.Create(Data(Modality.UltimateTeam, new SquadRules(MaxSquadOverall: 85)), Now);
        var division = season.Divisions.Single().Id;
        season.SetRegistrations(division, [new RegistrationData(Guid.CreateVersion7(), Guid.CreateVersion7(), null), new RegistrationData(Guid.CreateVersion7(), Guid.CreateVersion7(), null)]);
        season.CloseRegistrationAndFreeze(Now);
        season.FrozenConfig!.ShouldContain("\"modality\":\"UltimateTeam\"");
        season.FrozenConfig!.ShouldContain("\"maxSquadOverall\":85");
    }
}
