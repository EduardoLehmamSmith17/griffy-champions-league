using Griffy.Domain.Common;
using Griffy.Domain.Competition;
using Shouldly;

namespace Griffy.Domain.Tests;

/// <summary>MVP 3 E1 (D20): the event kind is derived from its competitions, never stored.</summary>
public sealed class LeagueEventTests
{
    [Fact]
    public void Kind_follows_roles_and_modalities()
    {
        LeagueEvent.KindOf([(CompetitionRole.Main, Modality.RealClubs)]).ShouldBe(EventKind.Standalone);
        LeagueEvent.KindOf([(CompetitionRole.Parallel, Modality.RealClubs), (CompetitionRole.Parallel, Modality.RealClubs)])
            .ShouldBe(EventKind.ParallelIndependent);
        LeagueEvent.KindOf([(CompetitionRole.Parallel, Modality.RealClubs), (CompetitionRole.Final, Modality.RealClubs)])
            .ShouldBe(EventKind.ParallelWithFinal);
        LeagueEvent.KindOf([(CompetitionRole.Division, Modality.RealClubs), (CompetitionRole.Division, Modality.RealClubs)])
            .ShouldBe(EventKind.Divisions);
        LeagueEvent.KindOf([(CompetitionRole.Parallel, Modality.RealClubs), (CompetitionRole.Parallel, Modality.UltimateTeam)])
            .ShouldBe(EventKind.MixedModality);
    }

    [Fact]
    public void Name_is_required_and_archiving_is_reversible()
    {
        Should.Throw<DomainValidationException>(() => LeagueEvent.Create(" ", null, DateTimeOffset.UnixEpoch));
        var cup = LeagueEvent.Create("Griffy Cup", "  ", DateTimeOffset.UnixEpoch);
        cup.Description.ShouldBeNull();
        cup.Archive(DateTimeOffset.UnixEpoch);
        cup.IsArchived.ShouldBeTrue();
        cup.Restore();
        cup.IsArchived.ShouldBeFalse();
    }
}
