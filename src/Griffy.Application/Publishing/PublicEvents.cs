using Griffy.Application.Common;
using Griffy.Domain.Competition;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Publishing;

/// <summary>
/// D20/D25 events (events.json), published only with the "events" flag on (ADR-010). Same visibility as seasons.json:
/// demo, archived and draft championships never appear, and an event without a visible championship is left out.
/// Contract: packages/contracts (events schema).
/// </summary>
public sealed record PublicEvents(int SchemaVersion, DateTimeOffset GeneratedAt, IReadOnlyList<PublicEvent> Events)
{
    public const int CurrentSchemaVersion = 1;
    public const string Key = "events.json";
}

public sealed record PublicEvent(Guid Id, string Name, string? Description, string Kind, IReadOnlyList<PublicEventCompetition> Competitions);

public sealed record PublicEventCompetition(Guid SeasonId, string Role);

public static class PublicEventsBuilder
{
    public static async Task<PublicEvents> BuildAsync(IAppDbContext db, DateTimeOffset now, CancellationToken ct)
    {
        var seasons = await db.Seasons.AsNoTracking()
            .Where(s => !s.IsDemo && s.ArchivedAt == null && s.Status != SeasonStatus.Draft)
            .OrderBy(s => s.CreatedAt)
            .ToListAsync(ct);
        var byEvent = seasons.ToLookup(s => s.EventId);
        var events = await db.Events.AsNoTracking().Where(e => e.ArchivedAt == null).OrderByDescending(e => e.CreatedAt).ToListAsync(ct);
        var list = events
            .Where(e => byEvent[e.Id].Any())
            .Select(e =>
            {
                var competitions = byEvent[e.Id].ToList();
                var kind = LeagueEvent.KindOf(competitions.Select(s => (s.Role, s.Modality)).ToList());
                return new PublicEvent(e.Id, e.Name, e.Description, kind.ToString(),
                    competitions.Select(s => new PublicEventCompetition(s.Id, s.Role.ToString())).ToList());
            })
            .ToList();
        return new PublicEvents(PublicEvents.CurrentSchemaVersion, now, list);
    }
}
