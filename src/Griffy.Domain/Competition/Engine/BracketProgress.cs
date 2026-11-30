namespace Griffy.Domain.Competition.Engine;

/// <summary>
/// Official legs of one tie. <see cref="Complete"/> is true when every leg has an official result.
/// <see cref="DoubleDefeat"/>: a fixed result in any leg eliminates both players (DP-27).
/// </summary>
public sealed record TieLegs(IReadOnlyList<LegResult> Legs, bool Complete, Guid? ShootoutWinner, bool DoubleDefeat = false);

/// <summary>Current state of a tie: who plays it (when known) and, once decided, the winner and the loser.</summary>
public sealed record TieState(string TieId, Guid? Home, Guid? Away, Guid? Winner, Guid? Loser, bool DoubleDefeat = false)
{
    public bool Ready => Home is not null && Away is not null;

    public bool Decided => Winner is not null || DoubleDefeat;
}

/// <summary>
/// Pure knockout progression: resolves each slot (known participant, winner or loser of an earlier tie) from the
/// official legs. A tie is decided by aggregate goals, extra time included, or by the shootout (DP-05, DP-08).
/// DP-27: a double defeat eliminates both; the vacant place goes to the repechage tie (<see cref="RepechageId"/>)
/// between the two best losers of that round, or directly to the only other loser.
/// </summary>
public static class BracketProgress
{
    public const string ThirdPlaceSuffix = "3P";
    public const string ThirdPlaceId = "3P";
    public const string RepechagePrefix = "RP-";

    public static string RepechageId(string tieId) => $"{RepechagePrefix}{tieId}";

    public static bool IsThirdPlace(BracketTie tie) => tie.Id.EndsWith(ThirdPlaceSuffix, StringComparison.Ordinal);

    public static bool IsRepechage(BracketTie tie) => tie.Id.StartsWith(RepechagePrefix, StringComparison.Ordinal);

    public static IReadOnlyDictionary<string, TieState> Resolve(IReadOnlyList<BracketTie> ties, IReadOnlyDictionary<string, TieLegs> results)
    {
        var states = new Dictionary<string, TieState>();
        foreach (var round in ties.GroupBy(t => t.RoundOrder).OrderBy(g => g.Key))
        {
            // Regular ties first, then the repechages of this round, then the vacant places they fill.
            foreach (var tie in round.Where(t => !IsRepechage(t)).Concat(round.Where(IsRepechage)))
            {
                states[tie.Id] = Decide(tie, Slot(tie.Home, states), Slot(tie.Away, states), results.GetValueOrDefault(tie.Id));
            }

            foreach (var tie in round.Where(t => !IsRepechage(t)))
            {
                if (states[tie.Id].DoubleDefeat && states.TryGetValue(RepechageId(tie.Id), out var repechage))
                {
                    states[tie.Id] = states[tie.Id] with { Winner = repechage.Winner };
                }
            }
        }

        return states;
    }

    private static TieState Decide(BracketTie tie, Guid? home, Guid? away, TieLegs? legs)
    {
        // A tie with one side only (bye of a direct knockout, or a repechage with a single eligible loser): the place is given directly.
        if (home is not null && tie.Away.ParticipantId is null && tie.Away.WinnerOf is null && tie.Away.LoserOf is null)
        {
            return new TieState(tie.Id, home, null, home, null);
        }

        if (home is null || away is null || legs is null)
        {
            return new TieState(tie.Id, home, away, null, null);
        }

        if (legs.DoubleDefeat)
        {
            return new TieState(tie.Id, home, away, null, null, DoubleDefeat: true);
        }

        if (!legs.Complete || legs.Legs.Count != tie.Legs)
        {
            return new TieState(tie.Id, home, away, null, null);
        }

        var winner = TieOutcome.Winner(home.Value, away.Value, legs.Legs, legs.ShootoutWinner);
        return new TieState(tie.Id, home, away, winner, winner is null ? null : winner == home ? away : home);
    }

    private static Guid? Slot(TieSlot slot, Dictionary<string, TieState> states) =>
        slot.ParticipantId
        ?? (slot.WinnerOf is { } w && states.TryGetValue(w, out var ws) ? ws.Winner : null)
        ?? (slot.LoserOf is { } l && states.TryGetValue(l, out var ls) ? ls.Loser : null);

    /// <summary>The final (last round, not the third-place match nor a repechage).</summary>
    public static BracketTie? Final(IReadOnlyList<BracketTie> ties) =>
        ties.Where(t => !IsThirdPlace(t) && !IsRepechage(t)).OrderByDescending(t => t.RoundOrder).FirstOrDefault();

    public static BracketTie? ThirdPlace(IReadOnlyList<BracketTie> ties) => ties.LastOrDefault(IsThirdPlace);

    /// <summary>
    /// DP-27: repechage ties still missing for double defeats of rounds that are fully decided. Players are ranked by
    /// the seed they held in the bracket (lower = better campaign or better draw position).
    /// </summary>
    public static IReadOnlyList<BracketTie> MissingRepechages(IReadOnlyList<BracketTie> ties, IReadOnlyDictionary<string, TieState> states)
    {
        var created = new List<BracketTie>();
        foreach (var round in ties.Where(t => !IsRepechage(t) && !IsThirdPlace(t)).GroupBy(t => t.RoundOrder))
        {
            var list = round.ToList();
            if (!list.All(t => states.TryGetValue(t.Id, out var s) && (s.Winner is not null || s.DoubleDefeat)))
            {
                continue;
            }

            var losers = list
                .Where(t => states[t.Id] is { DoubleDefeat: false, Loser: not null })
                .Select(t => (Id: states[t.Id].Loser!.Value, Seed: states[t.Id].Loser == states[t.Id].Home ? t.Home.Seed : t.Away.Seed))
                .OrderBy(x => x.Seed)
                .ToList();
            var used = 0;
            foreach (var tie in list.Where(t => states[t.Id].DoubleDefeat && ties.All(x => x.Id != RepechageId(t.Id))))
            {
                var available = losers.Skip(used).Take(2).ToList();
                if (available.Count == 0)
                {
                    continue;
                }

                used += available.Count;
                var home = new TieSlot(available[0].Seed, available[0].Id, null, null);
                var away = available.Count > 1 ? new TieSlot(available[1].Seed, available[1].Id, null, null) : new TieSlot(int.MaxValue, null, null, null);
                created.Add(new BracketTie(RepechageId(tie.Id), $"{tie.RoundName} · repescagem", tie.RoundOrder, 1, home, away));
            }
        }

        return created;
    }
}
