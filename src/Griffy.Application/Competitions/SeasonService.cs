using Griffy.Application.Common;
using Griffy.Domain.Catalog;
using Griffy.Domain.Common;
using Griffy.Domain.Competition;
using Griffy.Domain.Competition.Engine;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Competitions;

/// <summary>
/// Championship use cases. Feasibility is always checked by the pure engine; anything the engine cannot place
/// is reported to the organizer and blocks freezing — never resolved automatically (PRD §6, DP-02).
/// </summary>
public sealed class SeasonService(IAppDbContext db, TimeProvider clock, ParticipationGuard guard)
{
    public async Task<IReadOnlyList<SeasonSummaryDto>> ListAsync(CancellationToken ct)
    {
        var versions = await db.GameVersions.AsNoTracking().ToDictionaryAsync(v => v.Id, v => v.ShortName, ct);
        var seasons = await db.Seasons.AsNoTracking().OrderByDescending(s => s.CreatedAt).ToListAsync(ct);
        return seasons.Select(s => new SeasonSummaryDto(
            s.Id, s.Name, s.Edition, s.GameVersionId, versions.GetValueOrDefault(s.GameVersionId, "?"), s.Status, s.IsDemo,
            s.Divisions.Sum(d => d.Registrations.Count), s.FrozenAt, s.IsArchived, s.Modality, s.EventType, s.EventId, s.Role)).ToList();
    }

    public async Task<SeasonDto> GetAsync(Guid id, CancellationToken ct) => ToDto(await LoadAsync(id, ct, tracking: false));

    public async Task<SeasonDto> CreateAsync(SeasonInput input, CancellationToken ct)
    {
        await EnsureGameVersionAsync(input.GameVersionId, ct);
        var season = Season.Create(input.ToData(ScoringRules.Default), clock.GetUtcNow());
        await EnsureUniqueNameAsync(season, ct);
        db.Seasons.Add(season);
        await db.SaveChangesAsync(ct);
        return ToDto(season);
    }

    public async Task<SeasonDto> UpdateAsync(Guid id, SeasonInput input, CancellationToken ct)
    {
        var season = await LoadAsync(id, ct);
        await EnsureGameVersionAsync(input.GameVersionId, ct);
        if (input.GameVersionId != season.GameVersionId && season.Divisions.Any(d => d.Registrations.Any(r => r.ClubEditionId != null)))
        {
            throw new DomainValidationException("gameVersionId", "Remova os clubes escolhidos antes de trocar a versão do jogo.");
        }

        season.Update(input.ToData(season.Rules));
        await EnsureUniqueNameAsync(season, ct);
        await SyncStandaloneEventAsync(season, ct);
        await guard.EnsureAsync(season, ct); // the modality or the R5 option may have changed
        await db.SaveChangesAsync(ct);
        return ToDto(season);
    }

    public async Task<SeasonDto> SetRegistrationsAsync(Guid id, Guid divisionId, IReadOnlyList<RegistrationDto> registrations, CancellationToken ct)
    {
        var season = await LoadAsync(id, ct);
        if (season.Role == CompetitionRole.Final && season.Qualification is not null)
        {
            throw new DomainValidationException("registrations", "Os inscritos da final vêm das vagas: use o painel da final (desistência, jogo classificatório, convites).");
        }

        await ApplyRegistrationsAsync(season, divisionId, registrations, ct);
        await db.SaveChangesAsync(ct);
        return ToDto(season);
    }

    /// <summary>
    /// Validates and applies the registrations of a division (including R1-R3) without saving, so several
    /// championships can change in one transaction (E3: distribution between parallels).
    /// </summary>
    internal async Task ApplyRegistrationsAsync(Season season, Guid divisionId, IReadOnlyList<RegistrationDto> registrations, CancellationToken ct)
    {
        if (season.Modality == Modality.Clubs)
        {
            await ApplyTeamRegistrationsAsync(season, divisionId, registrations, ct);
            return;
        }

        var participantIds = registrations.Select(r => r.ParticipantId).Distinct().ToList();
        var participants = await db.Participants.AsNoTracking().Where(p => participantIds.Contains(p.Id)).ToListAsync(ct);
        if (participants.Count != participantIds.Count)
        {
            throw new DomainValidationException("registrations", "Há participantes inexistentes.");
        }

        if (!season.IsDemo && participants.Any(p => p.IsDemo))
        {
            throw new DomainValidationException("registrations", "Participantes de demonstração só podem jogar campeonatos de demonstração.");
        }

        // Archived players are no longer offered (they stay only in the history of past championships).
        var alreadyRegistered = season.Division(divisionId).Registrations.Select(r => r.ParticipantId).ToHashSet();
        if (participants.Any(p => p.ArchivedAt != null && !alreadyRegistered.Contains(p.Id)))
        {
            throw new DomainValidationException("registrations", "Há participantes arquivados na lista. Restaure-os antes de inscrever.");
        }

        // Ultimate Team: only players with a UT team for this game version (decided on 03/12/2026).
        if (season.Modality == Modality.UltimateTeam)
        {
            var newIds = participantIds.Where(p => !alreadyRegistered.Contains(p)).ToList();
            var withTeam = await db.UltimateTeams.AsNoTracking().Where(t => t.GameVersionId == season.GameVersionId && newIds.Contains(t.ParticipantId)).Select(t => t.ParticipantId).Distinct().CountAsync(ct);
            if (withTeam != newIds.Count)
            {
                throw new DomainValidationException("registrations", "No Ultimate Team só entra quem tem time UT na versão do campeonato. Cadastre o time no participante.");
            }
        }

        // The platform comes from the player's profile: only one of the platforms registered for that player is accepted.
        var byId = participants.ToDictionary(p => p.Id);
        if (registrations.Any(r => byId[r.ParticipantId].PlatformIds.Count > 0 && !byId[r.ParticipantId].PlatformIds.Contains(r.PlatformId)))
        {
            throw new DomainValidationException("registrations", "A plataforma de cada inscrito deve ser uma das plataformas do cadastro dele.");
        }

        var platformIds = registrations.Select(r => r.PlatformId).Distinct().ToList();
        if (await db.Platforms.CountAsync(p => platformIds.Contains(p.Id), ct) != platformIds.Count)
        {
            throw new DomainValidationException("registrations", "Há plataformas inexistentes.");
        }

        var clubIds = registrations.Where(r => r.ClubEditionId != null).Select(r => r.ClubEditionId!.Value).Distinct().ToList();
        var validClubs = await db.ClubEditions.CountAsync(e => clubIds.Contains(e.Id) && e.GameVersionId == season.GameVersionId && e.IsActive, ct);
        if (validClubs != clubIds.Count)
        {
            throw new DomainValidationException("registrations", "Há clubes que não pertencem à versão do jogo deste campeonato.");
        }

        season.SetRegistrations(divisionId, registrations.Select(r => new RegistrationData(r.ParticipantId, r.PlatformId, r.ClubEditionId)).ToList());
        await guard.EnsureAsync(season, ct); // R1-R3 (D21)
    }

    /// <summary>D14: in Clubs the competitors are teams; the platform is always the team's platform.</summary>
    private async Task ApplyTeamRegistrationsAsync(Season season, Guid divisionId, IReadOnlyList<RegistrationDto> registrations, CancellationToken ct)
    {
        var teamIds = registrations.Select(r => r.ParticipantId).Distinct().ToList();
        var teams = await db.Teams.AsNoTracking().Where(t => teamIds.Contains(t.Id)).ToDictionaryAsync(t => t.Id, ct);
        if (teams.Count != teamIds.Count)
        {
            throw new DomainValidationException("registrations", "Há times inexistentes.");
        }

        if (!season.IsDemo && teams.Values.Any(t => t.IsDemo))
        {
            throw new DomainValidationException("registrations", "Times de demonstração só podem jogar campeonatos de demonstração.");
        }

        var alreadyRegistered = season.Division(divisionId).Registrations.Select(r => r.ParticipantId).ToHashSet();
        if (teams.Values.Any(t => t.ArchivedAt != null && !alreadyRegistered.Contains(t.Id)))
        {
            throw new DomainValidationException("registrations", "Há times arquivados na lista. Restaure-os antes de inscrever.");
        }

        season.SetRegistrations(divisionId, registrations.Select(r => new RegistrationData(r.ParticipantId, teams[r.ParticipantId].PlatformId, null)).ToList());
        await guard.EnsureAsync(season, ct); // squads of teams already there; new teams are checked when their squad is copied
    }

    public async Task<SeasonDto> SetPlatformMergesAsync(Guid id, Guid divisionId, IReadOnlyList<PlatformMergeDto> merges, CancellationToken ct)
    {
        var season = await LoadAsync(id, ct);
        season.SetPlatformMerges(divisionId, merges.Select(m => new PlatformMergeData(m.PlatformIds, m.PublicReason)).ToList());
        await db.SaveChangesAsync(ct);
        return ToDto(season);
    }

    /// <summary>Soft delete: hides a championship that never started. Nothing is erased; it can be restored.</summary>
    public async Task<SeasonDto> ArchiveAsync(Guid id, bool archive, CancellationToken ct)
    {
        var season = await LoadAsync(id, ct);
        if (archive)
        {
            season.Archive(clock.GetUtcNow());
        }
        else
        {
            season.Restore();
        }

        await SyncStandaloneEventAsync(season, ct);
        await guard.EnsureAsync(season, ct); // restoring holds the people again (R1); archiving releases them
        await db.SaveChangesAsync(ct);
        return ToDto(season);
    }

    /// <summary>D20: an event with a single championship follows it (name and archiving), so it never shows as a second item.</summary>
    private async Task SyncStandaloneEventAsync(Season season, CancellationToken ct)
    {
        var siblings = await db.Seasons.CountAsync(s => s.EventId == season.EventId && s.Id != season.Id, ct);
        var leagueEvent = siblings == 0 ? await db.Events.FirstOrDefaultAsync(e => e.Id == season.EventId, ct) : null;
        if (leagueEvent is null)
        {
            return;
        }

        leagueEvent.Update(season.Name, leagueEvent.Description);
        if (season.IsArchived)
        {
            leagueEvent.Archive(clock.GetUtcNow());
        }
        else
        {
            leagueEvent.Restore();
        }
    }

    public async Task<TemplateDto> ArchiveTemplateAsync(Guid id, bool archive, CancellationToken ct)
    {
        var template = await db.CompetitionTemplates.FirstOrDefaultAsync(t => t.Id == id, ct) ?? throw new NotFoundException("Modelo não encontrado.");
        if (archive)
        {
            template.Archive(clock.GetUtcNow());
        }
        else
        {
            template.Restore();
        }

        await db.SaveChangesAsync(ct);
        return ToDto(template);
    }

    public async Task<SeasonDto> OpenRegistrationAsync(Guid id, CancellationToken ct)
    {
        var season = await LoadAsync(id, ct);
        season.OpenRegistration();
        await db.SaveChangesAsync(ct);
        return ToDto(season);
    }

    public async Task<SeasonDto> BackToDraftAsync(Guid id, CancellationToken ct)
    {
        var season = await LoadAsync(id, ct);
        season.BackToDraft();
        await db.SaveChangesAsync(ct);
        return ToDto(season);
    }

    public async Task<SeasonDto> CloseAndFreezeAsync(Guid id, CancellationToken ct)
    {
        var season = await LoadAsync(id, ct);
        var preview = await PreviewAsync(season, ct);
        if (!preview.CanFreeze)
        {
            throw new DomainValidationException("preview", string.Join(" ", preview.Divisions.SelectMany(d => d.Issues)));
        }

        season.CloseRegistrationAndFreeze(clock.GetUtcNow());
        await Griffy.Application.Regulations.RegulationService.FreezeAsync(db, season, clock.GetUtcNow(), ct);
        await db.SaveChangesAsync(ct);
        return ToDto(season);
    }

    public async Task<SeasonDto> CloneAsync(Guid id, CloneInput input, CancellationToken ct) => ToDto(await CloneSeasonAsync(id, input, null, ct));

    /// <summary>Clone used by events (D20): a new parallel competition with the same configuration, inside the event.</summary>
    internal async Task<Season> CloneSeasonAsync(Guid id, CloneInput input, Guid? eventId, CancellationToken ct)
    {
        var source = await LoadAsync(id, ct, tracking: false);
        var versionId = input.GameVersionId ?? source.GameVersionId;
        await EnsureGameVersionAsync(versionId, ct);
        var data = new SeasonData(input.Name, input.Edition, versionId, source.Description, null, null, source.IsDemo, source.Rules,
            source.Divisions.OrderBy(d => d.Order).Select(d => new DivisionData(null, d.Name, d.Config)).ToList(), source.Category,
            source.Modality, source.SquadRules, source.EventType, source.ScheduleOverrides, source.ClubsRules, source.KeepActiveUntilFinished);
        var clone = Season.Create(data, clock.GetUtcNow(), clonedFrom: source.Id);
        if (eventId is { } targetEvent)
        {
            clone.MoveToEvent(targetEvent, CompetitionRole.Parallel);
        }

        await EnsureUniqueNameAsync(clone, ct);

        if (input.IncludeRegistrations)
        {
            // Participants and platforms only. Clubs, results, statistics and validations are never copied.
            var sourceDivisions = source.Divisions.OrderBy(d => d.Order).ToList();
            var targetDivisions = clone.Divisions.OrderBy(d => d.Order).ToList();
            for (var i = 0; i < sourceDivisions.Count; i++)
            {
                clone.SetRegistrations(targetDivisions[i].Id,
                    sourceDivisions[i].Registrations.Select(r => new RegistrationData(r.ParticipantId, r.PlatformId, null)).ToList());
            }
        }

        db.Seasons.Add(clone);
        await guard.EnsureAsync(clone, ct);
        await db.SaveChangesAsync(ct);
        return clone;
    }

    public async Task<TemplateDto> SaveAsTemplateAsync(Guid id, string name, CancellationToken ct)
    {
        var season = await LoadAsync(id, ct, tracking: false);
        var template = CompetitionTemplate.FromSeason(name, season, clock.GetUtcNow());
        if (await db.CompetitionTemplates.AnyAsync(t => t.Name == template.Name, ct))
        {
            throw new DomainValidationException("name", "Já existe um modelo com este nome.");
        }

        db.CompetitionTemplates.Add(template);
        await db.SaveChangesAsync(ct);
        return ToDto(template);
    }

    public async Task<IReadOnlyList<TemplateDto>> ListTemplatesAsync(CancellationToken ct) =>
        (await db.CompetitionTemplates.AsNoTracking().OrderBy(t => t.Name).ToListAsync(ct)).Select(ToDto).ToList();

    public async Task<SeasonDto> CreateFromTemplateAsync(FromTemplateInput input, CancellationToken ct)
    {
        var template = await db.CompetitionTemplates.AsNoTracking().FirstOrDefaultAsync(t => t.Id == input.TemplateId, ct)
            ?? throw new NotFoundException("Modelo não encontrado.");
        if (template.ArchivedAt is not null)
        {
            throw new DomainValidationException("templateId", "Este modelo está arquivado. Restaure-o para usar.");
        }

        await EnsureGameVersionAsync(input.GameVersionId, ct);
        var data = new SeasonData(input.Name, input.Edition, input.GameVersionId, null, null, null, false, template.Rules,
            template.Divisions.Select(d => new DivisionData(null, d.Name, d.Config)).ToList());
        var season = Season.Create(data, clock.GetUtcNow());
        await EnsureUniqueNameAsync(season, ct);
        db.Seasons.Add(season);
        await db.SaveChangesAsync(ct);
        return ToDto(season);
    }

    public async Task<SeasonPreviewDto> PreviewAsync(Guid id, CancellationToken ct) => await PreviewAsync(await LoadAsync(id, ct, tracking: false), ct);

    private async Task<SeasonPreviewDto> PreviewAsync(Season season, CancellationToken ct)
    {
        var platforms = await db.Platforms.AsNoTracking().ToDictionaryAsync(p => p.Id, p => p.Name, ct);
        var version = await db.GameVersions.AsNoTracking().FirstAsync(v => v.Id == season.GameVersionId, ct);
        var compatibility = version.CompatibilityGroups.Select(g => (IReadOnlyCollection<Guid>)g.PlatformIds).ToList();
        var catalog = await db.ClubEditions.AsNoTracking()
            .Where(e => e.GameVersionId == season.GameVersionId && e.IsActive)
            .Select(e => new ClubCandidate(e.Id, e.StarsTenths)).ToListAsync(ct);
        string Names(IEnumerable<Guid> ids) => string.Join(", ", ids.Select(id => platforms.GetValueOrDefault(id, "?")));

        // E3: a parallel of a tiered event may go below its minimum stars when its band is short of clubs.
        var tiered = season.Role == CompetitionRole.Parallel
            && await db.Events.AsNoTracking().AnyAsync(e => e.Id == season.EventId && e.ClubPool == ClubPoolMode.Tiered, ct);

        var divisions = new List<DivisionPreviewDto>();
        foreach (var division in season.Divisions.OrderBy(d => d.Order))
        {
            var config = division.Config;
            var issues = new List<string>();
            var entrants = division.Registrations.Select(r => new Entrant(r.ParticipantId, r.PlatformId)).ToList();
            var merges = division.PlatformMerges.Select(m => (IReadOnlyCollection<Guid>)m.PlatformIds).ToList();
            var groupSize = config.HasGroups ? config.TargetGroupSize : Math.Max(2, entrants.Count);
            var plan = GroupPlanner.Plan(entrants, config.FirstStagePolicy, groupSize, compatibility, merges);

            foreach (var issue in plan.Issues)
            {
                issues.Add(issue.Code switch
                {
                    PlanIssueCode.InsufficientEntrants =>
                        $"{Names(issue.PlatformIds)}: jogadores insuficientes para a 1ª fase na mesma plataforma. Autorize unir a uma plataforma do grupo de crossplay (em Validação › Exceções de plataforma) ou mude a política da fase.",
                    PlanIssueCode.MergeNotCompatible =>
                        $"{Names(issue.PlatformIds)}: essas plataformas não têm crossplay nesta versão do jogo e não podem ser unidas.",
                    _ => "Tamanho de grupo inválido.",
                });
            }

            if (entrants.Count < 2)
            {
                issues.Add(season.Modality == Modality.Clubs ? "Inscreva pelo menos 2 times." : "Inscreva pelo menos 2 participantes.");
            }

            if (season.Role == CompetitionRole.Final && season.Qualification is not null && !season.QualificationComplete)
            {
                issues.Add("Vagas da final ainda não definidas: encerre os campeonatos de origem e resolva empates e desistências.");
            }

            if (season.Modality == Modality.Clubs && entrants.Count > 0)
            {
                // D14: every team needs a valid squad (limits, goalkeeper, captain) before the freeze.
                var teamIds = entrants.Select(e => e.ParticipantId).ToList();
                var teamNames = await Competitors.NamesAsync(db, teamIds, ct);
                var entries = await db.RosterEntries.AsNoTracking().Where(e => e.SeasonId == season.Id && e.LeftAt == null).ToListAsync(ct);
                foreach (var team in teamIds)
                {
                    issues.AddRange(Griffy.Domain.Teams.RosterRules.Issues(teamNames.GetValueOrDefault(team, "?"), season.ClubsRules ?? Griffy.Domain.Teams.ClubsRules.Default,
                        entries.Where(e => e.TeamId == team).ToList()));
                }
            }

            if (!config.HasGroups && plan.Pools.Count > 1)
            {
                issues.Add("Este formato tem uma única tabela/chave, mas a política da 1ª fase separa os inscritos por plataforma. Use \"plataformas compatíveis\" ou autorize a união.");
            }

            var groupMatches = 0;
            var qualifiers = 0;
            if (config.HasGroups)
            {
                foreach (var size in plan.Pools.SelectMany(p => p.GroupSizes))
                {
                    groupMatches += RoundRobin.MatchCount(size, config.HomeAndAway);
                    qualifiers += Math.Min(config.QualifiersPerGroup, size);
                }
            }
            else if (config.Format == CompetitionFormat.League)
            {
                groupMatches = RoundRobin.MatchCount(entrants.Count, config.HomeAndAway);
            }

            if (config.Format == CompetitionFormat.Knockout)
            {
                qualifiers = entrants.Count;
            }

            var knockoutMatches = 0;
            var byes = 0;
            if (config.HasKnockout && config.Format == CompetitionFormat.GroupsThenKnockout && plan.Pools.SelectMany(p => p.GroupSizes).Any(size => size <= config.QualifiersPerGroup))
            {
                issues.Add("Há grupos com menos jogadores do que classificados por grupo.");
            }

            if (config.HasKnockout && qualifiers >= 2)
            {
                var bracket = Knockout.Build(Enumerable.Range(0, qualifiers).Select(_ => Guid.NewGuid()).ToList(), config.Knockout);
                knockoutMatches = bracket.Ties.Sum(t => t.Legs);
                byes = bracket.Byes.Count;
            }
            else if (config.HasKnockout && entrants.Count >= 2)
            {
                issues.Add("O mata-mata precisa de pelo menos 2 classificados.");
            }

            ClubPoolPreviewDto? clubPool = null;
            var catalogClubs = season.Modality.UsesCatalogClubs();
            if (catalogClubs && config.ClubAllocation == ClubAllocationMode.DrawFromStarPool && entrants.Count > 0)
            {
                var allowed = catalog.Where(c => config.AllowsClubInPool(c.ClubEditionId, c.StarsTenths, tiered)).ToList();
                var pool = ClubPoolBuilder.Build(allowed, entrants.Count, config.PoolFloor(tiered));
                if (pool is null)
                {
                    issues.Add(config.ClubPool is null
                        ? $"Catálogo insuficiente: {allowed.Count} clubes ativos em {version.ShortName} para {entrants.Count} inscritos."
                        : $"Clubes escolhidos insuficientes: {allowed.Count} válidos para {entrants.Count} inscritos. Marque mais clubes.");
                }
                else
                {
                    clubPool = new ClubPoolPreviewDto(pool.Guaranteed.Count, pool.CutoffStarsTenths, pool.CutoffBand.Count, pool.CutoffSlots);
                }
            }
            else if (catalogClubs && config.ClubAllocation == ClubAllocationMode.Manual && division.Registrations.Any(r => r.ClubEditionId is null))
            {
                issues.Add("Modo manual: escolha o clube de todos os inscritos.");
            }

            divisions.Add(new DivisionPreviewDto(
                division.Id,
                division.Name,
                entrants.Count,
                entrants.GroupBy(e => e.PlatformId).Select(g => new PlatformCountDto(platforms.GetValueOrDefault(g.Key, "?"), g.Count())).OrderByDescending(p => p.Entrants).ToList(),
                plan.Pools.Select(p => new PoolPreviewDto(p.PlatformIds.Select(id => platforms.GetValueOrDefault(id, "?")).ToList(), p.ParticipantIds.Count, p.GroupSizes)).ToList(),
                groupMatches,
                qualifiers,
                knockoutMatches,
                byes,
                clubPool,
                issues,
                PrizeSplit.Calculate(config.EntryFeeCents, entrants.Count)));
        }

        return new SeasonPreviewDto(divisions.All(d => d.Issues.Count == 0), divisions);
    }

    private async Task<Season> LoadAsync(Guid id, CancellationToken ct, bool tracking = true)
    {
        var query = tracking ? db.Seasons : db.Seasons.AsNoTracking();
        return await query.FirstOrDefaultAsync(s => s.Id == id, ct) ?? throw new NotFoundException("Campeonato não encontrado.");
    }

    private async Task EnsureGameVersionAsync(Guid id, CancellationToken ct)
    {
        if (!await db.GameVersions.AnyAsync(v => v.Id == id, ct))
        {
            throw new DomainValidationException("gameVersionId", "Versão do jogo não encontrada.");
        }
    }

    private async Task EnsureUniqueNameAsync(Season season, CancellationToken ct)
    {
        if (await db.Seasons.AnyAsync(s => s.Id != season.Id && s.Name == season.Name && s.Edition == season.Edition, ct))
        {
            throw new DomainValidationException("edition", "Já existe um campeonato com este nome e edição.");
        }
    }

    private static SeasonDto ToDto(Season s) => new(
        s.Id, s.Name, s.Edition, s.GameVersionId, s.Description, s.StartDate, s.EndDate, s.Status, s.IsDemo, s.Rules,
        s.Divisions.OrderBy(d => d.Order).Select(d => new DivisionDto(
            d.Id, d.Name, d.Order, d.Config,
            d.Registrations.Select(r => new RegistrationDto(r.ParticipantId, r.PlatformId, r.ClubEditionId)).ToList(),
            d.PlatformMerges.Select(m => new PlatformMergeDto(m.PlatformIds, m.PublicReason)).ToList())).ToList(),
        s.FrozenAt, s.FrozenConfigHash, s.ClonedFromSeasonId, s.Category, s.FinishedAt, s.Modality, s.SquadRules, s.EventType, s.Schedule, s.ClubsRules, s.EventId, s.Role, s.KeepActiveUntilFinished);

    private static TemplateDto ToDto(CompetitionTemplate t) => new(t.Id, t.Name, t.Rules, t.Divisions, t.CreatedAt, t.ArchivedAt is not null);
}
