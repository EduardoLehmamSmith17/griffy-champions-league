using Griffy.Domain.Competition.Engine;

namespace Griffy.Domain.Honours;

/// <summary>A podium place as seen by the Hall of Fame.</summary>
public sealed record Honour(Guid ParticipantId, string SeasonLabel, string DivisionName, int Position, int Weight, bool HadFinal);

/// <summary>One championship a player took part in, with the numbers of that championship (when there were matches).</summary>
public sealed record Participation(Guid ParticipantId, string SeasonLabel, PlayerStats? Stats);

/// <summary>Where a ranking total comes from: one line per championship.</summary>
public sealed record RankingPart(string SeasonLabel, string Value);

public sealed record RankingEntry(int Position, Guid ParticipantId, decimal Value, IReadOnlyList<int> Tiebreak, IReadOnlyList<RankingPart> Composition);

public sealed record Ranking(string Key, IReadOnlyList<RankingEntry> Entries);

/// <summary>
/// Hall of Fame rankings (PRD §11, DP-13), summing every game version. Titles weigh by stars (division 1 = 5, lower
/// divisions less, a 5-star cup like division 1); ties keep the same position. Every total lists the championships
/// that compose it, so each number is traceable.
/// </summary>
public static class HallOfFame
{
    public const string Champions = "champions";
    public const string Finals = "finals";
    public const string RunnersUp = "runnersUp";
    public const string Participations = "participations";
    public const string Wins = "wins";
    public const string Goals = "goals";
    public const string Percentage = "percentage";
    public const string Matches = "matches";

    public static IReadOnlyList<Ranking> Compute(IReadOnlyList<Honour> honours, IReadOnlyList<Participation> participations, int minimumMatches)
    {
        var players = honours.Select(h => h.ParticipantId).Concat(participations.Select(p => p.ParticipantId)).Distinct().ToList();
        int Count(Guid id, Func<Honour, bool> filter) => honours.Count(h => h.ParticipantId == id && filter(h));
        List<RankingPart> HonourParts(Guid id, Func<Honour, bool> filter) => honours
            .Where(h => h.ParticipantId == id && filter(h))
            .Select(h => new RankingPart($"{h.SeasonLabel} · {h.DivisionName}", $"{h.Weight}★"))
            .ToList();
        int Seasons(Guid id) => participations.Where(p => p.ParticipantId == id).Select(p => p.SeasonLabel)
            .Concat(honours.Where(h => h.ParticipantId == id).Select(h => h.SeasonLabel)).Distinct().Count();

        var champions = players
            .Where(id => Count(id, h => h.Position == 1) > 0)
            .Select(id => (id,
                Value: (decimal)honours.Where(h => h.ParticipantId == id && h.Position == 1).Sum(h => h.Weight),
                Tiebreak: new[] { Count(id, h => h.Position == 1), Count(id, h => h.Position == 2), Seasons(id) },
                Parts: HonourParts(id, h => h.Position == 1)))
            .ToList();

        var finals = Simple(players, id => Count(id, h => h.HadFinal && h.Position <= 2), id => HonourParts(id, h => h.HadFinal && h.Position <= 2));
        var runnersUp = Simple(players, id => Count(id, h => h.Position == 2), id => HonourParts(id, h => h.Position == 2));
        var seasons = Simple(players, Seasons, id => participations.Where(p => p.ParticipantId == id).Select(p => p.SeasonLabel)
            .Concat(honours.Where(h => h.ParticipantId == id).Select(h => h.SeasonLabel)).Distinct().Select(l => new RankingPart(l, "1")).ToList());

        List<RankingPart> StatParts(Guid id, Func<PlayerStats, string> value) => participations
            .Where(p => p.ParticipantId == id && p.Stats is { Played: > 0 })
            .Select(p => new RankingPart(p.SeasonLabel, value(p.Stats!)))
            .ToList();
        int Sum(Guid id, Func<PlayerStats, int> value) => participations.Where(p => p.ParticipantId == id && p.Stats is not null).Sum(p => value(p.Stats!));

        var wins = Simple(players, id => Sum(id, s => s.Wins), id => StatParts(id, s => s.Wins.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        var goals = Simple(players, id => Sum(id, s => s.GoalsFor), id => StatParts(id, s => s.GoalsFor.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        var matches = Simple(players, id => Sum(id, s => s.Played), id => StatParts(id, s => s.Played.ToString(System.Globalization.CultureInfo.InvariantCulture)));

        // Best points percentage: points ÷ possible points over every official match, minimum matches configurable.
        var percentage = players
            .Select(id => (id, Played: Sum(id, s => s.Played), Points: Sum(id, s => s.Points), Possible: Sum(id, s => s.PossiblePoints)))
            .Where(x => x.Played >= minimumMatches && x.Possible > 0)
            .Select(x => (x.id,
                Value: Math.Round(x.Points * 100m / x.Possible, 1, MidpointRounding.AwayFromZero),
                Tiebreak: new[] { x.Played },
                Parts: StatParts(x.id, s => $"{s.PointsPercentage.ToString(System.Globalization.CultureInfo.InvariantCulture)}%")))
            .ToList();

        return
        [
            Rank(Champions, champions),
            Rank(Finals, finals),
            Rank(RunnersUp, runnersUp),
            Rank(Participations, seasons),
            Rank(Wins, wins),
            Rank(Goals, goals),
            Rank(Percentage, percentage),
            Rank(Matches, matches),
        ];
    }

    private static List<(Guid id, decimal Value, int[] Tiebreak, List<RankingPart> Parts)> Simple(
        List<Guid> players, Func<Guid, int> value, Func<Guid, List<RankingPart>> parts) =>
        players.Select(id => (id, Value: (decimal)value(id), Tiebreak: Array.Empty<int>(), Parts: parts(id)))
            .Where(x => x.Value > 0)
            .ToList();

    /// <summary>Orders by value then tiebreaks; equal value and tiebreaks share the position (1, 1, 3...).</summary>
    private static Ranking Rank(string key, List<(Guid id, decimal Value, int[] Tiebreak, List<RankingPart> Parts)> rows)
    {
        var ordered = rows
            .OrderByDescending(r => r.Value)
            .ThenByDescending(r => r.Tiebreak.ElementAtOrDefault(0))
            .ThenByDescending(r => r.Tiebreak.ElementAtOrDefault(1))
            .ThenByDescending(r => r.Tiebreak.ElementAtOrDefault(2))
            .ThenBy(r => r.id)
            .ToList();

        var entries = new List<RankingEntry>();
        for (var i = 0; i < ordered.Count; i++)
        {
            var r = ordered[i];
            var same = i > 0 && ordered[i - 1].Value == r.Value && ordered[i - 1].Tiebreak.SequenceEqual(r.Tiebreak);
            var position = same ? entries[^1].Position : i + 1;
            entries.Add(new RankingEntry(position, r.id, r.Value, r.Tiebreak, r.Parts));
        }

        return new Ranking(key, entries);
    }
}
