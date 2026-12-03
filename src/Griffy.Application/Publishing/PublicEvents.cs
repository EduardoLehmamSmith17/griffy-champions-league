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

/// <param name="Promotion">E4: players going up per series in the next edition (0 when the event has no series).</param>
/// <param name="Final">E5: the slots of the event's final and the public decisions behind them (null without a final).</param>
public sealed record PublicEvent(
    Guid Id,
    string Name,
    string? Description,
    string Kind,
    IReadOnlyList<PublicEventCompetition> Competitions,
    int Promotion,
    int Relegation,
    PublicFinal? Final);

/// <param name="Level">Series level (1 = Série A); null for other roles.</param>
public sealed record PublicEventCompetition(Guid SeasonId, string Role, int? Level);

public sealed record PublicFinal(Guid SeasonId, bool Complete, IReadOnlyList<PublicFinalSlot> Slots, IReadOnlyList<PublicFinalDecision> Decisions);

public sealed record PublicFinalSlot(string Kind, Guid? SourceSeasonId, int Number, Guid? ParticipantId, bool Substitute, string? Pending, IReadOnlyList<Guid> Tied);

public sealed record PublicFinalDecision(string Kind, Guid ParticipantId, string PublicNote, DateTimeOffset CreatedAt, bool Revoked);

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
        var list = new List<PublicEvent>();
        foreach (var e in events.Where(e => byEvent[e.Id].Any()))
        {
            var competitions = byEvent[e.Id].ToList();
            var kind = LeagueEvent.KindOf(competitions.Select(s => (s.Role, s.Modality)).ToList());
            var final = competitions.FirstOrDefault(s => s.Role == CompetitionRole.Final && s.Qualification is not null);
            list.Add(new PublicEvent(e.Id, e.Name, e.Description, kind.ToString(),
                [.. competitions.Select(s => new PublicEventCompetition(s.Id, s.Role.ToString(), s.Role == CompetitionRole.Division ? s.DivisionLevel : null))],
                e.Promotion, e.Relegation, final is null ? null : await FinalAsync(db, final, ct)));
        }

        return new PublicEvents(PublicEvents.CurrentSchemaVersion, now, list);
    }

    private static async Task<PublicFinal> FinalAsync(IAppDbContext db, Season final, CancellationToken ct)
    {
        var slots = await Competitions.FinalService.PublicSlotsAsync(db, final, ct);
        var decisions = await db.FinalDecisions.AsNoTracking().Where(d => d.FinalSeasonId == final.Id).OrderBy(d => d.CreatedAt).ToListAsync(ct);
        return new PublicFinal(final.Id, final.QualificationComplete,
            [.. slots.Select(x => new PublicFinalSlot(x.Kind.ToString(), x.SourceSeasonId, x.Number, x.ParticipantId, x.Substitute, x.Pending, x.Tied))],
            [.. decisions.Select(d => new PublicFinalDecision(d.Kind.ToString(), d.ParticipantId, d.PublicNote, d.CreatedAt, d.RevokedAt is not null))]);
    }
}
