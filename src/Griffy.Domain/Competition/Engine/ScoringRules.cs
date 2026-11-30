using Griffy.Domain.Common;

namespace Griffy.Domain.Competition.Engine;

/// <summary>Tie-breaking criteria, applied in the order configured for the championship (D5: engine parameters).</summary>
public enum TieBreaker
{
    Points = 0,
    GoalDifference = 1,
    GoalsFor = 2,

    /// <summary>DP-06: mini-league among the tied participants only (points, goal difference, goals for), re-applied while it separates.</summary>
    HeadToHead = 3,
    Wins = 4,

    /// <summary>Not a calculation: flags the tie as unresolved so the organizer schedules a play-off match.</summary>
    PlayoffMatch = 5,
}

/// <summary>Scoring and tie-break rules of a championship. Frozen with the season when registrations close.</summary>
public sealed record ScoringRules(
    int PointsWin,
    int PointsDraw,
    int PointsLoss,
    IReadOnlyList<TieBreaker> TieBreakers,
    int WalkoverWinnerGoals,
    int WalkoverLoserGoals)
{
    /// <summary>Initial regulation (PRD §14 + DP-06): 3/1/0; points, goal difference, goals for, head-to-head, wins, play-off; walkover 1×0.</summary>
    public static ScoringRules Default { get; } = new(
        3, 1, 0,
        [TieBreaker.Points, TieBreaker.GoalDifference, TieBreaker.GoalsFor, TieBreaker.HeadToHead, TieBreaker.Wins, TieBreaker.PlayoffMatch],
        1, 0);

    public void Validate()
    {
        var v = new Validator();
        v.Require(PointsLoss >= 0, "pointsLoss", "Pontos por derrota não podem ser negativos.");
        v.Require(PointsDraw >= PointsLoss, "pointsDraw", "Empate deve valer pelo menos o mesmo que derrota.");
        v.Require(PointsWin > PointsDraw, "pointsWin", "Vitória deve valer mais que empate.");
        v.Require(PointsWin <= 10, "pointsWin", "Vitória pode valer no máximo 10 pontos.");
        v.Require(TieBreakers.Count > 0 && TieBreakers[0] == TieBreaker.Points, "tieBreakers", "O primeiro critério deve ser pontos.");
        v.Require(TieBreakers.Distinct().Count() == TieBreakers.Count, "tieBreakers", "Critério de desempate repetido.");
        v.Require(TieBreakers.All(Enum.IsDefined), "tieBreakers", "Critério de desempate inválido.");
        var playoff = TieBreakers.ToList().IndexOf(TieBreaker.PlayoffMatch);
        v.Require(playoff < 0 || playoff == TieBreakers.Count - 1, "tieBreakers", "Partida de desempate só pode ser o último critério.");
        v.Require(WalkoverWinnerGoals > WalkoverLoserGoals && WalkoverLoserGoals >= 0 && WalkoverWinnerGoals <= 10, "walkover", "Placar de WO inválido.");
        v.ThrowIfInvalid();
    }
}

/// <summary>An official result already confirmed (or walkover) — the only input the engine accepts.</summary>
/// <param name="BothLose">
/// Punishment for a fixed result (decided on 30/11/2026): both players lose 0 x 3 (no points, 3 goals conceded each).
/// </param>
public sealed record MatchResult(Guid Home, Guid Away, int HomeGoals, int AwayGoals, bool BothLose = false)
{
    /// <summary>Goals conceded by each side in a double defeat.</summary>
    public const int DoubleDefeatGoals = 3;
}
