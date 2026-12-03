using Griffy.Domain.Common;
using Griffy.Domain.Competition;
using Griffy.Domain.Competition.Engine;
using Griffy.Domain.Matches;
using Shouldly;

namespace Griffy.Domain.Tests.Matches;

/// <summary>M3 (D16): match time, pending walkover and the short tournament grid.</summary>
public sealed class ScheduleTests
{
    private static readonly Guid A = Guid.CreateVersion7();
    private static readonly Guid B = Guid.CreateVersion7();
    private static readonly Guid C = Guid.CreateVersion7();
    private static readonly Guid D = Guid.CreateVersion7();

    private static Match NewMatch(Guid home, Guid away, int round = 1) =>
        Match.Schedule(Guid.CreateVersion7(), Guid.CreateVersion7(), MatchStage.League, null, round, 1, home, away, null);

    [Fact]
    public void Sao_paulo_local_time_converts_to_utc_minus_three()
    {
        var at = LeagueTime.FromLocal(new DateTime(2026, 12, 5, 20, 0, 0, DateTimeKind.Unspecified));
        at.UtcDateTime.ShouldBe(new DateTime(2026, 12, 5, 23, 0, 0, DateTimeKind.Utc));
        LeagueTime.ToLocal(at).ShouldBe(new DateTime(2026, 12, 5, 20, 0, 0));
    }

    [Fact]
    public void Walkover_is_pending_only_strictly_after_the_tolerance()
    {
        var match = NewMatch(A, B);
        var at = LeagueTime.FromLocal(new DateTime(2026, 12, 5, 20, 0, 0, DateTimeKind.Unspecified));
        match.ScheduleAt(at);

        match.IsWalkoverPending(at.AddMinutes(4).AddSeconds(59), 5).ShouldBeFalse();
        match.IsWalkoverPending(at.AddMinutes(5), 5).ShouldBeFalse(); // exact limit: still inside the tolerance
        match.IsWalkoverPending(at.AddMinutes(5).AddTicks(1), 5).ShouldBeTrue();
        match.IsWalkoverPending(at.AddMinutes(10).AddTicks(1), 10).ShouldBeTrue();
        NewMatch(A, B).IsWalkoverPending(at.AddDays(1), 5).ShouldBeFalse(); // no time, never pending
    }

    [Fact]
    public void Confirming_a_pending_walkover_records_an_audited_walkover()
    {
        var match = NewMatch(A, B);
        var at = LeagueTime.FromLocal(new DateTime(2026, 12, 5, 20, 0, 0, DateTimeKind.Unspecified));
        match.ScheduleAt(at);
        Should.Throw<DomainValidationException>(() => match.ConfirmPendingWalkover(A, ScoringRules.Default, 5, at.AddMinutes(5)));

        var e = match.ConfirmPendingWalkover(A, ScoringRules.Default, 5, at.AddMinutes(6));
        e.Type.ShouldBe(ResultEventType.Walkover);
        e.PublicReason.ShouldBe("Adversário não compareceu: partida marcada para 05/12 20:00, tolerância de 5 min.");
        match.IsWalkoverPending(at.AddHours(1), 5).ShouldBeFalse();
        Should.Throw<DomainValidationException>(() => match.ScheduleAt(at.AddDays(1))); // has a result now
    }

    private static readonly DateTimeOffset Start = LeagueTime.FromLocal(new DateTime(2026, 12, 5, 14, 0, 0, DateTimeKind.Unspecified));

    private static List<GridMatch> RoundRobin4() =>
    [
        new(Guid.CreateVersion7(), A, B, 1, 0), new(Guid.CreateVersion7(), C, D, 1, 1),
        new(Guid.CreateVersion7(), A, C, 2, 0), new(Guid.CreateVersion7(), B, D, 2, 1),
        new(Guid.CreateVersion7(), A, D, 3, 0), new(Guid.CreateVersion7(), B, C, 3, 1),
    ];

    [Fact]
    public void Feasible_grid_places_simultaneous_matches_without_double_booking()
    {
        var plan = ShortEventGrid.Build(RoundRobin4(), new GridSettings(Start, 20, 10, 2, Start.AddHours(3)), 10);

        plan.Slots.Count.ShouldBe(3);
        plan.Slots.ShouldAllBe(s => s.MatchIds.Count == 2);
        plan.Slots[1].Start.ShouldBe(Start.AddMinutes(30));
        plan.End.ShouldBe(Start.AddMinutes(80));
        plan.Fits.ShouldBeTrue();
        plan.Issues.ShouldBeEmpty();
        plan.Times.Count.ShouldBe(6);
    }

    [Fact]
    public void One_console_keeps_round_order_and_ends_later()
    {
        var matches = RoundRobin4();
        var plan = ShortEventGrid.Build(matches, new GridSettings(Start, 20, 0, 1, null), 10);
        plan.Slots.Count.ShouldBe(6);
        plan.Slots.SelectMany(s => s.MatchIds).ShouldBe(matches.Select(m => m.Id));
        plan.End.ShouldBe(Start.AddMinutes(120));
    }

    [Fact]
    public void Infeasible_grid_reports_period_end_and_next_day()
    {
        var late = ShortEventGrid.Build(RoundRobin4(), new GridSettings(Start, 20, 10, 1, Start.AddHours(2)), 10);
        late.Fits.ShouldBeFalse();
        late.Issues.ShouldContain(i => i.Contains("depois do limite", StringComparison.Ordinal));

        var night = LeagueTime.FromLocal(new DateTime(2026, 12, 5, 23, 0, 0, DateTimeKind.Unspecified));
        var nextDay = ShortEventGrid.Build(RoundRobin4(), new GridSettings(night, 20, 10, 1, null), 10);
        nextDay.Fits.ShouldBeFalse();
        nextDay.Issues.ShouldContain(i => i.StartsWith("Termina em outro dia", StringComparison.Ordinal));
    }

    [Fact]
    public void Grid_rejects_an_interval_above_the_championship_maximum()
    {
        Should.Throw<DomainValidationException>(() => ShortEventGrid.Build(RoundRobin4(), new GridSettings(Start, 20, 11, 1, null), 10));
        Should.Throw<DomainValidationException>(() => ShortEventGrid.Build([], new GridSettings(Start, 20, 5, 1, null), 10));
    }

    [Fact]
    public void Check_in_window_opens_before_kick_off_and_closes_after_the_tolerance()
    {
        var settings = new ScheduleSettings(ToleranceMinutes: 10, CheckInMinutes: 60);
        settings.CheckInOpen(Start, Start.AddMinutes(-61)).ShouldBeFalse();
        settings.CheckInOpen(Start, Start.AddMinutes(-60)).ShouldBeTrue();
        settings.CheckInOpen(Start, Start.AddMinutes(10)).ShouldBeTrue();
        settings.CheckInOpen(Start, Start.AddMinutes(11)).ShouldBeFalse();
        new ScheduleSettings(ToleranceMinutes: 10).CheckInOpen(Start, Start).ShouldBeFalse(); // check-in off
    }
}
