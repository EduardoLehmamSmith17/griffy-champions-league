namespace Griffy.Domain.Competition.Engine;

/// <summary>
/// DP-23: knockout without groups. Before the quarterfinals every round has a new verifiable draw; once 8 or fewer
/// players remain (or the championship starts there), one draw defines the bracket up to the final. Extra places
/// become byes, decided by the draw order (the first drawn get the bye).
/// </summary>
public static class KnockoutStages
{
    public const int FixedBracketSize = 8;

    /// <summary>
    /// Ties of one stage, from the drawn order. Ids are prefixed ("S1-R1-1") so stages never clash; round order
    /// continues after the previous stage.
    /// </summary>
    public static (IReadOnlyList<BracketTie> Ties, IReadOnlyList<Guid> Byes) Stage(IReadOnlyList<Guid> drawnOrder, KnockoutConfig config, int stage, int roundBase)
    {
        var full = drawnOrder.Count <= FixedBracketSize;
        // Partial stages keep the third-place match out (it only exists in the fixed bracket).
        var bracket = Knockout.Build(drawnOrder, full ? config : config with { ThirdPlaceMatch = false });
        var first = bracket.Ties.Min(t => t.RoundOrder);
        var ties = full ? bracket.Ties.ToList() : bracket.Ties.Where(t => t.RoundOrder == first).ToList();
        var playing = ties.SelectMany(t => new[] { t.Home.ParticipantId, t.Away.ParticipantId }).OfType<Guid>().ToHashSet();
        var byes = full ? [] : drawnOrder.Where(id => !playing.Contains(id)).ToList();
        var prefix = $"S{stage}-";

        string? Rename(string? id) => id is null ? null : prefix + id;
        TieSlot Slot(TieSlot s) => s with { WinnerOf = Rename(s.WinnerOf), LoserOf = Rename(s.LoserOf) };

        var renamed = ties.Select(t => t with
        {
            Id = prefix + t.Id,
            RoundOrder = t.RoundOrder - first + roundBase,
            Home = Slot(t.Home),
            Away = Slot(t.Away),
        }).ToList();
        return (renamed, byes);
    }

    /// <summary>True when the stage is the last one (fixed bracket up to the final).</summary>
    public static bool IsFixed(int players) => players <= FixedBracketSize;
}
