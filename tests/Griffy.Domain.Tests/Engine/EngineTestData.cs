using Griffy.Domain.Competition.Engine;

namespace Griffy.Domain.Tests.Engine;

internal static class T
{
    /// <summary>Deterministic ids whose ordering follows the number (P(1) &lt; P(2) …).</summary>
    public static Guid P(int n) => new($"00000000-0000-0000-0000-{n:D12}");

    public static MatchResult R(int home, int away, int homeGoals, int awayGoals) => new(P(home), P(away), homeGoals, awayGoals);

    public static Guid[] Ids(params int[] numbers) => numbers.Select(P).ToArray();

    public static ScoringRules Rules(params TieBreaker[] tieBreakers) =>
        ScoringRules.Default with { TieBreakers = tieBreakers };
}
