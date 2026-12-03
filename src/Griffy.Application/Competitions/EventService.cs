using Griffy.Application.Common;
using Griffy.Domain.Common;
using Griffy.Domain.Competition;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Competitions;

public sealed record EventCompetitionDto(
    Guid SeasonId,
    string Name,
    string Edition,
    CompetitionRole Role,
    Modality Modality,
    SeasonStatus Status,
    int Registrations,
    bool IsArchived);

public sealed record EventDto(
    Guid Id,
    string Name,
    string? Description,
    EventKind Kind,
    bool IsArchived,
    DateTimeOffset CreatedAt,
    IReadOnlyList<EventCompetitionDto> Competitions,
    ClubPoolMode ClubPool = ClubPoolMode.Separate);

/// <param name="ClubPool">E3: pool of clubs of the Real Clubs parallels; null keeps the current one.</param>
public sealed record EventInput(string Name, string? Description, ClubPoolMode? ClubPool = null);

/// <summary>New parallel competition of an event, copying the whole configuration of another championship (no participants).</summary>
public sealed record ParallelInput(Guid SourceSeasonId, string Name, string Edition);

public sealed record AttachInput(Guid SeasonId);

/// <summary>
/// D20 (ADR-008): events group related championships. A championship is always in exactly one event; one alone in
/// its event is the Main competition, otherwise each one is a Parallel (Final and Division arrive with E4).
/// Grouping never touches results, standings or statistics: they stay per championship.
/// </summary>
public sealed class EventService(IAppDbContext db, TimeProvider clock, SeasonService seasons)
{
    public async Task<IReadOnlyList<EventDto>> ListAsync(CancellationToken ct)
    {
        var events = await db.Events.AsNoTracking().OrderByDescending(e => e.CreatedAt).ToListAsync(ct);
        var all = await db.Seasons.AsNoTracking().OrderBy(s => s.CreatedAt).ToListAsync(ct);
        var byEvent = all.ToLookup(s => s.EventId);
        return events.Select(e => ToDto(e, byEvent[e.Id].ToList())).ToList();
    }

    public async Task<EventDto> GetAsync(Guid id, CancellationToken ct)
    {
        var leagueEvent = await db.Events.AsNoTracking().FirstOrDefaultAsync(e => e.Id == id, ct) ?? throw NotFound();
        return ToDto(leagueEvent, await db.Seasons.AsNoTracking().Where(s => s.EventId == id).OrderBy(s => s.CreatedAt).ToListAsync(ct));
    }

    public async Task<EventDto> CreateAsync(EventInput input, CancellationToken ct)
    {
        var leagueEvent = LeagueEvent.Create(input.Name, input.Description, clock.GetUtcNow());
        leagueEvent.Update(input.Name, input.Description, input.ClubPool);
        db.Events.Add(leagueEvent);
        await db.SaveChangesAsync(ct);
        return ToDto(leagueEvent, []);
    }

    public async Task<EventDto> UpdateAsync(Guid id, EventInput input, CancellationToken ct)
    {
        var leagueEvent = await db.Events.FirstOrDefaultAsync(e => e.Id == id, ct) ?? throw NotFound();
        if (input.ClubPool is { } pool && pool != leagueEvent.ClubPool
            && await db.SeasonDraws.AnyAsync(d => !d.IsTest && d.Status != Griffy.Domain.Draw.DrawStatus.Cancelled
                && db.Seasons.Any(s => s.Id == d.SeasonId && s.EventId == id), ct))
        {
            throw new DomainValidationException("clubPool", "O pool de clubes não muda depois do primeiro sorteio oficial do evento.");
        }

        leagueEvent.Update(input.Name, input.Description, input.ClubPool);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    /// <summary>Moves an existing championship into the event. An event left empty by the move disappears.</summary>
    public async Task<EventDto> AttachAsync(Guid id, AttachInput input, CancellationToken ct)
    {
        var leagueEvent = await db.Events.FirstOrDefaultAsync(e => e.Id == id, ct) ?? throw NotFound();
        EnsureActive(leagueEvent);
        var season = await db.Seasons.FirstOrDefaultAsync(s => s.Id == input.SeasonId, ct)
            ?? throw new NotFoundException("Campeonato não encontrado.");
        if (season.EventId == id)
        {
            return await GetAsync(id, ct);
        }

        var previous = season.EventId;
        season.MoveToEvent(id, CompetitionRole.Parallel);
        await NormalizeAsync([id, previous], ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    /// <summary>Takes a championship out of the event: it goes back to an event of its own (same name).</summary>
    public async Task<EventDto> DetachAsync(Guid id, Guid seasonId, CancellationToken ct)
    {
        var season = await db.Seasons.FirstOrDefaultAsync(s => s.Id == seasonId && s.EventId == id, ct)
            ?? throw new NotFoundException("Campeonato não encontrado neste evento.");
        if (await db.Seasons.CountAsync(s => s.EventId == id, ct) == 1)
        {
            throw new DomainValidationException("seasonId", "Este campeonato já está sozinho no evento.");
        }

        var own = LeagueEvent.Create(season.Name, null, clock.GetUtcNow());
        if (season.IsArchived)
        {
            own.Archive(clock.GetUtcNow());
        }

        db.Events.Add(own);
        season.MoveToEvent(own.Id, CompetitionRole.Main);
        await NormalizeAsync([id], ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    /// <summary>E1 "clone configuration between parallels": a new parallel with the configuration of another championship.</summary>
    public async Task<EventDto> AddParallelAsync(Guid id, ParallelInput input, CancellationToken ct)
    {
        var leagueEvent = await db.Events.FirstOrDefaultAsync(e => e.Id == id, ct) ?? throw NotFound();
        EnsureActive(leagueEvent);
        await seasons.CloneSeasonAsync(input.SourceSeasonId, new CloneInput(input.Name, input.Edition, null, IncludeRegistrations: false), id, ct);
        await NormalizeAsync([id], ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    /// <summary>Archives (or restores) the event with all its championships; nothing is erased.</summary>
    public async Task<EventDto> ArchiveAsync(Guid id, bool archive, CancellationToken ct)
    {
        var leagueEvent = await db.Events.FirstOrDefaultAsync(e => e.Id == id, ct) ?? throw NotFound();
        var now = clock.GetUtcNow();
        foreach (var season in await db.Seasons.Where(s => s.EventId == id).ToListAsync(ct))
        {
            if (archive)
            {
                season.Archive(now);
            }
            else
            {
                season.Restore();
            }
        }

        if (archive)
        {
            leagueEvent.Archive(now);
        }
        else
        {
            leagueEvent.Restore();
        }

        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    /// <summary>Main only when alone; parallels otherwise. Events left empty by a move are removed (they never held data).</summary>
    private async Task NormalizeAsync(IReadOnlyList<Guid> eventIds, CancellationToken ct)
    {
        foreach (var eventId in eventIds.Distinct())
        {
            // Stored rows come back as the tracked instances (current values), so a pending move is already reflected.
            var stored = await db.Seasons.Where(s => s.EventId == eventId).ToListAsync(ct);
            var members = stored.Concat(db.Seasons.Local).Where(s => s.EventId == eventId).DistinctBy(s => s.Id).ToList();
            if (members.Count == 0)
            {
                if (await db.Events.FirstOrDefaultAsync(e => e.Id == eventId, ct) is { } empty)
                {
                    db.Events.Remove(empty);
                }

                continue;
            }

            foreach (var member in members)
            {
                var role = members.Count == 1 ? CompetitionRole.Main
                    : member.Role == CompetitionRole.Main ? CompetitionRole.Parallel
                    : member.Role;
                if (role != member.Role)
                {
                    member.MoveToEvent(eventId, role);
                }
            }
        }
    }

    private static void EnsureActive(LeagueEvent leagueEvent)
    {
        if (leagueEvent.IsArchived)
        {
            throw new DomainValidationException("eventId", "Evento arquivado: restaure antes de alterar.");
        }
    }

    private static NotFoundException NotFound() => new("Evento não encontrado.");

    private static EventDto ToDto(LeagueEvent e, IReadOnlyList<Season> competitions) => new(
        e.Id,
        e.Name,
        e.Description,
        LeagueEvent.KindOf(competitions.Where(s => !s.IsArchived).Select(s => (s.Role, s.Modality)).ToList()),
        e.IsArchived,
        e.CreatedAt,
        competitions.Select(s => new EventCompetitionDto(
            s.Id, s.Name, s.Edition, s.Role, s.Modality, s.Status, s.Divisions.Sum(d => d.Registrations.Count), s.IsArchived)).ToList(),
        e.ClubPool);
}
