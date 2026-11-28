namespace Griffy.Domain.Competition.Engine;

public sealed record ClubCandidate(Guid ClubEditionId, int StarsTenths);

/// <summary>
/// DP-03 / PRD §6: clubs from the highest star band down, half a star at a time, until every participant can get one.
/// <see cref="Guaranteed"/> are whole bands that fit; when the cut-off band has more clubs than the remaining slots,
/// <see cref="CutoffSlots"/> clubs of <see cref="CutoffBand"/> are chosen by the verifiable draw.
/// </summary>
public sealed record ClubPool(
    IReadOnlyList<ClubCandidate> Guaranteed,
    IReadOnlyList<ClubCandidate> CutoffBand,
    int CutoffSlots,
    int? CutoffStarsTenths)
{
    public int Total => Guaranteed.Count + CutoffSlots;
}

public static class ClubPoolBuilder
{
    /// <returns>The pool, or null when the catalog does not have enough active clubs.</returns>
    public static ClubPool? Build(IEnumerable<ClubCandidate> candidates, int slots, int minimumStarsTenths = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(slots);
        var bands = candidates
            .Where(c => c.StarsTenths >= minimumStarsTenths)
            .GroupBy(c => c.StarsTenths)
            .OrderByDescending(g => g.Key)
            .Select(g => g.OrderBy(c => c.ClubEditionId).ToList())
            .ToList();

        var guaranteed = new List<ClubCandidate>();
        foreach (var band in bands)
        {
            var remaining = slots - guaranteed.Count;
            if (remaining == 0)
            {
                break;
            }

            if (band.Count <= remaining)
            {
                guaranteed.AddRange(band);
                continue;
            }

            return new ClubPool(guaranteed, band, remaining, band[0].StarsTenths);
        }

        return guaranteed.Count == slots ? new ClubPool(guaranteed, [], 0, null) : null;
    }
}
