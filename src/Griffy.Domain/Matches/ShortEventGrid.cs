using System.Globalization;
using Griffy.Domain.Common;
using Griffy.Domain.Competition;

namespace Griffy.Domain.Matches;

/// <summary>A match to place in the grid. <see cref="Order"/> keeps the generated order inside a round.</summary>
public sealed record GridMatch(Guid Id, Guid HomeId, Guid AwayId, int Round, int Order);

/// <param name="Start">First kick-off.</param>
/// <param name="MatchMinutes">Estimated length of one match, including entering the room.</param>
/// <param name="IntervalMinutes">Break between two rounds of matches (at most the championship maximum).</param>
/// <param name="Simultaneous">Matches played at the same time (consoles or rooms available).</param>
/// <param name="PeriodEnd">Latest end the organizer accepts (optional).</param>
public sealed record GridSettings(DateTimeOffset Start, int MatchMinutes, int IntervalMinutes, int Simultaneous, DateTimeOffset? PeriodEnd);

public sealed record GridSlot(int Number, DateTimeOffset Start, DateTimeOffset End, IReadOnlyList<Guid> MatchIds);

/// <param name="Fits">The event ends on the same day (São Paulo) and before the period end, when there is one.</param>
public sealed record GridPlan(IReadOnlyList<GridSlot> Slots, DateTimeOffset End, bool Fits, IReadOnlyList<string> Issues)
{
    public IReadOnlyDictionary<Guid, DateTimeOffset> Times =>
        Slots.SelectMany(s => s.MatchIds.Select(id => (id, s.Start))).ToDictionary(x => x.id, x => x.Start);
}

/// <summary>
/// D16 short tournament grid: matches are placed in time slots of the same length, with up to
/// <see cref="GridSettings.Simultaneous"/> matches per slot. Nobody plays two matches in the same slot and every
/// competitor keeps the order of the rounds (a match never starts before the competitor's earlier matches).
/// Pure and deterministic: the same input always gives the same grid.
/// </summary>
public static class ShortEventGrid
{
    public static GridPlan Build(IReadOnlyList<GridMatch> matches, GridSettings settings, int maxIntervalMinutes)
    {
        var v = new Validator();
        v.Require(settings.MatchMinutes is >= 5 and <= 180, "matchMinutes", "Intervalo entre partidas deve ser de 5 a 180 minutos.");
        v.Require(settings.IntervalMinutes >= 0 && settings.IntervalMinutes <= maxIntervalMinutes, "intervalMinutes",
            $"No tiro curto o intervalo entre partidas é de no máximo {maxIntervalMinutes} min.");
        v.Require(settings.Simultaneous is >= 1 and <= 32, "simultaneous", "Jogos simultâneos devem ser de 1 a 32.");
        v.Require(settings.PeriodEnd is null || settings.PeriodEnd > settings.Start, "periodEnd", "O fim do período deve ser depois do início.");
        v.Require(matches.Count > 0, "matches", "Não há partidas sem resultado para colocar na grade.");
        v.ThrowIfInvalid();

        var pending = matches.OrderBy(m => m.Round).ThenBy(m => m.Order).ThenBy(m => m.Id).ToList();
        var slots = new List<GridSlot>();
        var start = settings.Start;
        while (pending.Count > 0)
        {
            var busy = new HashSet<Guid>();
            var taken = new List<GridMatch>();
            foreach (var match in pending)
            {
                var free = !busy.Contains(match.HomeId) && !busy.Contains(match.AwayId);
                if (free && taken.Count < settings.Simultaneous)
                {
                    taken.Add(match);
                }

                // Taken or not, both competitors are busy from here on: a later match of theirs waits for the next slot.
                busy.Add(match.HomeId);
                busy.Add(match.AwayId);
            }

            var end = start.AddMinutes(settings.MatchMinutes);
            slots.Add(new GridSlot(slots.Count + 1, start, end, [.. taken.Select(m => m.Id)]));
            pending.RemoveAll(taken.Contains);
            start = end.AddMinutes(settings.IntervalMinutes);
        }

        var finish = slots[^1].End;
        var issues = new List<string>();
        if (LeagueTime.ToLocal(finish).Date != LeagueTime.ToLocal(settings.Start).Date)
        {
            issues.Add("Termina em outro dia: o tiro curto começa e termina no mesmo dia.");
        }

        if (settings.PeriodEnd is { } limit && finish > limit)
        {
            issues.Add(string.Create(CultureInfo.InvariantCulture,
                $"Termina às {LeagueTime.ToLocal(finish):HH\\:mm}, depois do limite das {LeagueTime.ToLocal(limit):HH\\:mm}."));
        }

        return new GridPlan(slots, finish, issues.Count == 0, issues);
    }
}
