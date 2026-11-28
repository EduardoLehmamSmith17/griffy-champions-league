namespace Griffy.Domain.Competition.Engine;

public sealed record Pairing(Guid Home, Guid Away);

public sealed record FixtureRound(int Number, int Leg, IReadOnlyList<Pairing> Pairings, Guid? Bye);

/// <summary>
/// Round-robin fixtures by the circle method. Odd participant counts get one bye per round.
/// The second leg repeats the first with home and away swapped. Deterministic for a given input order.
/// </summary>
public static class RoundRobin
{
    public static IReadOnlyList<FixtureRound> Generate(IReadOnlyList<Guid> participants, bool homeAndAway)
    {
        if (participants.Count < 2)
        {
            throw new ArgumentException("A round robin needs at least 2 participants.", nameof(participants));
        }

        if (participants.Distinct().Count() != participants.Count)
        {
            throw new ArgumentException("Participants must be unique.", nameof(participants));
        }

        var slots = participants.Select(p => (Guid?)p).ToList();
        if (slots.Count % 2 == 1)
        {
            slots.Add(null);
        }

        var n = slots.Count;
        var rounds = new List<FixtureRound>();
        for (var round = 0; round < n - 1; round++)
        {
            var pairings = new List<Pairing>();
            Guid? bye = null;
            for (var i = 0; i < n / 2; i++)
            {
                var a = slots[i];
                var b = slots[n - 1 - i];
                if (a is null || b is null)
                {
                    bye = a ?? b;
                    continue;
                }

                // Alternate home/away so each participant hosts about half of its matches.
                var swap = i == 0 ? round % 2 == 1 : i % 2 == 1;
                pairings.Add(swap ? new Pairing(b.Value, a.Value) : new Pairing(a.Value, b.Value));
            }

            rounds.Add(new FixtureRound(round + 1, 1, pairings, bye));

            // Rotate every slot except the first.
            var last = slots[n - 1];
            slots.RemoveAt(n - 1);
            slots.Insert(1, last);
        }

        if (homeAndAway)
        {
            var firstLeg = rounds.ToList();
            rounds.AddRange(firstLeg.Select(r => new FixtureRound(
                r.Number + firstLeg.Count, 2, r.Pairings.Select(p => new Pairing(p.Away, p.Home)).ToList(), r.Bye)));
        }

        return rounds;
    }

    /// <summary>Number of matches without generating them: n(n-1)/2 per leg.</summary>
    public static int MatchCount(int participants, bool homeAndAway) =>
        participants < 2 ? 0 : participants * (participants - 1) / 2 * (homeAndAway ? 2 : 1);
}
