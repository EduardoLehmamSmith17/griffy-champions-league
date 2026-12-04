using Griffy.Domain.Common;
using Griffy.Domain.Competition;
using Griffy.Domain.Matches;

namespace Griffy.Domain.Teams;

/// <summary>One player in the lineup of a match sheet (D17).</summary>
/// <param name="Goalkeeper">Started the match in goal (at most one per side).</param>
public sealed record SheetLine(Guid ParticipantId, Guid TeamId, int Goals = 0, int Assists = 0, bool Goalkeeper = false);

/// <summary>What the organizer types for a sheet (M5; captains send it through the approval queue in M7).</summary>
public sealed record SheetInput(IReadOnlyList<SheetLine> Lines, int HomeOwnGoals, int AwayOwnGoals, Guid? ManOfTheMatchId);

/// <summary>
/// D17 match sheet of a Clubs match: lineups, goals, assists, own goals and man of the match. Optional: it only exists
/// when the championship turned individual statistics on. The score stays in the match result events; the sheet only
/// counts when it adds up to the current official score (<see cref="SheetRules.IsConsistent"/>).
/// </summary>
public sealed class MatchSheet
{
    private MatchSheet()
    {
    }

    public Guid Id { get; private set; }

    public Guid MatchId { get; private set; }

    public Guid SeasonId { get; private set; }

    public List<SheetLine> Lines { get; private set; } = [];

    /// <summary>Own goals scored by home players (they count for the away side).</summary>
    public int HomeOwnGoals { get; private set; }

    /// <summary>Own goals scored by away players (they count for the home side).</summary>
    public int AwayOwnGoals { get; private set; }

    public Guid? ManOfTheMatchId { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    internal static MatchSheet Create(Match match, SheetInput input, DateTimeOffset now)
    {
        var sheet = new MatchSheet { Id = Guid.CreateVersion7(), MatchId = match.Id, SeasonId = match.SeasonId };
        sheet.Set(input, now);
        return sheet;
    }

    internal void Set(SheetInput input, DateTimeOffset now)
    {
        Lines = [.. input.Lines];
        HomeOwnGoals = input.HomeOwnGoals;
        AwayOwnGoals = input.AwayOwnGoals;
        ManOfTheMatchId = input.ManOfTheMatchId;
        UpdatedAt = now;
    }

    /// <summary>Goals of one side on the sheet: its players' goals plus the opponent's own goals.</summary>
    public int GoalsFor(Match match, Guid teamId) =>
        Lines.Where(l => l.TeamId == teamId).Sum(l => l.Goals) + (teamId == match.HomeId ? AwayOwnGoals : HomeOwnGoals);
}

/// <summary>D17 sheet rules. Pure: callers load the season, match and squad entries.</summary>
public static class SheetRules
{
    public const int MaxLineup = 11;

    /// <summary>Individual statistics are on for the championship (Clubs only, off by default).</summary>
    public static bool IsOn(Season season) => season.Modality == Modality.Clubs && season.ClubsRules is { IndividualStats: true };

    /// <summary>
    /// Validates and saves the sheet (creates it or replaces the existing one). The match must have a played result
    /// (confirmed or corrected): walkovers, punishments and voided matches have no sheet.
    /// </summary>
    /// <param name="entries">Every squad entry of the championship.</param>
    /// <param name="eventStart">First kick-off of the championship (short tournament deadline).</param>
    public static MatchSheet Save(Season season, Match match, IReadOnlyList<RosterEntry> entries, DateTimeOffset? eventStart, MatchSheet? existing, SheetInput input, DateTimeOffset now)
    {
        if (!IsOn(season))
        {
            throw new DomainValidationException("individualStats", "Este campeonato não usa estatísticas individuais.");
        }

        if (match.SeasonId != season.Id)
        {
            throw new DomainValidationException("matchId", "A partida não é deste campeonato.");
        }

        if (match.State != MatchState.Confirmed || match.OfficialResult is not { } result)
        {
            throw new DomainValidationException("match", "A súmula só existe para partida com placar confirmado (sem WO, punição ou anulação).");
        }

        var rules = season.ClubsRules ?? ClubsRules.Default;
        var v = new Validator();
        var lines = input.Lines ?? [];
        v.Require(lines.Select(l => l.ParticipantId).Distinct().Count() == lines.Count, "lines", "Jogador repetido na súmula.");
        v.Require(input.HomeOwnGoals is >= 0 and <= 99 && input.AwayOwnGoals is >= 0 and <= 99, "ownGoals", "Gols contra devem ser de 0 a 99.");

        foreach (var (team, label, field) in new[] { (match.HomeId, "mandante", "home"), (match.AwayId, "visitante", "away") })
        {
            var side = lines.Where(l => l.TeamId == team).ToList();
            v.Require(side.Count >= 1, $"{field}.lines", $"Escale ao menos um jogador do {label}.");
            v.Require(side.Count <= MaxLineup, $"{field}.lines", $"No máximo {MaxLineup} jogadores por time.");
            v.Require(rules.MinOnField is not { } min || side.Count >= min, $"{field}.lines", $"O {label} precisa de pelo menos {rules.MinOnField} jogadores em campo.");
            v.Require(side.Count(l => l.Goalkeeper) <= 1, $"{field}.goalkeeper", $"Só um goleiro titular por time ({label}).");
            v.Require(side.All(l => l.Goals is >= 0 and <= 99 && l.Assists is >= 0 and <= 99), $"{field}.lines", "Gols e assistências devem ser de 0 a 99.");

            var goals = side.Sum(l => l.Goals) + (team == match.HomeId ? input.AwayOwnGoals : input.HomeOwnGoals);
            var score = team == match.HomeId ? result.HomeGoals : result.AwayGoals;
            v.Require(goals == score, $"{field}.goals", $"Gols do {label} na súmula ({goals}) diferentes do placar ({score}). Some os gols contra do adversário.");
            v.Require(side.Sum(l => l.Assists) <= side.Sum(l => l.Goals), $"{field}.assists", $"O {label} tem mais assistências que gols.");

            foreach (var line in side)
            {
                var entry = entries.Where(e => e.TeamId == team && e.ParticipantId == line.ParticipantId).MaxBy(e => e.JoinedAt);
                v.Require(entry is not null && RosterRules.IsEligible(entry, match, season.EventType, season.Schedule, eventStart),
                    $"{field}.lines", $"Jogador fora do elenco elegível do {label} para esta partida.");
            }
        }

        v.Require(lines.All(l => l.TeamId == match.HomeId || l.TeamId == match.AwayId), "lines", "Jogador de um time que não está na partida.");
        v.Require(input.ManOfTheMatchId is null || lines.Any(l => l.ParticipantId == input.ManOfTheMatchId), "manOfTheMatchId", "O craque da partida precisa estar escalado.");
        v.ThrowIfInvalid();

        var clean = input with { Lines = [.. lines] };
        if (existing is null)
        {
            return MatchSheet.Create(match, clean, now);
        }

        existing.Set(clean, now);
        return existing;
    }

    /// <summary>
    /// The sheet counts only while it matches the current official score of a played match. A correction that
    /// changes the score, a walkover, a punishment or a void takes it out of the rankings until it is fixed.
    /// </summary>
    public static bool IsConsistent(MatchSheet sheet, Match match) =>
        match.State == MatchState.Confirmed
        && match.OfficialResult is { } r
        && sheet.GoalsFor(match, match.HomeId) == r.HomeGoals
        && sheet.GoalsFor(match, match.AwayId) == r.AwayGoals;
}
