namespace Griffy.Domain.Competition.Engine;

/// <summary>DP-05/DP-17 defaults: two-legged rounds, single-leg final, third-place match.</summary>
public sealed record KnockoutConfig(bool TwoLeggedRounds, bool SingleLegFinal, bool ThirdPlaceMatch)
{
    public static KnockoutConfig Default { get; } = new(TwoLeggedRounds: true, SingleLegFinal: true, ThirdPlaceMatch: true);
}

/// <summary>
/// A bracket position: a known participant (by seed), or the winner/loser of an earlier tie.
/// <see cref="Seed"/> is the best seed that can occupy the slot; it decides home advantage.
/// </summary>
public sealed record TieSlot(int Seed, Guid? ParticipantId, string? WinnerOf, string? LoserOf);

/// <summary>
/// One tie. <see cref="Home"/> is the better seed: it hosts the second leg in two-legged ties
/// (PRD §14: best campaign plays the second match at home) and the single match otherwise.
/// </summary>
public sealed record BracketTie(string Id, string RoundName, int RoundOrder, int Legs, TieSlot Home, TieSlot Away);

public sealed record Bracket(IReadOnlyList<BracketTie> Ties, IReadOnlyList<Guid> Byes);

/// <summary>
/// Knockout bracket from qualifiers ordered by campaign (index 0 = best). Standard seeding keeps top seeds apart
/// until the last rounds. DP-18: when the count is not a power of two, the best campaigns get byes and the others
/// play a preliminary round.
/// </summary>
public static class Knockout
{
    public static Bracket Build(IReadOnlyList<Guid> seeded, KnockoutConfig config)
    {
        if (seeded.Count < 2)
        {
            throw new ArgumentException("A knockout needs at least 2 qualifiers.", nameof(seeded));
        }

        if (seeded.Distinct().Count() != seeded.Count)
        {
            throw new ArgumentException("Qualifiers must be unique.", nameof(seeded));
        }

        var n = seeded.Count;
        var size = 1;
        while (size * 2 <= n)
        {
            size *= 2;
        }

        var ties = new List<BracketTie>();
        var byes = new List<Guid>();
        var slotForSeed = new Dictionary<int, TieSlot>();
        var directSeeds = n == size ? n : (2 * size) - n;

        for (var seed = 1; seed <= directSeeds; seed++)
        {
            slotForSeed[seed] = new TieSlot(seed, seeded[seed - 1], null, null);
            if (n != size)
            {
                byes.Add(seeded[seed - 1]);
            }
        }

        // Preliminary round: seed (directSeeds + k) hosts seed (n + 1 - k).
        var preliminaryTies = n - size;
        for (var k = 1; k <= preliminaryTies; k++)
        {
            var better = directSeeds + k;
            var worse = n + 1 - k;
            var id = $"P{k}";
            ties.Add(new BracketTie(id, "Fase preliminar", 0, config.TwoLeggedRounds ? 2 : 1,
                new TieSlot(better, seeded[better - 1], null, null),
                new TieSlot(worse, seeded[worse - 1], null, null)));
            slotForSeed[better] = new TieSlot(better, null, id, null);
        }

        // Main bracket in standard seeding order (1 v N, then winners meet top seeds as late as possible).
        var current = SeedOrder(size).Select(seed => slotForSeed[seed]).ToList();
        var roundOrder = 1;
        while (current.Count > 1)
        {
            var isFinal = current.Count == 2;
            var name = RoundName(current.Count);
            var legs = isFinal ? (config.SingleLegFinal ? 1 : 2) : (config.TwoLeggedRounds ? 2 : 1);
            var next = new List<TieSlot>();
            for (var i = 0; i < current.Count; i += 2)
            {
                var a = current[i];
                var b = current[i + 1];
                var (home, away) = a.Seed <= b.Seed ? (a, b) : (b, a);
                var id = $"R{roundOrder}-{(i / 2) + 1}";
                ties.Add(new BracketTie(id, name, roundOrder, legs, home, away));
                next.Add(new TieSlot(home.Seed, null, id, null));
            }

            if (current.Count == 4 && config.ThirdPlaceMatch)
            {
                var semis = ties.Where(t => t.RoundOrder == roundOrder).ToList();
                var bestLoser = Math.Min(semis[0].Away.Seed, semis[1].Away.Seed);
                var otherLoser = Math.Max(semis[0].Away.Seed, semis[1].Away.Seed);
                ties.Add(new BracketTie("3P", "Disputa de 3º lugar", roundOrder + 1, 1,
                    new TieSlot(bestLoser, null, null, semis[0].Away.Seed == bestLoser ? semis[0].Id : semis[1].Id),
                    new TieSlot(otherLoser, null, null, semis[0].Away.Seed == bestLoser ? semis[1].Id : semis[0].Id)));
            }

            current = next;
            roundOrder++;
        }

        return new Bracket(ties, byes);
    }

    /// <summary>Standard bracket order: [1,2] → [1,4,2,3] → [1,8,4,5,2,7,3,6] …</summary>
    public static IReadOnlyList<int> SeedOrder(int size)
    {
        var order = new List<int> { 1 };
        while (order.Count < size)
        {
            var count = order.Count * 2;
            order = order.SelectMany(seed => new[] { seed, count + 1 - seed }).ToList();
        }

        return order;
    }

    public static string RoundName(int participantsInRound) => participantsInRound switch
    {
        2 => "Final",
        4 => "Semifinal",
        8 => "Quartas de final",
        16 => "Oitavas de final",
        32 => "16 avos de final",
        _ => $"Fase de {participantsInRound}",
    };
}

public sealed record LegResult(Guid Home, Guid Away, int HomeGoals, int AwayGoals);

/// <summary>Outcome of a tie: decided by aggregate goals (extra time included) or by the shootout of the deciding match (DP-05).</summary>
public static class TieOutcome
{
    /// <returns>The winner, or null while the aggregate is level and no shootout winner was recorded.</returns>
    public static Guid? Winner(Guid a, Guid b, IReadOnlyList<LegResult> legs, Guid? shootoutWinner)
    {
        var goalsA = legs.Sum(l => l.Home == a ? l.HomeGoals : l.Away == a ? l.AwayGoals : 0);
        var goalsB = legs.Sum(l => l.Home == b ? l.HomeGoals : l.Away == b ? l.AwayGoals : 0);
        if (goalsA != goalsB)
        {
            return goalsA > goalsB ? a : b;
        }

        return shootoutWinner == a || shootoutWinner == b ? shootoutWinner : null;
    }
}
