using Griffy.Domain.Common;
using Griffy.Domain.Competition.Engine;
using Griffy.Domain.Matches;
using Shouldly;

namespace Griffy.Domain.Tests.Engine;

/// <summary>Punishments decided on 30/11/2026: fixed result = double defeat 0 x 3 and −3 points each; anti-game = loss 1 x 0.</summary>
public sealed class PunishmentTests
{
    private static readonly Guid A = new("00000000-0000-0000-0000-00000000000a");
    private static readonly Guid B = new("00000000-0000-0000-0000-00000000000b");
    private static readonly Guid C = new("00000000-0000-0000-0000-00000000000c");
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 20, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Double_defeat_counts_as_a_loss_conceding_three_for_both_and_penalties_lower_the_points()
    {
        var results = new[] { new MatchResult(A, B, 0, 0, BothLose: true), new MatchResult(A, C, 1, 0) };
        var table = StandingsCalculator.Calculate([A, B, C], results, ScoringRules.Default, new Dictionary<Guid, int> { [A] = 3, [B] = 3 });

        var a = table.Single(r => r.ParticipantId == A);
        (a.Played, a.Wins, a.Losses, a.GoalsFor, a.GoalsAgainst).ShouldBe((2, 1, 1, 1, 3));
        a.Points.ShouldBe(0); // 3 for the win − 3 penalty
        a.PenaltyPoints.ShouldBe(3);
        var b = table.Single(r => r.ParticipantId == B);
        (b.Losses, b.GoalsAgainst, b.Points).ShouldBe((1, 3, -3));
        table[0].ParticipantId.ShouldBe(C);
    }

    [Fact]
    public void Stats_treat_the_double_defeat_as_a_loss_but_never_as_a_biggest_defeat()
    {
        var stats = StatsCalculator.Players([new StatMatch(Guid.CreateVersion7(), A, B, 0, 0, Now, 3, 1, 0, BothLose: true)]);
        var a = stats.Single(s => s.ParticipantId == A);
        (a.Losses, a.GoalsAgainst).ShouldBe((1, 3));
        a.BiggestLoss.ShouldBeNull();
    }

    [Fact]
    public void Match_punishments_record_public_events()
    {
        var group = Match.Schedule(Guid.CreateVersion7(), Guid.CreateVersion7(), MatchStage.Group, "A", 1, 1, A, B, null);
        group.DoubleDefeat("Resultado combinado comprovado.", Now);
        group.State.ShouldBe(MatchState.DoubleDefeat);
        group.OfficialResult!.BothLose.ShouldBeTrue();

        var other = Match.Schedule(Guid.CreateVersion7(), Guid.CreateVersion7(), MatchStage.Group, "A", 1, 1, A, B, null);
        other.Forfeit(A, "Segurou o resultado, gravação anexada.", Now);
        other.OfficialResult.ShouldBe(new MatchResult(A, B, 0, 1));

        var knockout = Match.Schedule(Guid.CreateVersion7(), Guid.CreateVersion7(), MatchStage.Knockout, null, 1, 1, A, B, null, "F");
        knockout.DoubleDefeat("Combinação no mata-mata.", Now).Type.ShouldBe(ResultEventType.DoubleDefeat); // DP-27: both eliminated
        Should.Throw<DomainValidationException>(() => other.Forfeit(C, "Jogador de fora da partida.", Now));
    }
}
