using Griffy.Application.Common;
using Griffy.Application.Matches;
using Griffy.Domain.Common;
using Griffy.Domain.Competition;
using Griffy.Domain.Competition.Engine;
using Griffy.Domain.Draw;
using Griffy.Domain.Teams;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Draws;

public sealed record DrawSummaryDto(
    Guid Id,
    Guid SeasonId,
    Guid DivisionId,
    string DivisionName,
    bool IsTest,
    DrawStatus Status,
    string Commitment,
    string InputsHash,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ConfirmedAt,
    DateTimeOffset? CancelledAt,
    string? CancelReason);

/// <param name="Team">Ultimate Team: the player's UT team in the championship's version. Clubs: the captain's name.</param>
/// <param name="TeamImagePath">Ultimate Team: the UT crest. Clubs: the captain's photo.</param>
public sealed record PresentationEntrant(Guid Id, string Name, string Platform, string? PhotoPath, string? Team = null, string? TeamImagePath = null);

public sealed record PresentationClub(Guid Id, string Name, string? ShortName, int StarsTenths, string? CrestPath, string PrimaryColor, string? SecondaryColor);

/// <summary>Everything the presentation mode needs. The result is already decided: the screen only reveals it.</summary>
public sealed record DrawPresentationDto(
    DrawSummaryDto Draw,
    string Season,
    string Edition,
    string GameVersion,
    IReadOnlyList<PresentationEntrant> Entrants,
    IReadOnlyList<PresentationClub> Clubs,
    IReadOnlyList<DrawGroup> Groups,
    IReadOnlyList<DrawStep> Steps,
    string? Seed,
    Modality Modality = Modality.RealClubs);

public sealed record PrepareDrawInput(Guid DivisionId, bool IsTest);

public sealed record CancelDrawInput(string Reason);

public sealed record ReopenRegistrationResult(Guid SeasonId, int ReplacedDraws);

/// <summary>
/// Verifiable draw use cases (PRD §7, D7, ADR-003). Official draws: one active per division, inputs + commitment
/// published on preparation, seed + result published and applied on confirmation, cancellation visible publicly.
/// Test draws use the same algorithm but are never published nor applied.
/// </summary>
public sealed class DrawService(IAppDbContext db, TimeProvider clock, KnockoutService knockout, Griffy.Application.Competitions.ParticipationGuard guard)
{
    public async Task<IReadOnlyList<DrawSummaryDto>> ListAsync(Guid seasonId, CancellationToken ct)
    {
        var season = await db.Seasons.AsNoTracking().FirstOrDefaultAsync(s => s.Id == seasonId, ct) ?? throw new NotFoundException("Campeonato não encontrado.");
        var draws = await db.SeasonDraws.AsNoTracking().Where(d => d.SeasonId == seasonId).OrderByDescending(d => d.CreatedAt).ToListAsync(ct);
        return draws.Select(d => Summary(d, season)).ToList();
    }

    public async Task<DrawSummaryDto> PrepareAsync(Guid seasonId, PrepareDrawInput input, CancellationToken ct)
    {
        var season = await db.Seasons.AsNoTracking().FirstOrDefaultAsync(s => s.Id == seasonId, ct) ?? throw new NotFoundException("Campeonato não encontrado.");
        var division = season.Division(input.DivisionId);

        if (!input.IsTest)
        {
            if (season.Status != SeasonStatus.Draw)
            {
                throw new DomainValidationException("status", "O sorteio oficial só acontece depois de fechar as inscrições e congelar as regras.");
            }

            if (division.DrawId is not null)
            {
                throw new DomainValidationException("draw", "Esta divisão já tem sorteio oficial confirmado.");
            }

            if (await db.SeasonDraws.AnyAsync(d => d.DivisionId == division.Id && !d.IsTest && d.Status == DrawStatus.Committed, ct))
            {
                throw new DomainValidationException("draw", "Já existe um sorteio oficial preparado para esta divisão. Confirme ou cancele antes de preparar outro.");
            }
        }
        else if (season.Status is not (SeasonStatus.Registration or SeasonStatus.Draw))
        {
            throw new DomainValidationException("status", "O sorteio de teste fica disponível com as inscrições abertas ou com as regras congeladas.");
        }

        var inputs = await BuildInputsAsync(season, division, ct);
        var draw = SeasonDraw.Prepare(season.Id, division.Id, input.IsTest, inputs, GriffyDraw.NewSeed(), clock.GetUtcNow());
        db.SeasonDraws.Add(draw);
        await db.SaveChangesAsync(ct);
        return Summary(draw, season);
    }

    public async Task<DrawPresentationDto> PresentationAsync(Guid drawId, CancellationToken ct)
    {
        var draw = await db.SeasonDraws.AsNoTracking().FirstOrDefaultAsync(d => d.Id == drawId, ct) ?? throw new NotFoundException("Sorteio não encontrado.");
        var season = await db.Seasons.AsNoTracking().FirstAsync(s => s.Id == draw.SeasonId, ct);
        var version = await db.GameVersions.AsNoTracking().Where(v => v.Id == season.GameVersionId).Select(v => v.Name).FirstAsync(ct);
        var inputs = GriffyDraw.ParseInputs(draw.InputsCanonical);
        var result = draw.Result;

        var participantIds = inputs.Pools.SelectMany(p => p.Entrants).Select(e => e.Id).ToList();
        var photos = await Competitors.ImagesAsync(db, participantIds, ct);
        var teams = await EntrantTeamsAsync(season, participantIds, ct);
        var entrants = inputs.Pools.SelectMany(p => p.Entrants)
            .Select(e => new PresentationEntrant(e.Id, e.Name, e.Platform, photos.GetValueOrDefault(e.Id),
                teams.GetValueOrDefault(e.Id).Name, teams.GetValueOrDefault(e.Id).Image)).ToList();

        var editionIds = result.Clubs.Select(c => c.ClubId).ToList();
        var clubRows = await db.ClubEditions.AsNoTracking().Where(e => editionIds.Contains(e.Id))
            .Join(db.Clubs.AsNoTracking(), e => e.ClubId, c => c.Id, (e, c) => new { e.Id, e.StarsTenths, Club = c })
            .ToListAsync(ct);
        var crestIds = clubRows.Where(r => r.Club.CrestAssetId != null).Select(r => r.Club.CrestAssetId!.Value).ToList();
        var crests = await db.Assets.AsNoTracking().Where(a => crestIds.Contains(a.Id)).ToDictionaryAsync(a => a.Id, a => a.StorageKey, ct);
        var clubs = clubRows.Select(r => new PresentationClub(
            r.Id, r.Club.Name, r.Club.ShortName, r.StarsTenths,
            r.Club.CrestAssetId is { } crest ? crests.GetValueOrDefault(crest) : null,
            r.Club.PrimaryColor, r.Club.SecondaryColor)).ToList();

        return new DrawPresentationDto(
            Summary(draw, season), season.Name, season.Edition, version, entrants, clubs, result.Groups, result.Steps,
            draw.Status == DrawStatus.Confirmed ? draw.Seed : null, season.Modality);
    }

    /// <summary>What the presentation shows next to each entrant: the UT team (Ultimate Team) or the captain (Clubs).</summary>
    private async Task<Dictionary<Guid, (string? Name, string? Image)>> EntrantTeamsAsync(Season season, List<Guid> ids, CancellationToken ct)
    {
        if (season.Modality == Modality.UltimateTeam)
        {
            var uts = await db.UltimateTeams.AsNoTracking().Where(t => t.GameVersionId == season.GameVersionId && ids.Contains(t.ParticipantId)).ToListAsync(ct);
            var crestIds = uts.Where(t => t.CrestAssetId != null).Select(t => t.CrestAssetId!.Value).ToList();
            var crests = await db.Assets.AsNoTracking().Where(a => crestIds.Contains(a.Id)).ToDictionaryAsync(a => a.Id, a => a.StorageKey, ct);
            return uts.ToDictionary(t => t.ParticipantId,
                t => ((string?)t.Name, t.CrestAssetId is { } crest ? crests.GetValueOrDefault(crest) : null));
        }

        if (season.Modality == Modality.Clubs)
        {
            var captains = await db.RosterEntries.AsNoTracking()
                .Where(e => e.SeasonId == season.Id && e.LeftAt == null && e.Role == RosterRole.Captain && ids.Contains(e.TeamId)).ToListAsync(ct);
            var captainIds = captains.Select(c => c.ParticipantId).ToList();
            var names = await Competitors.NamesAsync(db, captainIds, ct);
            var photos = await Competitors.ImagesAsync(db, captainIds, ct);
            return captains.GroupBy(c => c.TeamId).ToDictionary(g => g.Key,
                g => ((string?)names.GetValueOrDefault(g.First().ParticipantId), photos.GetValueOrDefault(g.First().ParticipantId)));
        }

        return [];
    }

    public async Task<DrawSummaryDto> ConfirmAsync(Guid drawId, CancellationToken ct)
    {
        var draw = await db.SeasonDraws.FirstOrDefaultAsync(d => d.Id == drawId, ct) ?? throw new NotFoundException("Sorteio não encontrado.");
        var season = await db.Seasons.FirstAsync(s => s.Id == draw.SeasonId, ct);
        draw.Confirm(clock.GetUtcNow());
        if (!draw.IsTest && draw.Stage is { } stage)
        {
            // DP-23: a new stage of a direct knockout, from the drawn order.
            var division = season.Division(draw.DivisionId);
            var matches = await db.Matches.Where(m => m.DivisionId == division.Id).ToListAsync(ct);
            knockout.AppendStage(season, division, draw.Result.Groups.SelectMany(g => g.ParticipantIds).ToList(), stage, matches);
        }
        else if (!draw.IsTest)
        {
            season.ApplyDraw(draw.DivisionId, draw.Id, draw.Result);
        }

        if (!draw.IsTest)
        {
            await guard.EnsureAsync(season, ct); // R8: checked again at the official draw
        }

        await db.SaveChangesAsync(ct);
        return Summary(draw, season);
    }

    /// <summary>
    /// Organizer-only redraw (decided on 30/11/2026): allowed while no match of the division has a result. The old
    /// draw stays public as "substituído" with the reason; unplayed fixtures are rebuilt after the new draw.
    /// </summary>
    public async Task<DrawSummaryDto> RedrawAsync(Guid seasonId, Guid divisionId, CancelDrawInput input, CancellationToken ct)
    {
        var season = await db.Seasons.FirstOrDefaultAsync(s => s.Id == seasonId, ct) ?? throw new NotFoundException("Campeonato não encontrado.");
        var division = season.Division(divisionId);
        var drawId = division.DrawId ?? throw new DomainValidationException("draw", "Esta divisão ainda não tem sorteio confirmado.");
        var matches = await db.Matches.Where(m => m.DivisionId == divisionId).ToListAsync(ct);
        if (matches.Any(m => m.Events.Count > 0))
        {
            throw new DomainValidationException("draw", "Já há resultado lançado nesta divisão: o sorteio não pode mais ser refeito.");
        }

        var draw = await db.SeasonDraws.FirstAsync(d => d.Id == drawId, ct);
        draw.Supersede(input.Reason, clock.GetUtcNow());
        season.UndoDraw(divisionId);
        db.Matches.RemoveRange(matches); // never played: the calendar is generated again after the new draw
        await db.SaveChangesAsync(ct);
        return Summary(draw, season);
    }

    /// <summary>
    /// DP-28 (decided on 02/12/2026): a player can join or leave until the first result of the championship. Confirmed
    /// draws stay public as "substituído" with the reason, prepared draws are cancelled, unplayed fixtures are removed
    /// and the season goes back to registration. The organizer edits the list, freezes again and runs a new draw.
    /// </summary>
    public async Task<ReopenRegistrationResult> ReopenRegistrationAsync(Guid seasonId, CancelDrawInput input, CancellationToken ct)
    {
        var season = await db.Seasons.FirstOrDefaultAsync(s => s.Id == seasonId, ct) ?? throw new NotFoundException("Campeonato não encontrado.");
        if (season.Status is not (SeasonStatus.Draw or SeasonStatus.InProgress))
        {
            throw new DomainValidationException("status", "Só é possível reabrir as inscrições depois do congelamento e antes do primeiro resultado.");
        }

        var divisionIds = season.Divisions.Select(d => d.Id).ToList();
        var matches = await db.Matches.Where(m => divisionIds.Contains(m.DivisionId)).ToListAsync(ct);
        if (matches.Any(m => m.Events.Count > 0))
        {
            throw new DomainValidationException("registrations", "Já há resultado lançado neste campeonato: as inscrições não podem mais ser reabertas.");
        }

        var now = clock.GetUtcNow();
        var draws = await db.SeasonDraws.Where(d => d.SeasonId == seasonId && !d.IsTest
            && (d.Status == DrawStatus.Confirmed || d.Status == DrawStatus.Committed)).ToListAsync(ct);
        var replaced = 0;
        foreach (var draw in draws)
        {
            if (draw.Status == DrawStatus.Committed)
            {
                draw.Cancel(input.Reason, now);
                continue;
            }

            draw.Supersede(input.Reason, now);
            replaced++;
        }

        foreach (var division in season.Divisions.Where(d => d.DrawId is not null))
        {
            season.UndoDraw(division.Id);
        }

        db.Matches.RemoveRange(matches); // never played: rebuilt after the new draw
        season.ReopenRegistration();
        await db.SaveChangesAsync(ct);
        return new ReopenRegistrationResult(season.Id, replaced);
    }

    /// <summary>
    /// DP-23: verifiable draw of the next stage of a knockout without groups (before the quarterfinals every round
    /// is drawn again; at the quarterfinals the draw defines the bracket up to the final).
    /// </summary>
    public async Task<DrawSummaryDto> PrepareStageAsync(Guid seasonId, Guid divisionId, CancellationToken ct)
    {
        var season = await db.Seasons.AsNoTracking().FirstOrDefaultAsync(s => s.Id == seasonId, ct) ?? throw new NotFoundException("Campeonato não encontrado.");
        var division = season.Division(divisionId);
        var matches = await db.Matches.AsNoTracking().Where(m => m.DivisionId == divisionId).ToListAsync(ct);
        var players = KnockoutService.NextStagePlayers(division, matches)
            ?? throw new DomainValidationException("draw", "A fase atual ainda não terminou (ou a chave já está definida até a final).");
        if (await db.SeasonDraws.AnyAsync(d => d.DivisionId == divisionId && !d.IsTest && d.Status == DrawStatus.Committed, ct))
        {
            throw new DomainValidationException("draw", "Já existe um sorteio preparado para esta divisão. Confirme ou cancele antes.");
        }

        var platformCodes = await db.Platforms.AsNoTracking().ToDictionaryAsync(p => p.Id, p => p.Code, ct);
        var names = await Competitors.NamesAsync(db, players, ct);
        var registrations = division.Registrations.ToDictionary(r => r.ParticipantId);
        var entrants = players.Select(id => new DrawEntrant(id, names.GetValueOrDefault(id, "?"), platformCodes.GetValueOrDefault(registrations[id].PlatformId, "?"))).ToList();
        var stage = KnockoutService.LastStage(division) + 1;
        var inputs = new DrawInputs(GriffyDraw.Algorithm, season.Id, division.Id, $"{season.Name} · {season.Edition}", $"{division.Name} · fase {stage}",
            [new DrawPool([.. entrants.Select(e => e.Platform).Distinct().Order(StringComparer.Ordinal)], [.. entrants], [entrants.Count])], null);
        var draw = SeasonDraw.Prepare(season.Id, division.Id, isTest: false, inputs, GriffyDraw.NewSeed(), clock.GetUtcNow(), stage);
        db.SeasonDraws.Add(draw);
        await db.SaveChangesAsync(ct);
        return Summary(draw, season);
    }

    /// <summary>Divisions whose next direct-knockout stage is waiting for a draw (DP-23).</summary>
    public async Task<IReadOnlyList<Guid>> StagesWaitingAsync(Guid seasonId, CancellationToken ct)
    {
        var season = await db.Seasons.AsNoTracking().FirstOrDefaultAsync(s => s.Id == seasonId, ct) ?? throw new NotFoundException("Campeonato não encontrado.");
        var matches = await db.Matches.AsNoTracking().Where(m => m.SeasonId == seasonId).ToListAsync(ct);
        return season.Divisions.Where(d => KnockoutService.NextStagePlayers(d, matches.Where(m => m.DivisionId == d.Id).ToList()) is not null).Select(d => d.Id).ToList();
    }

    public async Task<DrawSummaryDto> CancelAsync(Guid drawId, CancelDrawInput input, CancellationToken ct)
    {
        var draw = await db.SeasonDraws.FirstOrDefaultAsync(d => d.Id == drawId, ct) ?? throw new NotFoundException("Sorteio não encontrado.");
        var season = await db.Seasons.AsNoTracking().FirstAsync(s => s.Id == draw.SeasonId, ct);
        draw.Cancel(input.Reason, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return Summary(draw, season);
    }

    /// <summary>Canonical draw inputs from the (frozen) season: pools by platform policy, group sizes and the star pool.</summary>
    private async Task<DrawInputs> BuildInputsAsync(Season season, Division division, CancellationToken ct)
    {
        var config = division.Config;
        var platformCodes = await db.Platforms.AsNoTracking().ToDictionaryAsync(p => p.Id, p => p.Code, ct);
        var ids = division.Registrations.Select(r => r.ParticipantId).ToList();
        var names = await Competitors.NamesAsync(db, ids, ct);
        var entrants = division.Registrations
            .Select(r => new DrawEntrant(r.ParticipantId, names.GetValueOrDefault(r.ParticipantId, "?"), platformCodes.GetValueOrDefault(r.PlatformId, "?")))
            .ToDictionary(e => e.Id);

        if (entrants.Count < 2)
        {
            throw new DomainValidationException("registrations", "Inscreva pelo menos 2 participantes para sortear.");
        }

        List<DrawPool> pools;
        if (config.HasGroups)
        {
            var version = await db.GameVersions.AsNoTracking().FirstAsync(v => v.Id == season.GameVersionId, ct);
            var plan = GroupPlanner.Plan(
                division.Registrations.Select(r => new Entrant(r.ParticipantId, r.PlatformId)).ToList(),
                config.FirstStagePolicy,
                config.TargetGroupSize,
                version.CompatibilityGroups.Select(g => (IReadOnlyCollection<Guid>)g.PlatformIds).ToList(),
                division.PlatformMerges.Select(m => (IReadOnlyCollection<Guid>)m.PlatformIds).ToList());
            if (!plan.IsFeasible)
            {
                throw new DomainValidationException("draw", "A divisão tem pendências de plataforma. Resolva na aba Validação antes de sortear.");
            }

            pools = plan.Pools
                .Select(p => new DrawPool(
                    [.. p.PlatformIds.Select(id => platformCodes.GetValueOrDefault(id, "?")).Order(StringComparer.Ordinal)],
                    [.. p.ParticipantIds.Select(id => entrants[id])],
                    p.GroupSizes))
                .OrderBy(p => string.Join('+', p.Platforms), StringComparer.Ordinal)
                .ToList();
        }
        else
        {
            // Knockout: the draw gives the bracket order. Ultimate Team and Clubs leagues (D13, D14): the draw gives the order of the
            // fixtures ("confrontos"), since there is no club stage to draw.
            // E4: a league with clubs set by the organizer (the final of an event keeps the finalists' clubs) also
            // draws the order, otherwise it could never start.
            var drawsOrder = config.Format == CompetitionFormat.Knockout || !season.Modality.UsesCatalogClubs()
                || config.ClubAllocation == ClubAllocationMode.Manual;
            var order = drawsOrder ? new[] { entrants.Count } : [];
            pools = [new DrawPool([.. entrants.Values.Select(e => e.Platform).Distinct().Order(StringComparer.Ordinal)], [.. entrants.Values], order)];
        }

        DrawClubs? clubs = null;
        if (season.Modality.UsesCatalogClubs() && config.ClubAllocation == ClubAllocationMode.DrawFromStarPool)
        {
            var mode = season.Role == CompetitionRole.Parallel
                ? await db.Events.AsNoTracking().Where(e => e.Id == season.EventId).Select(e => e.ClubPool).FirstOrDefaultAsync(ct)
                : ClubPoolMode.Separate;
            clubs = mode == ClubPoolMode.Shared
                ? await SharedPoolAsync(season, division, entrants.Count, ct)
                : await StarPoolAsync(season, config, entrants.Count, tiered: mode == ClubPoolMode.Tiered, ct);
        }

        if (!config.HasGroups && config.Format != CompetitionFormat.Knockout && season.Modality.UsesCatalogClubs() && clubs is null
            && config.ClubAllocation != ClubAllocationMode.Manual)
        {
            throw new DomainValidationException("draw", "Nada a sortear nesta divisão: o formato não tem grupos e os clubes são definidos pela organização.");
        }

        return new DrawInputs(GriffyDraw.Algorithm, season.Id, division.Id, $"{season.Name} · {season.Edition}", division.Name, pools, clubs);
    }

    /// <summary>
    /// DP-03 star pool of one competition. Tiered (E3): the band starts at the competition's maximum stars and, when it
    /// is short of clubs, goes down half a star at a time below its minimum (decided on 03/12/2026).
    /// </summary>
    private async Task<DrawClubs> StarPoolAsync(Season season, DivisionConfig config, int slots, bool tiered, CancellationToken ct)
    {
        var catalog = await db.ClubEditions.AsNoTracking()
            .Where(e => e.GameVersionId == season.GameVersionId && e.IsActive)
            .Join(db.Clubs.AsNoTracking().Where(c => c.IsActive), e => e.ClubId, c => c.Id, (e, c) => new { e.Id, e.StarsTenths, c.Name })
            .ToListAsync(ct);
        catalog = [.. catalog.Where(c => config.AllowsClubInPool(c.Id, c.StarsTenths, tiered))];
        var pool = ClubPoolBuilder.Build(catalog.Select(c => new ClubCandidate(c.Id, c.StarsTenths)), slots, config.PoolFloor(tiered))
            ?? throw new DomainValidationException("clubs", "Clubes insuficientes para todos os inscritos (catálogo da versão ou clubes escolhidos).");
        var byId = catalog.ToDictionary(c => c.Id);
        DrawClub Club(ClubCandidate c) => new(c.ClubEditionId, byId[c.ClubEditionId].Name, c.StarsTenths);
        return new DrawClubs([.. pool.Guaranteed.Select(Club)], [.. pool.CutoffBand.Select(Club)], pool.CutoffSlots);
    }

    /// <summary>
    /// Shared pool (E3, decided on 03/12/2026): the first official draw of the event, made by a parallel with the most
    /// players, fixes the clubs; every other parallel draws its clubs inside that same set (never repeated inside one
    /// competition).
    /// </summary>
    private async Task<DrawClubs> SharedPoolAsync(Season season, Division division, int slots, CancellationToken ct)
    {
        var siblings = await db.Seasons.AsNoTracking()
            .Where(s => s.EventId == season.EventId && s.Id != season.Id && s.ArchivedAt == null && s.Role == CompetitionRole.Parallel)
            .ToListAsync(ct);
        siblings = [.. siblings.Where(s => s.Modality.UsesCatalogClubs())];
        var siblingIds = siblings.Select(s => s.Id).ToList();
        var fixedBy = (await db.SeasonDraws.AsNoTracking()
                .Where(d => siblingIds.Contains(d.SeasonId) && !d.IsTest && d.Status == DrawStatus.Confirmed)
                .ToListAsync(ct))
            .Where(d => d.Result.Clubs.Count > 0)
            .OrderByDescending(d => d.Result.Clubs.Count).ThenBy(d => d.CreatedAt)
            .FirstOrDefault();

        if (fixedBy is null)
        {
            var largest = siblings.SelectMany(s => s.Divisions).Select(d => d.Registrations.Count).DefaultIfEmpty(0).Max();
            if (slots < largest)
            {
                throw new DomainValidationException("clubs",
                    $"Pool compartilhado: sorteie primeiro a paralela com mais inscritos ({largest}). Ela define os clubes de todas.");
            }

            return await StarPoolAsync(season, division.Config, slots, tiered: false, ct);
        }

        var ids = fixedBy.Result.Clubs.Select(c => c.ClubId).ToHashSet();
        var published = GriffyDraw.ParseInputs(fixedBy.InputsCanonical).Clubs!;
        var pool = published.Guaranteed.Concat(published.CutoffBand).Where(c => ids.Contains(c.Id)).DistinctBy(c => c.Id).ToList();
        if (slots > pool.Count)
        {
            throw new DomainValidationException("clubs",
                $"Pool compartilhado tem {pool.Count} clubes e esta paralela tem {slots} inscritos. Ajuste as inscrições.");
        }

        return slots == pool.Count ? new DrawClubs(pool, [], 0) : new DrawClubs([], pool, slots);
    }

    private static DrawSummaryDto Summary(SeasonDraw d, Season season) => new(
        d.Id, d.SeasonId, d.DivisionId, season.Divisions.FirstOrDefault(x => x.Id == d.DivisionId)?.Name ?? "?", d.IsTest, d.Status,
        d.Commitment, d.InputsHash, d.CreatedAt, d.ConfirmedAt, d.CancelledAt, d.CancelReason);
}
