using Griffy.Application.Common;
using Griffy.Application.Matches;
using Griffy.Application.Publishing;
using Griffy.Application.Teams;
using Griffy.Domain.Common;
using Griffy.Domain.Competition;
using Griffy.Domain.Competition.Engine;
using Griffy.Domain.Draw;
using Griffy.Domain.Matches;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Competitions;

public sealed record FinalSlotDto(
    SlotKind Kind,
    Guid? SourceSeasonId,
    string? Source,
    int Number,
    Guid? ParticipantId,
    string? Name,
    bool Substitute,
    string? Pending,
    IReadOnlyList<FinalCandidateDto> Tied);

public sealed record FinalCandidateDto(Guid Id, string Name);

public sealed record FinalDecisionDto(Guid Id, FinalDecisionKind Kind, Guid ParticipantId, string Name, IReadOnlyList<FinalCandidateDto> Tied, string PublicNote, DateTimeOffset CreatedAt, bool IsActive);

/// <param name="NeedClub">Finalists waiting for a new club (club conflict, D23).</param>
public sealed record FinalDto(
    Guid SeasonId,
    string Name,
    SeasonStatus Status,
    QualificationRules Rules,
    bool Complete,
    IReadOnlyList<FinalSlotDto> Slots,
    IReadOnlyList<FinalDecisionDto> Decisions,
    IReadOnlyList<FinalCandidateDto> NeedClub,
    Guid? PendingClubDrawId);

public sealed record DeclineInput(Guid ParticipantId, string PublicNote);

public sealed record PlayoffInput(IReadOnlyList<Guid> Tied, Guid WinnerId, string PublicNote);

/// <summary>
/// E4 (D20, D23, ADR-008): the final of an event. Its slots are resolved from the other competitions of the event
/// (top N of each, best N between them by normalized criteria, invites), automatically when they close. Every filled
/// slot is registered in the final at once, so the finalist stays held in the modality until the final ends (R4).
/// Declines, R1 conflicts and qualifier matches are public. The final can only be frozen with every slot defined.
/// </summary>
public sealed class FinalService(IAppDbContext db, TimeProvider clock, SeasonService seasons, TeamService teams, ParticipationGuard guard)
{
    public async Task<FinalDto> GetAsync(Guid eventId, CancellationToken ct)
    {
        var final = await FinalAsync(eventId, tracking: false, ct);
        return await ToDtoAsync(final, await ResolveAsync(final, ct), ct);
    }

    public async Task<FinalDto> SetRulesAsync(Guid eventId, QualificationRules rules, CancellationToken ct)
    {
        var final = await FinalAsync(eventId, tracking: true, ct);
        if (final.Modality.UsesCatalogClubs() && rules.ClubConflict != ClubConflictRule.GeneralRedraw && rules.Invites.Count > 0)
        {
            throw new DomainValidationException("invites",
                "Convidado não traz clube: em Clubes reais, convites só com a regra \"novo sorteio geral\" de clubes.");
        }

        var sources = await db.Seasons.CountAsync(s => s.EventId == eventId && s.Id != final.Id && s.ArchivedAt == null
            && s.Role == CompetitionRole.Parallel && s.Modality == final.Modality, ct);
        if (rules.Slots(sources) is < 2 or > QualificationRules.MaxSlots)
        {
            throw new DomainValidationException("perCompetition", $"Com {sources} chave(s), estas regras dão {rules.Slots(sources)} vaga(s): a final precisa de 2 a {QualificationRules.MaxSlots}.");
        }

        final.SetQualification(rules with { Invites = [.. rules.Invites] });
        final.ApplyClubConflictRule(rules.ClubConflict);
        await SyncFinalAsync(final, ct);
        return await GetAsync(eventId, ct);
    }

    public async Task<FinalDto> DeclineAsync(Guid eventId, DeclineInput input, CancellationToken ct)
    {
        var final = await FinalAsync(eventId, tracking: true, ct);
        EnsureOpen(final);
        db.FinalDecisions.Add(FinalDecision.Decline(final.Id, input.ParticipantId, input.PublicNote, clock.GetUtcNow()));
        await SyncFinalAsync(final, ct);
        return await GetAsync(eventId, ct);
    }

    public async Task<FinalDto> PlayoffAsync(Guid eventId, PlayoffInput input, CancellationToken ct)
    {
        var final = await FinalAsync(eventId, tracking: true, ct);
        EnsureOpen(final);
        db.FinalDecisions.Add(FinalDecision.Playoff(final.Id, input.Tied, input.WinnerId, input.PublicNote, clock.GetUtcNow()));
        await SyncFinalAsync(final, ct);
        return await GetAsync(eventId, ct);
    }

    public async Task<FinalDto> RevokeAsync(Guid eventId, Guid decisionId, CancellationToken ct)
    {
        var final = await FinalAsync(eventId, tracking: true, ct);
        EnsureOpen(final);
        var decision = await db.FinalDecisions.FirstOrDefaultAsync(d => d.Id == decisionId && d.FinalSeasonId == final.Id, ct)
            ?? throw new NotFoundException("Decisão não encontrada.");
        decision.Revoke(clock.GetUtcNow());
        await SyncFinalAsync(final, ct);
        return await GetAsync(eventId, ct);
    }

    public async Task<FinalDto> SyncAsync(Guid eventId, CancellationToken ct)
    {
        var final = await FinalAsync(eventId, tracking: true, ct);
        await SyncFinalAsync(final, ct);
        return await GetAsync(eventId, ct);
    }

    /// <summary>Called when a competition closes: the final of its event (if any) takes the new qualified players.</summary>
    public async Task OnCompetitionClosedAsync(Guid eventId, CancellationToken ct)
    {
        var final = await db.Seasons.FirstOrDefaultAsync(s => s.EventId == eventId && s.Role == CompetitionRole.Final && s.ArchivedAt == null, ct);
        if (final?.Qualification is not null)
        {
            await SyncFinalAsync(final, ct);
        }
    }

    /// <summary>D23: verifiable draw of new clubs (same stars) for the finalists in conflict.</summary>
    public async Task<FinalDto> PrepareClubDrawAsync(Guid eventId, CancellationToken ct)
    {
        var final = await FinalAsync(eventId, tracking: false, ct);
        EnsureOpen(final);
        if (await db.EventDistributions.AnyAsync(d => d.EventId == eventId && d.Algorithm == GriffyClubDraw.Algorithm && d.Status == DrawStatus.Committed, ct))
        {
            throw new DomainValidationException("clubs", "Já existe um sorteio de clubes preparado. Confirme ou cancele antes.");
        }

        var resolution = await ResolveAsync(final, ct);
        var need = NeedClub(final, resolution);
        if (need.Count == 0)
        {
            throw new DomainValidationException("clubs", "Nenhum finalista precisa de clube novo.");
        }

        var taken = final.Divisions[0].Registrations.Where(r => r.ClubEditionId is not null).Select(r => r.ClubEditionId!.Value).ToHashSet();
        var sourceClubs = resolution.SourceRegistrations;
        taken.UnionWith(need.Select(id => sourceClubs[id].ClubEditionId).OfType<Guid>()); // a new club, never the one in conflict
        var catalog = await db.ClubEditions.AsNoTracking().Where(e => e.GameVersionId == final.GameVersionId && e.IsActive)
            .Join(db.Clubs.AsNoTracking().Where(c => c.IsActive), e => e.ClubId, c => c.Id, (e, c) => new { e.Id, e.StarsTenths, c.Name })
            .ToListAsync(ct);
        var starsOf = catalog.ToDictionary(c => c.Id, c => c.StarsTenths);
        var names = await Competitors.NamesAsync(db, need, ct);
        var codes = await db.Platforms.AsNoTracking().ToDictionaryAsync(p => p.Id, p => p.Code, ct);

        var bands = need.GroupBy(id => starsOf.GetValueOrDefault(sourceClubs[id].ClubEditionId ?? Guid.Empty)).Select(g =>
        {
            var free = catalog.Where(c => c.StarsTenths == g.Key && !taken.Contains(c.Id)).Select(c => new DrawClub(c.Id, c.Name, c.StarsTenths)).ToList();
            if (free.Count < g.Count())
            {
                throw new DomainValidationException("clubs",
                    $"Faltam clubes livres de {g.Key / 10m:0.#}★ para {g.Count()} finalistas. Use espelho ou novo sorteio geral.");
            }

            return new ClubDrawBand(g.Key, [.. g.Select(id => new DrawEntrant(id, names.GetValueOrDefault(id, "?"), codes.GetValueOrDefault(sourceClubs[id].PlatformId, "?")))], free);
        }).ToList();

        var leagueEvent = await db.Events.AsNoTracking().FirstAsync(e => e.Id == eventId, ct);
        db.EventDistributions.Add(EventDistribution.PrepareClubDraw(eventId,
            new ClubDrawInputs(GriffyClubDraw.Algorithm, eventId, leagueEvent.Name, final.Id, bands), GriffyDraw.NewSeed(), clock.GetUtcNow()));
        await db.SaveChangesAsync(ct);
        return await GetAsync(eventId, ct);
    }

    public async Task<FinalDto> ConfirmClubDrawAsync(Guid eventId, Guid drawId, CancellationToken ct)
    {
        var final = await FinalAsync(eventId, tracking: true, ct);
        EnsureOpen(final);
        var draw = await db.EventDistributions.FirstOrDefaultAsync(d => d.Id == drawId && d.EventId == eventId && d.Algorithm == GriffyClubDraw.Algorithm, ct)
            ?? throw new NotFoundException("Sorteio de clubes não encontrado.");
        draw.Confirm(clock.GetUtcNow());
        await SyncFinalAsync(final, ct, draw.Result.Clubs.ToDictionary(c => c.ParticipantId, c => c.ClubId));
        return await GetAsync(eventId, ct);
    }

    public async Task<FinalDto> CancelClubDrawAsync(Guid eventId, Guid drawId, string reason, CancellationToken ct)
    {
        var draw = await db.EventDistributions.FirstOrDefaultAsync(d => d.Id == drawId && d.EventId == eventId && d.Algorithm == GriffyClubDraw.Algorithm, ct)
            ?? throw new NotFoundException("Sorteio de clubes não encontrado.");
        draw.Cancel(reason, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return await GetAsync(eventId, ct);
    }

    /// <summary>Writes the filled slots into the final (R4) and keeps the completeness flag; nothing changes after the freeze.</summary>
    private async Task SyncFinalAsync(Season final, CancellationToken ct, IReadOnlyDictionary<Guid, Guid>? newClubs = null)
    {
        if (final.Status is not (SeasonStatus.Draft or SeasonStatus.Registration) || final.Qualification is null)
        {
            await db.SaveChangesAsync(ct);
            return;
        }

        var resolution = await ResolveAsync(final, ct);

        // Decided on 03/12/2026: a qualified player that another championship of the modality holds (R1) passes the slot on.
        if (final.Modality != Modality.Clubs)
        {
            var exclude = resolution.Sources.Keys.Append(final.Id).ToHashSet();
            for (var round = 0; round < 10; round++)
            {
                var filled = resolution.Slots.Where(x => x.Filled && x.Kind != SlotKind.Invite).Select(x => x.ParticipantId!.Value).ToList();
                var blocked = await guard.ActiveElsewhereAsync(final.Modality, filled, exclude, ct);
                if (blocked.Count == 0)
                {
                    break;
                }

                foreach (var (person, where) in blocked)
                {
                    db.FinalDecisions.Add(FinalDecision.Decline(final.Id, person, $"R1: já joga {where}; a vaga passa ao próximo.", clock.GetUtcNow()));
                }

                await db.SaveChangesAsync(ct);
                resolution = await ResolveAsync(final, ct);
            }
        }

        var slots = resolution.Slots;
        var complete = slots.All(x => x.Filled);
        var rule = final.Qualification.ClubConflict;
        var carryClubs = final.Modality.UsesCatalogClubs() && rule != ClubConflictRule.GeneralRedraw;
        var need = complete && carryClubs ? NeedClub(final, resolution) : [];
        var current = final.Divisions[0].Registrations.ToDictionary(r => r.ParticipantId);
        var invitePlatforms = await InvitePlatformsAsync(final, slots, ct);

        var registrations = new List<RegistrationDto>();
        foreach (var slot in slots.Where(x => x.Filled))
        {
            var id = slot.ParticipantId!.Value;
            var origin = resolution.SourceRegistrations.GetValueOrDefault(id);
            var platform = origin?.PlatformId ?? invitePlatforms[id];
            registrations.Add(new RegistrationDto(id, platform, carryClubs && (complete || rule == ClubConflictRule.Mirror)
                ? ClubFor(id, origin?.ClubEditionId, need, current.GetValueOrDefault(id)?.ClubEditionId, newClubs)
                : null));
        }

        await seasons.ApplyRegistrationsAsync(final, final.Divisions[0].Id, registrations, ct);
        final.MarkQualification(complete);
        await db.SaveChangesAsync(ct);
        if (final.Modality == Modality.Clubs)
        {
            // R4 for the squads: the finalist teams bring their players. DP-57: a team that got a slot passed on keeps
            // the players who already play another Pro Clubs championship (allowed in both).
            var substitutes = slots.Where(x => x.Filled && x.Substitute).Select(x => x.ParticipantId!.Value).ToHashSet();
            await teams.SeedRostersAsync(final.Id, ct, substitutes);
        }
    }

    /// <summary>The source club, or for a finalist in conflict the club drawn for them (null until the club draw).</summary>
    private static Guid? ClubFor(Guid id, Guid? sourceClub, HashSet<Guid> need, Guid? currentClub, IReadOnlyDictionary<Guid, Guid>? newClubs)
    {
        if (!need.Contains(id))
        {
            return sourceClub;
        }

        if (newClubs is not null && newClubs.TryGetValue(id, out var drawn))
        {
            return drawn;
        }

        return currentClub is { } kept && kept != sourceClub ? kept : null;
    }

    private static HashSet<Guid> NeedClub(Season final, Resolution resolution)
    {
        var rules = final.Qualification!;
        var campaigns = resolution.Sources.Values.SelectMany(x => x.Campaigns).ToDictionary(x => x.Key, x => x.Value);
        var finalists = resolution.Slots
            .Where(x => x.ParticipantId is { } id && resolution.SourceRegistrations.ContainsKey(id))
            .Select(x => x.ParticipantId!.Value)
            .Select(id => (id, resolution.SourceRegistrations[id].ClubEditionId, campaigns.GetValueOrDefault(id) ?? new NormalizedCampaign(id, 0, 0, 3, 0, 0)))
            .ToList();
        return [.. ClubConflicts.NeedNewClub(rules.ClubConflict, finalists, rules.Criteria)];
    }

    private async Task<Dictionary<Guid, Guid>> InvitePlatformsAsync(Season final, IReadOnlyList<FinalSlot> slots, CancellationToken ct)
    {
        var invites = slots.Where(s => s.Kind == SlotKind.Invite).Select(s => s.ParticipantId!.Value).ToList();
        if (final.Modality == Modality.Clubs)
        {
            return await db.Teams.AsNoTracking().Where(t => invites.Contains(t.Id)).ToDictionaryAsync(t => t.Id, t => t.PlatformId, ct);
        }

        var people = await db.Participants.AsNoTracking().Where(p => invites.Contains(p.Id)).ToListAsync(ct);
        if (people.Count != invites.Count || people.Any(p => p.PlatformIds.Count == 0))
        {
            throw new DomainValidationException("invites", "Convidado inexistente ou sem plataforma no cadastro.");
        }

        return people.ToDictionary(p => p.Id, p => p.PlatformIds[0]);
    }

    /// <summary>The slots of the final from the competitions of its event (same modality) and the active decisions.</summary>
    private Task<Resolution> ResolveAsync(Season final, CancellationToken ct) => ResolveAsync(db, final, ct);

    /// <summary>Same resolution, for the public events.json (E5: the slots and decisions of a final are public).</summary>
    internal static async Task<IReadOnlyList<FinalSlot>> PublicSlotsAsync(IAppDbContext db, Season final, CancellationToken ct) =>
        (await ResolveAsync(db, final, ct)).Slots;

    private static async Task<Resolution> ResolveAsync(IAppDbContext db, Season final, CancellationToken ct)
    {
        var rules = final.Qualification ?? QualificationRules.Default;
        var sourceSeasons = (await db.Seasons.AsNoTracking()
                .Where(s => s.EventId == final.EventId && s.Id != final.Id && s.ArchivedAt == null && s.Role == CompetitionRole.Parallel && s.Modality == final.Modality)
                .ToListAsync(ct))
            .OrderBy(s => s.CreatedAt).ThenBy(s => s.Id).ToList();
        var rankings = new List<CompetitionRanking>();
        foreach (var source in sourceSeasons)
        {
            rankings.Add(await CompetitionRankings.BuildAsync(db, source, rules.Criteria, ct));
        }

        var decisions = await db.FinalDecisions.Where(d => d.FinalSeasonId == final.Id).ToListAsync(ct);
        decisions.AddRange(db.FinalDecisions.Local.Where(d => d.FinalSeasonId == final.Id && decisions.All(x => x.Id != d.Id)));
        var active = decisions.Where(d => d.IsActive).ToList();
        var slots = QualificationResolver.Resolve(rules, rankings,
            [.. active.Where(d => d.Kind == FinalDecisionKind.Decline).Select(d => new FinalDeclineData(d.ParticipantId, d.PublicNote))],
            [.. active.Where(d => d.Kind == FinalDecisionKind.PlayoffWinner).Select(d => new PlayoffDecision(d.Tied, d.ParticipantId))]);
        var registrations = sourceSeasons.SelectMany(x => x.Divisions[0].Registrations)
            .GroupBy(r => r.ParticipantId).ToDictionary(g => g.Key, g => g.First());
        return new Resolution(slots, rankings.ToDictionary(r => r.SeasonId), registrations);
    }

    internal sealed record Resolution(
        IReadOnlyList<FinalSlot> Slots,
        IReadOnlyDictionary<Guid, CompetitionRanking> Sources,
        IReadOnlyDictionary<Guid, Registration> SourceRegistrations);

    private async Task<FinalDto> ToDtoAsync(Season final, Resolution resolution, CancellationToken ct)
    {
        var (slots, sources) = (resolution.Slots, resolution.Sources);
        var decisions = await db.FinalDecisions.AsNoTracking().Where(d => d.FinalSeasonId == final.Id).OrderBy(d => d.CreatedAt).ToListAsync(ct);
        var ids = slots.SelectMany(s => s.Tied.Append(s.ParticipantId ?? Guid.Empty))
            .Concat(decisions.SelectMany(d => d.Tied.Append(d.ParticipantId)))
            .Concat(final.Divisions[0].Registrations.Select(r => r.ParticipantId))
            .Where(id => id != Guid.Empty).Distinct().ToList();
        var names = await Competitors.NamesAsync(db, ids, ct);
        FinalCandidateDto C(Guid id) => new(id, names.GetValueOrDefault(id, "?"));
        var rules = final.Qualification ?? QualificationRules.Default;
        var needClub = final.Qualification is not null && final.Modality.UsesCatalogClubs() && rules.ClubConflict is ClubConflictRule.CampaignPriority or ClubConflictRule.ConflictDraw
            ? final.Divisions[0].Registrations.Where(r => r.ClubEditionId is null).Select(r => C(r.ParticipantId)).ToList()
            : [];
        var pendingDraw = await db.EventDistributions.AsNoTracking()
            .Where(d => d.EventId == final.EventId && d.Algorithm == GriffyClubDraw.Algorithm && d.Status == DrawStatus.Committed)
            .Select(d => (Guid?)d.Id).FirstOrDefaultAsync(ct);

        return new FinalDto(final.Id, $"{final.Name} · {final.Edition}", final.Status, rules, final.QualificationComplete,
            [.. slots.Select(s => new FinalSlotDto(s.Kind, s.SourceSeasonId, s.SourceSeasonId is { } src && sources.TryGetValue(src, out var r) ? r.Name : null,
                s.Number, s.ParticipantId, s.ParticipantId is { } p ? names.GetValueOrDefault(p, "?") : null, s.Substitute, s.Pending, [.. s.Tied.Select(C)]))],
            [.. decisions.Select(d => new FinalDecisionDto(d.Id, d.Kind, d.ParticipantId, names.GetValueOrDefault(d.ParticipantId, "?"), [.. d.Tied.Select(C)], d.PublicNote, d.CreatedAt, d.IsActive))],
            needClub, pendingDraw);
    }

    private async Task<Season> FinalAsync(Guid eventId, bool tracking, CancellationToken ct)
    {
        var query = tracking ? db.Seasons : db.Seasons.AsNoTracking();
        return await query.FirstOrDefaultAsync(s => s.EventId == eventId && s.Role == CompetitionRole.Final && s.ArchivedAt == null, ct)
            ?? throw new NotFoundException("Este evento não tem final.");
    }

    private static void EnsureOpen(Season final)
    {
        if (final.Status is not (SeasonStatus.Draft or SeasonStatus.Registration))
        {
            throw new DomainValidationException("status", "A final já foi congelada: as vagas não mudam mais.");
        }
    }
}

/// <summary>
/// E4: final order of a competition (decided on 03/12/2026): confirmed podium, then the phase reached in the knockout,
/// then the league table or the normalized campaign of every official match.
/// </summary>
public static class CompetitionRankings
{
    public static async Task<CompetitionRanking> BuildAsync(IAppDbContext db, Season season, IReadOnlyList<NormalizedCriterion> criteria, CancellationToken ct)
    {
        var name = $"{season.Name} · {season.Edition}";
        if (season.Status != SeasonStatus.Finished)
        {
            return new CompetitionRanking(season.Id, name, false, [], new Dictionary<Guid, NormalizedCampaign>());
        }

        var division = season.Divisions[0];
        var ids = division.Registrations.Select(r => r.ParticipantId).ToList();
        var matches = await db.Matches.AsNoTracking().Where(m => m.SeasonId == season.Id && m.DivisionId == division.Id).ToListAsync(ct);
        var penalties = await db.PointPenalties.AsNoTracking().Where(x => x.SeasonId == season.Id && x.RevokedAt == null).ToListAsync(ct);
        var results = matches.Select(m => m.OfficialResult).OfType<MatchResult>().ToList();
        var table = StandingsCalculator.Calculate(ids, results, season.Rules, MatchService.PenaltiesOf(penalties, division.Id));
        var ratings = criteria.Contains(NormalizedCriterion.GriffyRating)
            ? await PublicStatsBuilder.CurrentRatingsAsync(db, season.Modality, ct)
            : new Dictionary<Guid, RatingEntry>();
        var campaigns = table.ToDictionary(r => r.ParticipantId, r => new NormalizedCampaign(r.ParticipantId, r.Played, r.Points, season.Rules.PointsWin, r.GoalsFor, r.GoalsAgainst,
            (decimal)(ratings.TryGetValue(r.ParticipantId, out var rating) ? rating.Rating : GriffyRating.Initial)));

        var podium = await db.TitleRecords.AsNoTracking()
            .Where(t => t.SeasonId == season.Id && t.RevokedAt == null && t.DivisionId == division.Id)
            .OrderBy(t => t.Position).Select(t => t.ParticipantId).ToListAsync(ct);

        var phase = new Dictionary<Guid, int>();
        if (division.Bracket.Count > 0)
        {
            var states = BracketProgress.Resolve(division.Bracket, KnockoutService.Legs(division.Bracket, matches.Where(m => m.Stage == MatchStage.Knockout).ToList()));
            foreach (var tie in division.Bracket)
            {
                if (states.TryGetValue(tie.Id, out var state))
                {
                    foreach (var id in new[] { state.Home, state.Away }.OfType<Guid>())
                    {
                        phase[id] = Math.Max(phase.GetValueOrDefault(id), tie.RoundOrder);
                    }
                }
            }
        }

        var leagueTable = division.Config.Format == CompetitionFormat.League ? table.Select(r => r.ParticipantId).ToList() : null;
        return new CompetitionRanking(season.Id, name, true, CompetitionRanking.Order(podium, phase, leagueTable, campaigns, criteria), campaigns);
    }
}
