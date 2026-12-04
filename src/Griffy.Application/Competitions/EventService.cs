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
    bool IsArchived,
    int? Level = null);

public sealed record EventDto(
    Guid Id,
    string Name,
    string? Description,
    EventKind Kind,
    bool IsArchived,
    DateTimeOffset CreatedAt,
    IReadOnlyList<EventCompetitionDto> Competitions,
    ClubPoolMode ClubPool = ClubPoolMode.Separate,
    int Promotion = 0,
    int Relegation = 0);

/// <param name="ClubPool">E3: pool of clubs of the Real Clubs parallels; null keeps the current one.</param>
public sealed record EventInput(string Name, string? Description, ClubPoolMode? ClubPool = null);

/// <summary>New parallel competition of an event, copying the whole configuration of another championship (no participants).</summary>
public sealed record ParallelInput(Guid SourceSeasonId, string Name, string Edition);

public sealed record AttachInput(Guid SeasonId);

/// <summary>E4: role of a competition in its event (Parallel, Division with its level, or Final).</summary>
public sealed record RoleInput(CompetitionRole Role, int? Level);

/// <summary>E4: how many go up and down between series in the next edition.</summary>
public sealed record PromotionInput(int Promotion, int Relegation);

/// <summary>E4: next edition of an event of series (new event, same configuration, players moved by promotion and relegation).</summary>
public sealed record NextEditionInput(string Name, string Edition);

public sealed record NextEditionResult(EventDto Event, IReadOnlyList<string> Warnings);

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

    /// <summary>E4: a final for the event, copying the configuration of one of its competitions (no participants).</summary>
    public async Task<EventDto> AddFinalAsync(Guid id, ParallelInput input, CancellationToken ct)
    {
        var leagueEvent = await db.Events.FirstOrDefaultAsync(e => e.Id == id, ct) ?? throw NotFound();
        EnsureActive(leagueEvent);
        if (await db.Seasons.AnyAsync(s => s.EventId == id && s.Role == CompetitionRole.Final && s.ArchivedAt == null, ct))
        {
            throw new DomainValidationException("role", "Este evento já tem uma final.");
        }

        var final = await seasons.CloneSeasonAsync(input.SourceSeasonId, new CloneInput(input.Name, input.Edition, null, IncludeRegistrations: false), id, ct);
        final.MoveToEvent(id, CompetitionRole.Final);
        final.SetQualification(QualificationRules.Default);
        final.ApplyClubConflictRule(QualificationRules.Default.ClubConflict);
        await NormalizeAsync([id], ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    /// <summary>E4: Parallel, Division (Série A = level 1) or Final. A competition already holding players cannot become the final.</summary>
    public async Task<EventDto> SetRoleAsync(Guid id, Guid seasonId, RoleInput input, CancellationToken ct)
    {
        var leagueEvent = await db.Events.FirstOrDefaultAsync(e => e.Id == id, ct) ?? throw NotFound();
        EnsureActive(leagueEvent);
        var season = await db.Seasons.FirstOrDefaultAsync(s => s.Id == seasonId && s.EventId == id, ct)
            ?? throw new NotFoundException("Campeonato não encontrado neste evento.");
        if (input.Role is not (CompetitionRole.Parallel or CompetitionRole.Division or CompetitionRole.Final))
        {
            throw new DomainValidationException("role", "Escolha paralela, série ou final.");
        }

        if (await db.Seasons.CountAsync(s => s.EventId == id, ct) < 2)
        {
            throw new DomainValidationException("role", "Um campeonato sozinho no evento é o principal. Adicione outro antes.");
        }

        if (input.Role == CompetitionRole.Final && season.Role != CompetitionRole.Final)
        {
            if (await db.Seasons.AnyAsync(s => s.EventId == id && s.Role == CompetitionRole.Final && s.ArchivedAt == null && s.Id != seasonId, ct))
            {
                throw new DomainValidationException("role", "Este evento já tem uma final.");
            }

            if (season.Divisions.Any(d => d.Registrations.Count > 0) || season.Status is not (SeasonStatus.Draft or SeasonStatus.Registration))
            {
                throw new DomainValidationException("role", "A final recebe os jogadores pelas vagas: use um campeonato sem inscritos e não congelado.");
            }
        }

        season.MoveToEvent(id, input.Role);
        if (input.Role == CompetitionRole.Division)
        {
            season.SetDivisionLevel(input.Level ?? 1);
        }
        else if (input.Role == CompetitionRole.Final && season.Qualification is null)
        {
            season.SetQualification(QualificationRules.Default);
            season.ApplyClubConflictRule(QualificationRules.Default.ClubConflict);
        }

        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<EventDto> SetPromotionAsync(Guid id, PromotionInput input, CancellationToken ct)
    {
        var leagueEvent = await db.Events.FirstOrDefaultAsync(e => e.Id == id, ct) ?? throw NotFound();
        leagueEvent.SetPromotion(input.Promotion, input.Relegation);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    /// <summary>
    /// E4: next edition of an event of series. Every series must be closed; each new series copies the configuration and
    /// receives its players minus the relegated and promoted ones, plus those coming from the series above and below
    /// (order: podium, knockout phase, table or campaign). Ties on a promotion or relegation line are reported so the
    /// organizer can adjust the registrations of the new edition (still a draft).
    /// </summary>
    public async Task<NextEditionResult> NextEditionAsync(Guid id, NextEditionInput input, CancellationToken ct)
    {
        var leagueEvent = await db.Events.AsNoTracking().FirstOrDefaultAsync(e => e.Id == id, ct) ?? throw NotFound();
        var series = (await db.Seasons.AsNoTracking().Where(s => s.EventId == id && s.Role == CompetitionRole.Division && s.ArchivedAt == null).ToListAsync(ct))
            .OrderBy(s => s.DivisionLevel ?? int.MaxValue).ThenBy(s => s.CreatedAt).ToList();
        if (series.Count < 2)
        {
            throw new DomainValidationException("role", "A próxima edição com acesso e rebaixamento precisa de pelo menos duas séries no evento.");
        }

        if (series.FirstOrDefault(s => s.Status != SeasonStatus.Finished) is { } open)
        {
            throw new DomainValidationException("status", $"Encerre {open.Name} · {open.Edition} antes de criar a próxima edição.");
        }

        var warnings = new List<string>();
        var orders = new List<List<Guid>>();
        foreach (var s in series)
        {
            var ranking = await CompetitionRankings.BuildAsync(db, s, QualificationRules.Default.Criteria, ct);
            var flat = ranking.Tiers.SelectMany(t => t).ToList();
            void Check(int line, string what)
            {
                if (line <= 0 || line >= flat.Count)
                {
                    return;
                }

                var offset = 0;
                foreach (var tier in ranking.Tiers)
                {
                    if (offset < line && line < offset + tier.Count)
                    {
                        warnings.Add($"{ranking.Name}: empate na linha de {what}. Confira as inscrições da nova edição.");
                    }

                    offset += tier.Count;
                }
            }

            Check(leagueEvent.Promotion, "acesso");
            Check(flat.Count - leagueEvent.Relegation, "rebaixamento");
            orders.Add(flat);
        }

        var next = LeagueEvent.Create(input.Name, leagueEvent.Description, clock.GetUtcNow());
        next.Update(input.Name, leagueEvent.Description, leagueEvent.ClubPool);
        next.SetPromotion(leagueEvent.Promotion, leagueEvent.Relegation);
        db.Events.Add(next);
        await db.SaveChangesAsync(ct);

        for (var i = 0; i < series.Count; i++)
        {
            var stay = orders[i].ToList();
            var up = i > 0 ? stay.Take(leagueEvent.Promotion).ToList() : [];
            var down = i < series.Count - 1 ? stay.Skip(Math.Max(0, stay.Count - leagueEvent.Relegation)).ToList() : [];
            var members = stay.Except(up).Except(down)
                .Concat(i > 0 ? orders[i - 1].Skip(Math.Max(0, orders[i - 1].Count - leagueEvent.Relegation)) : [])
                .Concat(i < series.Count - 1 ? orders[i + 1].Take(leagueEvent.Promotion) : [])
                .Distinct().ToList();

            var clone = await seasons.CloneSeasonAsync(series[i].Id, new CloneInput(series[i].Name, input.Edition, null, IncludeRegistrations: false), next.Id, ct);
            clone.MoveToEvent(next.Id, CompetitionRole.Division);
            clone.SetDivisionLevel(series[i].DivisionLevel ?? i + 1);
            var platforms = series.SelectMany(s => s.Divisions[0].Registrations).GroupBy(r => r.ParticipantId).ToDictionary(g => g.Key, g => g.First().PlatformId);
            await seasons.ApplyRegistrationsAsync(clone, clone.Divisions[0].Id,
                [.. members.Select(m => new RegistrationDto(m, platforms[m], null))], ct);
            await db.SaveChangesAsync(ct);
        }

        return new NextEditionResult(await GetAsync(next.Id, ct), warnings);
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
            s.Id, s.Name, s.Edition, s.Role, s.Modality, s.Status, s.Divisions.Sum(d => d.Registrations.Count), s.IsArchived, s.DivisionLevel)).ToList(),
        e.ClubPool,
        e.Promotion,
        e.Relegation);
}
