using Griffy.Application.Common;
using Griffy.Application.Teams;
using Griffy.Domain.Common;
using Griffy.Domain.Competition;
using Griffy.Domain.Draw;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Competitions;

/// <param name="CompetitorId">The player (or the Pro Clubs team).</param>
/// <param name="PlatformId">Needed only when the player has more than one platform in the profile.</param>
public sealed record DistributionEntry(Guid CompetitorId, Guid? PlatformId);

/// <param name="Mode"><c>random</c> (verifiable draw) or <c>zigzag</c> (snake by the order of the entries = the organizer's ranking).</param>
/// <param name="ByPlatform">Each platform is spread evenly between the competitions (decided on 03/12/2026).</param>
public sealed record DistributionInput(string Mode, bool ByPlatform, IReadOnlyList<DistributionEntry> Entries);

public sealed record DistributionMemberDto(Guid Id, string Name, string Platform);

public sealed record DistributionTargetDto(Guid SeasonId, string Name, IReadOnlyList<DistributionMemberDto> Members);

/// <param name="Targets">Members only after confirmation: before it the result is secret (commit-reveal).</param>
public sealed record DistributionDto(
    Guid Id,
    Guid EventId,
    DrawStatus Status,
    string Mode,
    bool ByPlatform,
    int Players,
    string Commitment,
    string InputsHash,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ConfirmedAt,
    DateTimeOffset? CancelledAt,
    string? CancelReason,
    IReadOnlyList<DistributionTargetDto> Targets);

/// <summary>
/// E3 (D20): distributes players between the parallel competitions of an event: random (verifiable, same commit-reveal
/// as the draw, published in the transparency page) or zigzag by the organizer's ranking, optionally platform by
/// platform. Confirming writes the registrations of every parallel in one transaction, through the same validation as
/// a manual registration (modality, platform, R1–R3). Manual distribution is the registration screen of each championship.
/// </summary>
public sealed class DistributionService(IAppDbContext db, TimeProvider clock, SeasonService seasons, TeamService teams)
{
    public const int MaxPlayers = 512;

    public async Task<IReadOnlyList<DistributionDto>> ListAsync(Guid eventId, CancellationToken ct)
    {
        _ = await db.Events.AsNoTracking().FirstOrDefaultAsync(e => e.Id == eventId, ct) ?? throw new NotFoundException("Evento não encontrado.");
        var list = await db.EventDistributions.AsNoTracking()
            .Where(d => d.EventId == eventId && d.Algorithm == GriffyDistribution.Algorithm).OrderByDescending(d => d.CreatedAt).ToListAsync(ct);
        return list.Select(ToDto).ToList();
    }

    public async Task<DistributionDto> PrepareAsync(Guid eventId, DistributionInput input, CancellationToken ct)
    {
        var leagueEvent = await db.Events.AsNoTracking().FirstOrDefaultAsync(e => e.Id == eventId, ct) ?? throw new NotFoundException("Evento não encontrado.");
        if (leagueEvent.IsArchived)
        {
            throw new DomainValidationException("eventId", "Evento arquivado: restaure antes de distribuir.");
        }

        if (input.Mode is not (GriffyDistribution.Random or GriffyDistribution.ZigZag))
        {
            throw new DomainValidationException("mode", "Escolha sorteio ou zigue-zague.");
        }

        if (await db.EventDistributions.AnyAsync(d => d.EventId == eventId && d.Algorithm == GriffyDistribution.Algorithm && d.Status == DrawStatus.Committed, ct))
        {
            throw new DomainValidationException("distribution", "Já existe uma distribuição preparada. Confirme ou cancele antes de preparar outra.");
        }

        var targets = await TargetsAsync(eventId, ct);
        var entries = input.Entries ?? [];
        if (entries.Count < 2 || entries.Count > MaxPlayers)
        {
            throw new DomainValidationException("entries", $"Escolha de 2 a {MaxPlayers} jogadores.");
        }

        if (entries.Select(e => e.CompetitorId).Distinct().Count() != entries.Count)
        {
            throw new DomainValidationException("entries", "Há jogadores repetidos na lista.");
        }

        var ids = entries.Select(e => e.CompetitorId).ToHashSet();
        if (targets.SelectMany(t => t.Divisions[0].Registrations).FirstOrDefault(r => ids.Contains(r.ParticipantId)) is { } taken)
        {
            throw new DomainValidationException("entries", "Há jogadores já inscritos numa das paralelas. Tire-os da lista ou da inscrição.");
        }

        var modality = targets[0].Modality;
        var (names, platforms) = await CompetitorsAsync(modality, entries, ct);
        var codes = await db.Platforms.AsNoTracking().ToDictionaryAsync(p => p.Id, p => p.Code, ct);
        var entrants = entries.Select(e => new DrawEntrant(e.CompetitorId, names[e.CompetitorId], codes.GetValueOrDefault(platforms[e.CompetitorId], "?"))).ToList();

        // By platform: one bucket per platform (ordinal by code), each keeping the ranking order of the list.
        IReadOnlyList<DistributionBucket> buckets = input.ByPlatform
            ? entrants.GroupBy(e => e.Platform).OrderBy(g => g.Key, StringComparer.Ordinal)
                .Select(g => new DistributionBucket([g.Key], [.. g])).ToList()
            : [new DistributionBucket([.. entrants.Select(e => e.Platform).Distinct().Order(StringComparer.Ordinal)], entrants)];

        var inputs = new DistributionInputs(
            GriffyDistribution.Algorithm,
            eventId,
            leagueEvent.Name,
            input.Mode,
            [.. targets.Select(t => new DistributionTarget(t.Id, $"{t.Name} · {t.Edition}"))],
            buckets);
        var distribution = EventDistribution.Prepare(eventId, inputs, platforms, GriffyDraw.NewSeed(), clock.GetUtcNow());
        db.EventDistributions.Add(distribution);
        await db.SaveChangesAsync(ct);
        return ToDto(distribution);
    }

    /// <summary>Reveals the seed and writes the registrations of every parallel, all or nothing.</summary>
    public async Task<DistributionDto> ConfirmAsync(Guid eventId, Guid id, CancellationToken ct)
    {
        var distribution = await db.EventDistributions.FirstOrDefaultAsync(d => d.Id == id && d.EventId == eventId && d.Algorithm == GriffyDistribution.Algorithm, ct)
            ?? throw new NotFoundException("Distribuição não encontrada.");
        if (distribution.Status != DrawStatus.Committed)
        {
            throw new DomainValidationException("status", "Esta distribuição já foi confirmada ou cancelada.");
        }

        var inputs = distribution.Inputs;
        var targets = await TargetsAsync(eventId, ct);
        var byId = targets.ToDictionary(t => t.Id);
        if (inputs.Targets.Any(t => !byId.ContainsKey(t.Id)) || targets.Count != inputs.Targets.Count)
        {
            throw new DomainValidationException("distribution",
                "As paralelas mudaram depois da preparação (status, arquivamento ou nova paralela). Cancele e prepare de novo.");
        }

        var platforms = distribution.Platforms;
        var result = distribution.Result;
        for (var i = 0; i < inputs.Targets.Count; i++)
        {
            var season = byId[inputs.Targets[i].Id];
            var division = season.Divisions[0];
            var registrations = division.Registrations.Select(r => new RegistrationDto(r.ParticipantId, r.PlatformId, r.ClubEditionId))
                .Concat(result.Groups[i].ParticipantIds.Select(p => new RegistrationDto(p, platforms[p], null)))
                .ToList();
            await seasons.ApplyRegistrationsAsync(season, division.Id, registrations, ct);
        }

        distribution.Confirm(clock.GetUtcNow());
        await db.SaveChangesAsync(ct);

        if (targets[0].Modality == Modality.Clubs)
        {
            foreach (var season in targets)
            {
                await teams.SeedRostersAsync(season.Id, ct); // registered teams bring their permanent squads
            }
        }

        return ToDto(distribution);
    }

    public async Task<DistributionDto> CancelAsync(Guid eventId, Guid id, string reason, CancellationToken ct)
    {
        var distribution = await db.EventDistributions.FirstOrDefaultAsync(d => d.Id == id && d.EventId == eventId && d.Algorithm == GriffyDistribution.Algorithm, ct)
            ?? throw new NotFoundException("Distribuição não encontrada.");
        distribution.Cancel(reason, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return ToDto(distribution);
    }

    /// <summary>The parallels that can still receive players: same modality, one division, registrations open.</summary>
    private async Task<List<Season>> TargetsAsync(Guid eventId, CancellationToken ct)
    {
        var targets = (await db.Seasons.Where(s => s.EventId == eventId && s.ArchivedAt == null && s.Role == CompetitionRole.Parallel).ToListAsync(ct))
            .OrderBy(s => s.CreatedAt).ThenBy(s => s.Id).ToList();
        if (targets.Count < 2)
        {
            throw new DomainValidationException("distribution", "A distribuição precisa de pelo menos duas paralelas ativas no evento.");
        }

        if (targets.Select(t => t.Modality).Distinct().Count() > 1)
        {
            throw new DomainValidationException("distribution", "A distribuição é entre paralelas da mesma modalidade.");
        }

        if (targets.FirstOrDefault(t => t.Status is not (SeasonStatus.Draft or SeasonStatus.Registration)) is { } closed)
        {
            throw new DomainValidationException("distribution", $"{closed.Name} · {closed.Edition} já fechou as inscrições.");
        }

        if (targets.FirstOrDefault(t => t.Divisions.Count != 1) is { } split)
        {
            throw new DomainValidationException("distribution", $"{split.Name} · {split.Edition} tem mais de uma divisão. A distribuição usa paralelas de divisão única.");
        }

        return targets;
    }

    /// <summary>Names and the platform of each competitor: the team's platform (Pro Clubs) or the player's.</summary>
    private async Task<(Dictionary<Guid, string> Names, Dictionary<Guid, Guid> Platforms)> CompetitorsAsync(
        Modality modality, IReadOnlyList<DistributionEntry> entries, CancellationToken ct)
    {
        var ids = entries.Select(e => e.CompetitorId).ToList();
        if (modality == Modality.Clubs)
        {
            var found = await db.Teams.AsNoTracking().Where(t => ids.Contains(t.Id) && t.ArchivedAt == null).ToListAsync(ct);
            if (found.Count != ids.Count)
            {
                throw new DomainValidationException("entries", "Há times inexistentes ou arquivados na lista.");
            }

            return (found.ToDictionary(t => t.Id, t => t.Name), found.ToDictionary(t => t.Id, t => t.PlatformId));
        }

        var people = await db.Participants.AsNoTracking().Where(p => ids.Contains(p.Id) && p.ArchivedAt == null).ToListAsync(ct);
        if (people.Count != ids.Count)
        {
            throw new DomainValidationException("entries", "Há participantes inexistentes ou arquivados na lista.");
        }

        var byId = people.ToDictionary(p => p.Id);
        var platforms = new Dictionary<Guid, Guid>();
        foreach (var entry in entries)
        {
            var person = byId[entry.CompetitorId];
            var platform = entry.PlatformId ?? (person.PlatformIds.Count == 1 ? person.PlatformIds[0] : Guid.Empty);
            if (platform == Guid.Empty || (person.PlatformIds.Count > 0 && !person.PlatformIds.Contains(platform)))
            {
                throw new DomainValidationException("entries", $"Escolha a plataforma de {person.DisplayName} (uma das plataformas do cadastro).");
            }

            platforms[entry.CompetitorId] = platform;
        }

        return (people.ToDictionary(p => p.Id, p => p.DisplayName), platforms);
    }

    private static DistributionDto ToDto(EventDistribution d)
    {
        var inputs = d.Inputs;
        var entrants = inputs.Buckets.SelectMany(b => b.Entrants).ToDictionary(e => e.Id);
        var confirmed = d.Status == DrawStatus.Confirmed;
        var result = confirmed ? d.Result : null;
        var targets = inputs.Targets.Select((t, i) => new DistributionTargetDto(t.Id, t.Name,
            result is null ? [] : [.. result.Groups[i].ParticipantIds.Select(p => new DistributionMemberDto(p, entrants[p].Name, entrants[p].Platform))])).ToList();
        // With a single platform both options give the same buckets: "by platform" shows only when it split the list.
        return new DistributionDto(d.Id, d.EventId, d.Status, inputs.Mode, inputs.Buckets.Count > 1, entrants.Count, d.Commitment, d.InputsHash, d.CreatedAt, d.ConfirmedAt, d.CancelledAt, d.CancelReason, targets);
    }
}
