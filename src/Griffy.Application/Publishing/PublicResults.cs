using Griffy.Application.Common;
using Griffy.Application.Matches;
using Griffy.Domain.Competition;
using Griffy.Domain.Matches;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Publishing;

/// <summary>
/// Public fixtures and results (matches.json). Each match carries its public history (confirmations, corrections,
/// walkovers and voids with the public reason). Private notes and evidence are never published (DP-09).
/// Contract: packages/contracts (matches schema) and fixtures/matches.example.json.
/// </summary>
public sealed record PublicMatches(int SchemaVersion, DateTimeOffset GeneratedAt, IReadOnlyList<PublicMatch> Matches)
{
    public const int CurrentSchemaVersion = 1;
    public const string Key = "matches.json";
}

public sealed record PublicMatch(
    Guid Id,
    Guid SeasonId,
    Guid DivisionId,
    string Stage,
    string? Group,
    int Round,
    int Leg,
    DateOnly? Deadline,
    Guid HomeId,
    Guid AwayId,
    string State,
    int? HomeGoals,
    int? AwayGoals,
    Guid? ShootoutWinnerId,
    Guid? WalkoverWinnerId,
    string? TieId,
    string? RoundName,
    IReadOnlyList<PublicResultEvent> History,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    DateTimeOffset? ScheduledAt = null);

public sealed record PublicResultEvent(int Sequence, string Type, int? HomeGoals, int? AwayGoals, Guid? ShootoutWinnerId, string? PublicReason, DateTimeOffset RecordedAt);

/// <summary>Standings derived from official results with the season's frozen rules (standings.json).</summary>
public sealed record PublicStandings(int SchemaVersion, DateTimeOffset GeneratedAt, IReadOnlyList<PublicStandingTable> Tables, IReadOnlyList<PublicPenalty> Penalties)
{
    public const int CurrentSchemaVersion = 1;
    public const string Key = "standings.json";
}

public sealed record PublicStandingTable(Guid SeasonId, Guid DivisionId, string? Group, IReadOnlyList<PublicStandingRow> Rows);

public sealed record PublicStandingRow(
    int Position,
    Guid ParticipantId,
    int Played,
    int Wins,
    int Draws,
    int Losses,
    int GoalsFor,
    int GoalsAgainst,
    int GoalDifference,
    int Points,
    string? DecidedBy,
    bool UnresolvedTie,
    int PenaltyPoints);

/// <summary>Points removed from a table as punishment, always with the public reason.</summary>
public sealed record PublicPenalty(Guid SeasonId, Guid DivisionId, Guid ParticipantId, Guid? MatchId, int Points, string PublicReason, DateTimeOffset CreatedAt);

public static class PublicResultsBuilder
{
    public static async Task<(PublicMatches Matches, PublicStandings Standings)> BuildAsync(IAppDbContext db, DateTimeOffset now, CancellationToken ct)
    {
        var seasons = await db.Seasons.AsNoTracking()
            .Where(s => !s.IsDemo && s.ArchivedAt == null && s.Status != SeasonStatus.Draft)
            .OrderByDescending(s => s.CreatedAt)
            .ToListAsync(ct);
        var seasonIds = seasons.Select(s => s.Id).ToList();
        var matches = await db.Matches.AsNoTracking().Where(m => seasonIds.Contains(m.SeasonId))
            .OrderBy(m => m.Round).ThenBy(m => m.GroupName).ToListAsync(ct);

        // Tie ids repeat across divisions: the key includes the division.
        var ties = seasons.SelectMany(s => s.Divisions).SelectMany(d => d.Bracket.Select(t => (Key: (d.Id, t.Id), Tie: t))).ToDictionary(x => x.Key, x => x.Tie);
        var publicMatches = matches.Select(m =>
        {
            var official = m.HasOfficialResult ? m.Current : null;
            return new PublicMatch(
                m.Id, m.SeasonId, m.DivisionId, m.Stage.ToString(), m.GroupName, m.Round, m.Leg, m.Deadline, m.HomeId, m.AwayId,
                m.State.ToString(), official?.HomeGoals, official?.AwayGoals, official?.ShootoutWinnerId, official?.WalkoverWinnerId,
                m.TieId, ties.GetValueOrDefault((m.DivisionId, m.TieId ?? string.Empty))?.RoundName,
                m.Events.Select(e => new PublicResultEvent(e.Sequence, e.Type.ToString(), e.HomeGoals, e.AwayGoals, e.ShootoutWinnerId, e.PublicReason, e.RecordedAt)).ToList(),
                m.ScheduledAt);
        }).ToList();

        var penalties = await db.PointPenalties.AsNoTracking().Where(x => seasonIds.Contains(x.SeasonId)).ToListAsync(ct);
        var tables = new List<PublicStandingTable>();
        foreach (var season in seasons)
        {
            var seasonMatches = matches.Where(m => m.SeasonId == season.Id && m.Stage != MatchStage.Knockout).ToList();
            if (seasonMatches.Count == 0)
            {
                continue;
            }

            tables.AddRange(MatchService.BuildStandings(season, seasonMatches, new Dictionary<Guid, string>(), penalties)
                .Where(t => seasonMatches.Any(m => m.DivisionId == t.DivisionId))
                .Select(t => new PublicStandingTable(season.Id, t.DivisionId, t.Group, t.Rows.Select(r => new PublicStandingRow(
                    r.Position, r.ParticipantId, r.Played, r.Wins, r.Draws, r.Losses, r.GoalsFor, r.GoalsAgainst, r.GoalDifference, r.Points,
                    r.DecidedBy?.ToString(), r.UnresolvedTie, r.PenaltyPoints)).ToList())));
        }

        var publicPenalties = penalties.Where(x => x.IsActive).OrderBy(x => x.CreatedAt)
            .Select(x => new PublicPenalty(x.SeasonId, x.DivisionId, x.ParticipantId, x.MatchId, x.Points, x.PublicReason, x.CreatedAt)).ToList();

        return (new PublicMatches(PublicMatches.CurrentSchemaVersion, now, publicMatches), new PublicStandings(PublicStandings.CurrentSchemaVersion, now, tables, publicPenalties));
    }
}
