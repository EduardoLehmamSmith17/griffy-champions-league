using Griffy.Domain.Common;
using Griffy.Domain.Competition;
using Griffy.Domain.Competition.Engine;

namespace Griffy.Domain.Matches;

/// <summary>
/// Builds the first-stage fixtures of a division from the confirmed draw (groups) or the registrations (league),
/// using the pure round-robin engine. Deadlines: start date + round × days per round (when both are set).
/// The knockout stage is generated separately once the group stage ends (pending DP-22).
/// </summary>
public static class FixtureGenerator
{
    public static IReadOnlyList<Match> FirstStage(Season season, Division division)
    {
        var config = division.Config;
        DateOnly? Deadline(int round) =>
            season.StartDate is { } start && config.RoundDeadlineDays is { } days ? start.AddDays(round * days) : null;

        var matches = new List<Match>();
        if (config.HasGroups)
        {
            if (division.Groups.Count == 0)
            {
                throw new DomainValidationException("draw", "Confirme o sorteio oficial antes de gerar o calendário.");
            }

            foreach (var group in division.Groups)
            {
                foreach (var round in RoundRobin.Generate(group.ParticipantIds, config.HomeAndAway))
                {
                    matches.AddRange(round.Pairings.Select(p =>
                        Match.Schedule(season.Id, division.Id, MatchStage.Group, group.Name, round.Number, round.Leg, p.Home, p.Away, Deadline(round.Number))));
                }
            }
        }
        else if (config.Format == CompetitionFormat.League)
        {
            // Drawn order when the draw defined the fixtures (Ultimate Team, D13); otherwise the canonical order.
            var entrants = division.Groups.Count > 0
                ? division.Groups.SelectMany(g => g.ParticipantIds).ToList()
                : division.Registrations.Select(r => r.ParticipantId).OrderBy(id => id).ToList();
            foreach (var round in RoundRobin.Generate(entrants, config.HomeAndAway))
            {
                matches.AddRange(round.Pairings.Select(p =>
                    Match.Schedule(season.Id, division.Id, MatchStage.League, null, round.Number, round.Leg, p.Home, p.Away, Deadline(round.Number))));
            }
        }
        else
        {
            throw new DomainValidationException("format", "Mata-mata direto ainda não gera calendário: falta definir o cruzamento (decisão pendente).");
        }

        return matches;
    }
}
