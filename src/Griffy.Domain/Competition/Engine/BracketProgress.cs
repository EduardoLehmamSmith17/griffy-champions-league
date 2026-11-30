namespace Griffy.Domain.Competition.Engine;

/// <summary>Official legs of one tie. <see cref="Complete"/> is true when every leg has an official result.</summary>
public sealed record TieLegs(IReadOnlyList<LegResult> Legs, bool Complete, Guid? ShootoutWinner);

/// <summary>Current state of a tie: who plays it (when known) and, once decided, the winner and the loser.</summary>
public sealed record TieState(string TieId, Guid? Home, Guid? Away, Guid? Winner, Guid? Loser)
{
    public bool Ready => Home is not null && Away is not null;
}

/// <summary>
/// Pure knockout progression: resolves each slot (known participant, winner or loser of an earlier tie) from the
/// official legs. A tie is decided by aggregate goals, extra time included, or by the shootout (DP-05, DP-08).
/// </summary>
public static class BracketProgress
{
    public static IReadOnlyDictionary<string, TieState> Resolve(IReadOnlyList<BracketTie> ties, IReadOnlyDictionary<string, TieLegs> results)
    {
        var states = new Dictionary<string, TieState>();
        foreach (var tie in ties.OrderBy(t => t.RoundOrder))
        {
            var home = Slot(tie.Home, states);
            var away = Slot(tie.Away, states);
            Guid? winner = null;
            Guid? loser = null;
            if (home is { } h && away is { } a && results.TryGetValue(tie.Id, out var legs) && legs.Complete && legs.Legs.Count == tie.Legs)
            {
                winner = TieOutcome.Winner(h, a, legs.Legs, legs.ShootoutWinner);
                loser = winner is null ? null : winner == h ? a : h;
            }

            states[tie.Id] = new TieState(tie.Id, home, away, winner, loser);
        }

        return states;
    }

    private static Guid? Slot(TieSlot slot, Dictionary<string, TieState> states) =>
        slot.ParticipantId
        ?? (slot.WinnerOf is { } w && states.TryGetValue(w, out var ws) ? ws.Winner : null)
        ?? (slot.LoserOf is { } l && states.TryGetValue(l, out var ls) ? ls.Loser : null);

    /// <summary>The final (last round, not the third-place match).</summary>
    public static BracketTie? Final(IReadOnlyList<BracketTie> ties) =>
        ties.Where(t => t.Id != ThirdPlaceId).OrderByDescending(t => t.RoundOrder).FirstOrDefault();

    public const string ThirdPlaceId = "3P";
}
