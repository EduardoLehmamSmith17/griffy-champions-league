namespace Griffy.Domain.Competition.Engine;

/// <summary>Prize money of one division, in cents.</summary>
public sealed record Prize(int EntryFeeCents, int Entrants, int TotalCents, int ChampionCents, int RunnerUpCents, int AdministrationCents);

/// <summary>
/// Prize split (requested by the organizer on 02/12/2026): the entry fees of a division make the prize pool; the champion
/// gets 50%, the runner-up 30% and the administration 20%. Fixed in code for now. Cents that do not divide evenly go to
/// the administration, so the three parts always add up to the pool.
/// </summary>
public static class PrizeSplit
{
    public const int ChampionPercent = 50;
    public const int RunnerUpPercent = 30;
    public const int AdministrationPercent = 20;

    /// <returns>The prize, or null when the division has no entry fee.</returns>
    public static Prize? Calculate(int? entryFeeCents, int entrants)
    {
        if (entryFeeCents is not > 0)
        {
            return null;
        }

        ArgumentOutOfRangeException.ThrowIfNegative(entrants);
        var total = checked(entryFeeCents.Value * entrants);
        var champion = (int)((long)total * ChampionPercent / 100);
        var runnerUp = (int)((long)total * RunnerUpPercent / 100);
        return new Prize(entryFeeCents.Value, entrants, total, champion, runnerUp, total - champion - runnerUp);
    }
}
