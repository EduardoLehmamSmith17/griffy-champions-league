using Griffy.Domain.Common;

namespace Griffy.Domain.Competition;

/// <summary>E4: campaign criteria comparable between competitions of different sizes (never absolute numbers).</summary>
public enum NormalizedCriterion
{
    /// <summary>Points won / points possible (matches × points for a win).</summary>
    PointsRate = 0,

    GoalDifferencePerMatch = 1,

    GoalsForPerMatch = 2,

    /// <summary>E6 (DP-52): current Griffy Rating of the category when the rankings are built (higher is better).</summary>
    GriffyRating = 3,
}

/// <summary>D23/E4: what happens when two finalists bring the same club (Real Clubs only).</summary>
public enum ClubConflictRule
{
    /// <summary>Each one keeps the club (alternative kit).</summary>
    Mirror = 0,

    /// <summary>The best campaign keeps it; the others draw a new club with the same stars.</summary>
    CampaignPriority = 1,

    /// <summary>Only the players in conflict draw a new club with the same stars.</summary>
    ConflictDraw = 2,

    /// <summary>Every finalist draws again (the normal star-pool draw of the final).</summary>
    GeneralRedraw = 3,
}

/// <summary>
/// E4: how a final is fed by the other competitions of its event. Slots: the top <see cref="PerCompetition"/> of each
/// competition, then the best <see cref="BestOf"/> of the rest between competitions by <see cref="Criteria"/>, then the
/// organizer's invites (always shown as such).
/// </summary>
public sealed record QualificationRules(
    int PerCompetition,
    int BestOf,
    IReadOnlyList<NormalizedCriterion> Criteria,
    ClubConflictRule ClubConflict,
    IReadOnlyList<Guid> Invites)
{
    public const int MaxSlots = 64;

    public static QualificationRules Default { get; } = new(1, 0,
        [NormalizedCriterion.PointsRate, NormalizedCriterion.GoalDifferencePerMatch, NormalizedCriterion.GoalsForPerMatch],
        ClubConflictRule.ConflictDraw, []);

    /// <summary>Slots of a final fed by <paramref name="sources"/> competitions.</summary>
    public int Slots(int sources) => (PerCompetition * sources) + BestOf + Invites.Count;

    public void Validate(Validator v)
    {
        v.Require(PerCompetition is >= 0 and <= 16, "perCompetition", "Vagas por chave: de 0 a 16.");
        v.Require(BestOf is >= 0 and <= 32, "bestOf", "Melhores entre chaves: de 0 a 32.");
        v.Require(Criteria.Count >= 1 && Criteria.Distinct().Count() == Criteria.Count && Criteria.All(Enum.IsDefined), "criteria",
            "Escolha ao menos um critério de desempate, sem repetir.");
        v.Require(Enum.IsDefined(ClubConflict), "clubConflict", "Regra de conflito de clube inválida.");
        v.Require(Invites.Distinct().Count() == Invites.Count && Invites.Count <= 16, "invites", "Convites repetidos ou demais (máximo 16).");
        v.Require(PerCompetition + BestOf + Invites.Count >= 1, "perCompetition", "A final precisa de pelo menos uma vaga.");
    }
}

/// <summary>A competitor's campaign in one competition: every official match of it.</summary>
/// <param name="Rating">Griffy Rating of the competitor (only filled when a criterion uses it).</param>
public sealed record NormalizedCampaign(Guid Id, int Played, int Points, int PointsForWin, int GoalsFor, int GoalsAgainst, decimal Rating = 0)
{
    public decimal Value(NormalizedCriterion criterion) => Played == 0 ? 0m : criterion switch
    {
        NormalizedCriterion.PointsRate => Math.Round((decimal)Points / (Played * Math.Max(1, PointsForWin)), 6),
        NormalizedCriterion.GoalDifferencePerMatch => Math.Round((decimal)(GoalsFor - GoalsAgainst) / Played, 6),
        NormalizedCriterion.GoalsForPerMatch => Math.Round((decimal)GoalsFor / Played, 6),
        NormalizedCriterion.GriffyRating => Math.Round(Rating, 6),
        _ => 0m,
    };

    /// <summary>Positive when this campaign is better than the other one, by the criteria in order.</summary>
    public int CompareTo(NormalizedCampaign other, IReadOnlyList<NormalizedCriterion> criteria)
    {
        foreach (var criterion in criteria)
        {
            var c = Value(criterion).CompareTo(other.Value(criterion));
            if (c != 0)
            {
                return c;
            }
        }

        return 0;
    }
}

/// <summary>
/// Final order of one competition (decided on 03/12/2026): the confirmed podium, then how far each one went in the
/// knockout, then the league table (when there is one) or the normalized campaign. Players that nothing separates share
/// a tier: a qualifier match decides between them (<see cref="PlayoffDecision"/>).
/// </summary>
public sealed record CompetitionRanking(Guid SeasonId, string Name, bool Finished, IReadOnlyList<IReadOnlyList<Guid>> Tiers, IReadOnlyDictionary<Guid, NormalizedCampaign> Campaigns)
{
    public static IReadOnlyList<IReadOnlyList<Guid>> Order(
        IReadOnlyList<Guid> podium,
        IReadOnlyDictionary<Guid, int> phaseReached,
        IReadOnlyList<Guid>? table,
        IReadOnlyDictionary<Guid, NormalizedCampaign> campaigns,
        IReadOnlyList<NormalizedCriterion> criteria)
    {
        var tiers = podium.Select(id => (IReadOnlyList<Guid>)[id]).ToList();
        var rest = campaigns.Keys.Where(id => !podium.Contains(id)).ToList();
        int Phase(Guid id) => phaseReached.GetValueOrDefault(id);
        int TableIndex(Guid id) => table is null ? 0 : table.ToList().IndexOf(id) is var i and >= 0 ? i : int.MaxValue;

        var sorted = rest
            .OrderByDescending(Phase)
            .ThenBy(TableIndex)
            .ThenByDescending(id => campaigns[id], Comparer<NormalizedCampaign>.Create((a, b) => a.CompareTo(b, criteria)))
            .ThenBy(id => id)
            .ToList();
        foreach (var id in sorted)
        {
            var last = tiers.Count > podium.Count ? tiers[^1] : null;
            var same = last is not null && Phase(last[0]) == Phase(id) && TableIndex(last[0]) == TableIndex(id)
                && campaigns[last[0]].CompareTo(campaigns[id], criteria) == 0
                && (table is null || TableIndex(id) == int.MaxValue);
            if (same)
            {
                tiers[^1] = [.. last!, id];
            }
            else
            {
                tiers.Add([id]);
            }
        }

        return tiers;
    }
}

public sealed record FinalDeclineData(Guid ParticipantId, string Reason);

/// <summary>Result of a qualifier match between players nothing else separated (decided on 03/12/2026).</summary>
public sealed record PlayoffDecision(IReadOnlyList<Guid> Tied, Guid Winner);

public enum SlotKind
{
    Position = 0,
    Best = 1,
    Invite = 2,
}

/// <param name="Number">Position in the source competition (Position), order among the best (Best) or invite number.</param>
/// <param name="Pending">Why the slot is still open; null when filled.</param>
/// <param name="Tied">Players waiting for a qualifier match for this slot.</param>
public sealed record FinalSlot(
    SlotKind Kind,
    Guid? SourceSeasonId,
    int Number,
    Guid? ParticipantId,
    bool Substitute,
    string? Pending,
    IReadOnlyList<Guid> Tied)
{
    public bool Filled => ParticipantId is not null;
}

/// <summary>
/// E4: pure resolution of the slots of a final. Declined (or R1-blocked) players never qualify; their slot passes to
/// the next of the same competition (DP-38). Ties that nothing separates wait for a qualifier match.
/// </summary>
public static class QualificationResolver
{
    public static IReadOnlyList<FinalSlot> Resolve(
        QualificationRules rules,
        IReadOnlyList<CompetitionRanking> sources,
        IReadOnlyCollection<FinalDeclineData> declines,
        IReadOnlyCollection<PlayoffDecision> playoffs)
    {
        var declined = declines.Select(d => d.ParticipantId).ToHashSet();
        var qualified = new HashSet<Guid>(rules.Invites);
        var slots = new List<FinalSlot>();

        foreach (var source in sources)
        {
            for (var position = 1; position <= rules.PerCompetition; position++)
            {
                if (!source.Finished)
                {
                    slots.Add(new FinalSlot(SlotKind.Position, source.SeasonId, position, null, false, $"Aguardando o encerramento de {source.Name}.", []));
                    continue;
                }

                var (id, tied) = Pick(source.Tiers, qualified, declined, playoffs);
                if (id is { } picked)
                {
                    qualified.Add(picked);
                    slots.Add(new FinalSlot(SlotKind.Position, source.SeasonId, position, picked, DeclinedAhead(source, picked, declined), null, []));
                }
                else
                {
                    slots.Add(new FinalSlot(SlotKind.Position, source.SeasonId, position, null, false,
                        tied.Count > 1 ? "Empate em todos os critérios: jogo classificatório." : $"{source.Name} não tem mais jogadores para esta vaga.", tied));
                }
            }
        }

        if (rules.BestOf > 0)
        {
            if (sources.Any(s => !s.Finished))
            {
                for (var n = 1; n <= rules.BestOf; n++)
                {
                    slots.Add(new FinalSlot(SlotKind.Best, null, n, null, false, "Aguardando o encerramento de todas as chaves.", []));
                }
            }
            else
            {
                ResolveBest(rules, sources, declined, playoffs, qualified, slots);
            }
        }

        slots.AddRange(rules.Invites.Select((id, i) => new FinalSlot(SlotKind.Invite, null, i + 1, id, false, null, [])));
        return slots;
    }

    private static void ResolveBest(
        QualificationRules rules, IReadOnlyList<CompetitionRanking> sources, HashSet<Guid> declined,
        IReadOnlyCollection<PlayoffDecision> playoffs, HashSet<Guid> qualified, List<FinalSlot> slots)
    {
        var sourceOf = sources.SelectMany(s => s.Campaigns.Keys.Select(id => (id, s))).ToDictionary(x => x.id, x => x.s);
        var campaigns = sources.SelectMany(s => s.Campaigns).ToDictionary(x => x.Key, x => x.Value);
        var consumed = new HashSet<Guid>();
        var blocked = false;
        for (var n = 1; n <= rules.BestOf; n++)
        {
            if (blocked)
            {
                slots.Add(new FinalSlot(SlotKind.Best, null, n, null, false, "Aguardando o jogo classificatório da vaga anterior.", []));
                continue;
            }

            // Global order of the rest by the normalized campaign; declined players still count here so that their
            // slot passes to the next of their own competition (DP-38).
            var rest = campaigns.Keys.Where(id => !qualified.Contains(id) && !consumed.Contains(id)).ToList();
            if (rest.Count == 0)
            {
                slots.Add(new FinalSlot(SlotKind.Best, null, n, null, false, "Não há mais jogadores para esta vaga.", []));
                continue;
            }

            var best = rest.Select(id => campaigns[id]).Aggregate((a, b) => a.CompareTo(b, rules.Criteria) >= 0 ? a : b);
            var top = rest.Where(id => campaigns[id].CompareTo(best, rules.Criteria) == 0).Order().ToList();
            Guid chosen;
            if (top.Count == 1)
            {
                chosen = top[0];
            }
            else if (Decided(top, playoffs) is { } winner)
            {
                chosen = winner;
            }
            else
            {
                slots.Add(new FinalSlot(SlotKind.Best, null, n, null, false, "Empate em todos os critérios: jogo classificatório.", top));
                blocked = true;
                continue;
            }

            consumed.Add(chosen);
            if (!declined.Contains(chosen))
            {
                qualified.Add(chosen);
                slots.Add(new FinalSlot(SlotKind.Best, null, n, chosen, false, null, []));
                continue;
            }

            var source = sourceOf[chosen];
            var (id, tied) = Pick(source.Tiers, qualified, declined, playoffs);
            if (id is { } substitute)
            {
                qualified.Add(substitute);
                consumed.Add(substitute);
                slots.Add(new FinalSlot(SlotKind.Best, source.SeasonId, n, substitute, true, null, []));
            }
            else
            {
                slots.Add(new FinalSlot(SlotKind.Best, source.SeasonId, n, null, false,
                    tied.Count > 1 ? "Empate em todos os critérios: jogo classificatório." : $"{source.Name} não tem mais jogadores para substituir.", tied));
                blocked = tied.Count > 1;
            }
        }
    }

    /// <summary>Next available player of a ranking, or the tied players when a qualifier match must decide.</summary>
    private static (Guid? Id, IReadOnlyList<Guid> Tied) Pick(
        IReadOnlyList<IReadOnlyList<Guid>> tiers, HashSet<Guid> qualified, HashSet<Guid> declined, IReadOnlyCollection<PlayoffDecision> playoffs)
    {
        foreach (var tier in tiers)
        {
            var available = tier.Where(id => !qualified.Contains(id) && !declined.Contains(id)).Order().ToList();
            if (available.Count == 0)
            {
                continue;
            }

            if (available.Count == 1)
            {
                return (available[0], []);
            }

            return Decided(available, playoffs) is { } winner ? (winner, []) : (null, available);
        }

        return (null, []);
    }

    private static Guid? Decided(List<Guid> tied, IReadOnlyCollection<PlayoffDecision> playoffs) =>
        playoffs.FirstOrDefault(p => p.Tied.Count == tied.Count && p.Tied.All(tied.Contains) && tied.Contains(p.Winner))?.Winner;

    private static bool DeclinedAhead(CompetitionRanking source, Guid picked, HashSet<Guid> declined)
    {
        foreach (var tier in source.Tiers)
        {
            if (tier.Contains(picked))
            {
                return false;
            }

            if (tier.Any(declined.Contains))
            {
                return true;
            }
        }

        return false;
    }
}

/// <summary>E4 (D23): which finalists need a new club under the event's conflict rule.</summary>
public static class ClubConflicts
{
    /// <param name="finalists">In slot order (earlier slot wins a campaign tie).</param>
    public static IReadOnlySet<Guid> NeedNewClub(
        ClubConflictRule rule,
        IReadOnlyList<(Guid Id, Guid? ClubId, NormalizedCampaign NormalizedCampaign)> finalists,
        IReadOnlyList<NormalizedCriterion> criteria)
    {
        var result = new HashSet<Guid>();
        if (rule is ClubConflictRule.Mirror or ClubConflictRule.GeneralRedraw)
        {
            return result;
        }

        foreach (var group in finalists.Where(f => f.ClubId is not null).GroupBy(f => f.ClubId).Where(g => g.Count() > 1))
        {
            var members = group.ToList();
            if (rule == ClubConflictRule.ConflictDraw)
            {
                result.UnionWith(members.Select(m => m.Id));
                continue;
            }

            var keeper = members[0];
            foreach (var m in members.Skip(1))
            {
                if (m.NormalizedCampaign.CompareTo(keeper.NormalizedCampaign, criteria) > 0)
                {
                    keeper = m;
                }
            }

            result.UnionWith(members.Where(m => m.Id != keeper.Id).Select(m => m.Id));
        }

        return result;
    }
}
