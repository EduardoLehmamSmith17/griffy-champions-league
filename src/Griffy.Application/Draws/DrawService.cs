using Griffy.Application.Common;
using Griffy.Domain.Common;
using Griffy.Domain.Competition;
using Griffy.Domain.Competition.Engine;
using Griffy.Domain.Draw;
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

public sealed record PresentationEntrant(Guid Id, string Name, string Platform, string? PhotoPath);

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
    string? Seed);

public sealed record PrepareDrawInput(Guid DivisionId, bool IsTest);

public sealed record CancelDrawInput(string Reason);

/// <summary>
/// Verifiable draw use cases (PRD §7, D7, ADR-003). Official draws: one active per division, inputs + commitment
/// published on preparation, seed + result published and applied on confirmation, cancellation visible publicly.
/// Test draws use the same algorithm but are never published nor applied.
/// </summary>
public sealed class DrawService(IAppDbContext db, TimeProvider clock)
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
        var photos = await db.Participants.AsNoTracking().Where(p => participantIds.Contains(p.Id) && p.PhotoAssetId != null)
            .Join(db.Assets.AsNoTracking(), p => p.PhotoAssetId, a => a.Id, (p, a) => new { p.Id, a.StorageKey })
            .ToDictionaryAsync(x => x.Id, x => x.StorageKey, ct);
        var entrants = inputs.Pools.SelectMany(p => p.Entrants)
            .Select(e => new PresentationEntrant(e.Id, e.Name, e.Platform, photos.GetValueOrDefault(e.Id))).ToList();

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
            draw.Status == DrawStatus.Confirmed ? draw.Seed : null);
    }

    public async Task<DrawSummaryDto> ConfirmAsync(Guid drawId, CancellationToken ct)
    {
        var draw = await db.SeasonDraws.FirstOrDefaultAsync(d => d.Id == drawId, ct) ?? throw new NotFoundException("Sorteio não encontrado.");
        var season = await db.Seasons.FirstAsync(s => s.Id == draw.SeasonId, ct);
        draw.Confirm(clock.GetUtcNow());
        if (!draw.IsTest)
        {
            season.ApplyDraw(draw.DivisionId, draw.Id, draw.Result);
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
        var names = await db.Participants.AsNoTracking().Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.DisplayName, ct);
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
            pools = [new DrawPool([.. entrants.Values.Select(e => e.Platform).Distinct().Order(StringComparer.Ordinal)], [.. entrants.Values], [])];
        }

        DrawClubs? clubs = null;
        if (config.ClubAllocation == ClubAllocationMode.DrawFromStarPool)
        {
            var catalog = await db.ClubEditions.AsNoTracking()
                .Where(e => e.GameVersionId == season.GameVersionId && e.IsActive && e.StarsTenths >= config.MinimumStarsTenths)
                .Join(db.Clubs.AsNoTracking().Where(c => c.IsActive), e => e.ClubId, c => c.Id, (e, c) => new { e.Id, e.StarsTenths, c.Name })
                .ToListAsync(ct);
            var pool = ClubPoolBuilder.Build(catalog.Select(c => new ClubCandidate(c.Id, c.StarsTenths)), entrants.Count, config.MinimumStarsTenths)
                ?? throw new DomainValidationException("clubs", "Catálogo de clubes insuficiente para todos os inscritos nesta versão do jogo.");
            var byId = catalog.ToDictionary(c => c.Id);
            DrawClub Club(ClubCandidate c) => new(c.ClubEditionId, byId[c.ClubEditionId].Name, c.StarsTenths);
            clubs = new DrawClubs([.. pool.Guaranteed.Select(Club)], [.. pool.CutoffBand.Select(Club)], pool.CutoffSlots);
        }

        if (!config.HasGroups && clubs is null)
        {
            throw new DomainValidationException("draw", "Nada a sortear nesta divisão: o formato não tem grupos e os clubes são definidos pela organização.");
        }

        return new DrawInputs(GriffyDraw.Algorithm, season.Id, division.Id, $"{season.Name} · {season.Edition}", division.Name, pools, clubs);
    }

    private static DrawSummaryDto Summary(SeasonDraw d, Season season) => new(
        d.Id, d.SeasonId, d.DivisionId, season.Divisions.FirstOrDefault(x => x.Id == d.DivisionId)?.Name ?? "?", d.IsTest, d.Status,
        d.Commitment, d.InputsHash, d.CreatedAt, d.ConfirmedAt, d.CancelledAt, d.CancelReason);
}
