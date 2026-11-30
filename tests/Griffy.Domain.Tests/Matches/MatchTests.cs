using Griffy.Domain.Common;
using Griffy.Domain.Competition.Engine;
using Griffy.Domain.Matches;
using Shouldly;

namespace Griffy.Domain.Tests.Matches;

public sealed class MatchTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 22, 0, 0, TimeSpan.Zero);
    private static readonly Guid Home = Guid.CreateVersion7();
    private static readonly Guid Away = Guid.CreateVersion7();

    private static Match NewMatch() =>
        Match.Schedule(Guid.CreateVersion7(), Guid.CreateVersion7(), MatchStage.Group, "A", 1, 1, Home, Away, null);

    [Fact]
    public void Correction_appends_an_event_and_the_last_one_is_official()
    {
        var match = NewMatch();
        match.Confirm(1, 1, null, "lançado pelo print", Now);
        match.Correct(2, 1, null, "Placar lançado errado.", null, Now.AddMinutes(5));

        match.Events.Select(e => e.Type).ShouldBe([ResultEventType.Confirmed, ResultEventType.Corrected]);
        match.Events[0].HomeGoals.ShouldBe(1); // history is never rewritten
        match.OfficialResult.ShouldBe(new MatchResult(Home, Away, 2, 1));
    }

    [Fact]
    public void Confirm_twice_or_correct_without_result_is_rejected()
    {
        var match = NewMatch();
        Should.Throw<DomainValidationException>(() => match.Correct(1, 0, null, "Sem resultado ainda.", null, Now));
        match.Confirm(1, 0, null, null, Now);
        Should.Throw<DomainValidationException>(() => match.Confirm(2, 0, null, null, Now));
    }

    [Fact]
    public void Corrections_and_voids_require_a_public_reason()
    {
        var match = NewMatch();
        match.Confirm(1, 0, null, null, Now);
        Should.Throw<DomainValidationException>(() => match.Correct(2, 0, null, "", null, Now));
        Should.Throw<DomainValidationException>(() => match.Void("x", Now));
    }

    [Fact]
    public void Walkover_uses_the_frozen_rules_score_and_counts_as_official()
    {
        var match = NewMatch();
        match.Walkover(Away, ScoringRules.Default, "Mandante não compareceu no prazo.", Now);

        match.State.ShouldBe(MatchState.Walkover);
        match.OfficialResult.ShouldBe(new MatchResult(Home, Away, ScoringRules.Default.WalkoverLoserGoals, ScoringRules.Default.WalkoverWinnerGoals));
        Should.Throw<DomainValidationException>(() => match.Walkover(Guid.CreateVersion7(), ScoringRules.Default, "Jogador de fora da partida.", Now));
    }

    [Fact]
    public void Void_removes_the_official_result()
    {
        var match = NewMatch();
        match.Confirm(3, 0, null, null, Now);
        match.Void("Partida jogada com elenco errado.", Now);

        match.State.ShouldBe(MatchState.Voided);
        match.OfficialResult.ShouldBeNull();
        Should.Throw<DomainValidationException>(() => match.Void("Anular de novo.", Now));
    }

    [Fact]
    public void Shootout_only_in_level_knockout_ties_and_never_counts_as_goals()
    {
        Should.Throw<DomainValidationException>(() => NewMatch().Confirm(1, 1, Home, null, Now)); // group stage: no shootouts
        var match = Match.Schedule(Guid.CreateVersion7(), Guid.CreateVersion7(), MatchStage.Knockout, null, 1, 1, Home, Away, null, "F");
        Should.Throw<DomainValidationException>(() => match.Confirm(2, 1, Home, null, Now));
        Should.Throw<DomainValidationException>(() => match.Confirm(1, 1, Guid.CreateVersion7(), null, Now));

        match.Confirm(1, 1, Home, null, Now);
        match.OfficialResult.ShouldBe(new MatchResult(Home, Away, 1, 1)); // DP-08: draw for standings and career

        // Second leg 0x1 after a 1x0 first leg: level on aggregate, so the shootout is allowed.
        var secondLeg = Match.Schedule(Guid.CreateVersion7(), Guid.CreateVersion7(), MatchStage.Knockout, null, 1, 2, Home, Away, null, "R1-1");
        secondLeg.Confirm(0, 1, Away, null, Now, levelOnAggregate: true).ShootoutWinnerId.ShouldBe(Away);
    }

    [Fact]
    public void Score_limits_and_evidence_links_are_validated()
    {
        Should.Throw<DomainValidationException>(() => NewMatch().Confirm(-1, 0, null, null, Now));
        Should.Throw<DomainValidationException>(() => NewMatch().Confirm(100, 0, null, null, Now));
        Should.Throw<DomainValidationException>(() => MatchEvidence.Link(Guid.CreateVersion7(), "http://video.example/x", Now));
        Should.Throw<DomainValidationException>(() => MatchEvidence.Link(Guid.CreateVersion7(), "javascript:alert(1)", Now));
        MatchEvidence.Link(Guid.CreateVersion7(), "https://video.example/x", Now).ExpiresAt.ShouldBe(Now.AddYears(1));
    }
}
