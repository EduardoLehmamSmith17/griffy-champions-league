using Griffy.Domain.Catalog;
using Griffy.Domain.Common;
using Griffy.Domain.Participants;
using Shouldly;

namespace Griffy.Domain.Tests;

public sealed class CatalogRulesTests
{
    private static readonly DateOnly Collected = new(2026, 11, 28);

    [Theory]
    [InlineData(5, true)]
    [InlineData(45, true)]
    [InlineData(50, true)]
    [InlineData(0, false)]
    [InlineData(44, false)]
    [InlineData(55, false)]
    public void Stars_go_from_half_to_five_in_half_steps(int tenths, bool valid) =>
        ClubEdition.IsValidStars(tenths).ShouldBe(valid);

    [Fact]
    public void Club_edition_rejects_invalid_stars_and_ratings()
    {
        var ex = Should.Throw<DomainValidationException>(() =>
            ClubEdition.Create(Guid.NewGuid(), Guid.NewGuid(), new ClubEditionData(42, 120, null, null, null, "EA", Collected)));
        ex.Errors.Keys.ShouldBe(["stars", "attack"], ignoreOrder: true);
    }

    [Fact]
    public void A_platform_belongs_to_at_most_one_compatibility_group_per_version()
    {
        var version = GameVersion.Create("EA SPORTS FC 27", "FC 27", 2026, GameVersionStatus.Active);
        var ps5 = Guid.NewGuid();
        var xbox = Guid.NewGuid();
        var pc = Guid.NewGuid();

        Should.Throw<DomainValidationException>(() => version.ReplaceCompatibilityGroups(
        [
            ("Geração atual", [ps5, xbox]),
            ("PC", [ps5, pc]),
        ]));

        version.ReplaceCompatibilityGroups([("Geração atual", [ps5, xbox, pc])]);
        version.CompatibilityGroups.Single().PlatformIds.Count.ShouldBe(3);
    }

    [Fact]
    public void A_compatibility_group_needs_two_platforms()
    {
        var version = GameVersion.Create("EA SPORTS FC 27", "FC 27", 2026, GameVersionStatus.Active);
        Should.Throw<DomainValidationException>(() => version.ReplaceCompatibilityGroups([("Só PS5", [Guid.NewGuid()])]));
    }

    [Theory]
    [InlineData("#1e3a8a", "#1E3A8A")]
    [InlineData("  #FFFFFF ", "#FFFFFF")]
    [InlineData("red", null)]
    [InlineData("#FFF", null)]
    [InlineData("javascript:alert(1)", null)]
    public void Club_colors_must_be_hex(string input, string? expected) => Club.NormalizeColor(input).ShouldBe(expected);

    [Fact]
    public void Participant_rejects_duplicated_identity_and_control_characters()
    {
        var data = new ParticipantData(
            "Griffy\u0000", null, ParticipantStatus.Active, null, IsDemo: false, [],
            [new PlatformIdentityData(PlatformIdentityKind.Psn, "griffy", true), new PlatformIdentityData(PlatformIdentityKind.Psn, "GRIFFY", false)]);

        var ex = Should.Throw<DomainValidationException>(() => Participant.Create(data, Collected));
        ex.Errors.Keys.ShouldContain("displayName");
        ex.Errors.Keys.ShouldContain("identities[1].value");
    }

    [Fact]
    public void Participant_text_is_trimmed()
    {
        var participant = Participant.Create(
            new ParticipantData("  Edu  ", "  ", ParticipantStatus.Active, null, false, [], []), Collected);
        participant.DisplayName.ShouldBe("Edu");
        participant.FullName.ShouldBeNull();
    }
}
