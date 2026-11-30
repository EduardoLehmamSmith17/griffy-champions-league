using Griffy.Domain.Common;

namespace Griffy.Domain.Competition.Engine;

/// <summary>Final standings of one group (rows in table order).</summary>
public sealed record GroupStanding(string Name, IReadOnlyList<StandingRow> Rows);

/// <summary>A qualifier: group, finishing position and the campaign used to order qualifiers of the same position.</summary>
public sealed record Qualifier(Guid ParticipantId, string Group, int Position);

/// <summary>
/// DP-22 "cruzado 1º x 2º": qualifiers are seeded by finishing position (all group winners first, then runners-up...)
/// and, inside the same position, by campaign (DP-16, points percentage). The standard bracket then pairs the best
/// winners with the weakest runners-up, the better seed hosting the deciding match; byes go to the best campaigns
/// (DP-18). Finally, first-round ties between players of the same group are swapped with another tie whenever
/// that removes the clash (1º A x 2º B, 1º B x 2º A).
/// </summary>
public static class KnockoutSeeding
{
    public static (Bracket Bracket, IReadOnlyList<Qualifier> Qualifiers) FromGroups(
        IReadOnlyList<GroupStanding> groups, int qualifiersPerGroup, int pointsWin, KnockoutConfig config)
    {
        if (groups.Count == 0)
        {
            throw new DomainValidationException("groups", "Não há grupos para formar o mata-mata.");
        }

        var qualifiers = new List<Qualifier>();
        var seeded = new List<Guid>();
        for (var position = 1; position <= qualifiersPerGroup; position++)
        {
            var tier = new List<(StandingRow Row, string Group)>();
            foreach (var group in groups)
            {
                if (group.Rows.Count < position)
                {
                    continue;
                }

                // A tie that decides who qualifies (or in which position) must be settled by the organizer first.
                var row = group.Rows[position - 1];
                if (row.UnresolvedTie)
                {
                    throw new DomainValidationException("standings",
                        $"Grupo {group.Name}: há empate sem critério na {position}ª posição. Resolva com a partida de desempate antes de gerar o mata-mata.");
                }

                tier.Add((row, group.Name));
            }

            var ranked = Campaign.Rank(
                tier.Select(t => new CampaignInput(t.Row.ParticipantId, t.Row.Played, t.Row.Points, t.Row.GoalDifference, t.Row.GoalsFor, t.Row.Wins)).ToList(),
                pointsWin);
            if (ranked.Any(r => r.UnresolvedTie))
            {
                throw new DomainValidationException("standings",
                    $"Campanhas idênticas entre os {position}º colocados: o organizador precisa definir a ordem (partida de desempate) antes do mata-mata.");
            }

            foreach (var rank in ranked)
            {
                var entry = tier.Single(t => t.Row.ParticipantId == rank.ParticipantId);
                qualifiers.Add(new Qualifier(rank.ParticipantId, entry.Group, position));
                seeded.Add(rank.ParticipantId);
            }
        }

        var bracket = Knockout.Build(seeded, config);
        var groupOf = qualifiers.ToDictionary(q => q.ParticipantId, q => q.Group);
        return (AvoidSameGroup(bracket, groupOf), qualifiers);
    }

    /// <summary>Swaps the away sides of first-round ties so that players of the same group do not meet, when possible.</summary>
    private static Bracket AvoidSameGroup(Bracket bracket, Dictionary<Guid, string> groupOf)
    {
        var ties = bracket.Ties.ToList();
        var first = ties
            .Select((t, i) => (Tie: t, Index: i))
            .Where(x => x.Tie.Home.ParticipantId is not null && x.Tie.Away.ParticipantId is not null)
            .Select(x => x.Index)
            .ToList();

        bool Clash(BracketTie t) => groupOf[t.Home.ParticipantId!.Value] == groupOf[t.Away.ParticipantId!.Value];

        foreach (var i in first)
        {
            if (!Clash(ties[i]))
            {
                continue;
            }

            foreach (var j in first.Where(j => j != i))
            {
                var a = ties[i] with { Away = ties[j].Away with { Seed = ties[i].Away.Seed } };
                var b = ties[j] with { Away = ties[i].Away with { Seed = ties[j].Away.Seed } };
                if (!Clash(a) && !Clash(b))
                {
                    ties[i] = a;
                    ties[j] = b;
                    break;
                }
            }
        }

        return bracket with { Ties = ties };
    }
}
