using Griffy.Application.Assets;
using Griffy.Application.Common;
using Griffy.Domain.Assets;
using Griffy.Domain.Common;
using Griffy.Domain.Competition;
using Griffy.Domain.Competition.Engine;
using Griffy.Domain.Matches;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Matches;

public sealed record MatchSideDto(Guid ParticipantId, string Name, string Platform, string? PhotoPath, string? Club, string? CrestPath);

public sealed record ResultEventDto(
    int Sequence,
    ResultEventType Type,
    int? HomeGoals,
    int? AwayGoals,
    Guid? ShootoutWinnerId,
    Guid? WalkoverWinnerId,
    string? PublicReason,
    string? PrivateNote,
    DateTimeOffset RecordedAt);

public sealed record EvidenceDto(Guid Id, bool IsPhoto, string? Url, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt, EvidenceKind Kind = EvidenceKind.Result, Guid? ParticipantId = null);

public sealed record MatchDto(
    Guid Id,
    Guid DivisionId,
    MatchStage Stage,
    string? GroupName,
    int Round,
    int Leg,
    DateOnly? Deadline,
    MatchState State,
    MatchSideDto Home,
    MatchSideDto Away,
    int? HomeGoals,
    int? AwayGoals,
    Guid? ShootoutWinnerId,
    IReadOnlyList<ResultEventDto> Events,
    IReadOnlyList<EvidenceDto> Evidence,
    string? TieId,
    string? RoundName,
    int Legs,
    DateTimeOffset? ScheduledAt = null,
    bool WalkoverPending = false,
    IReadOnlyList<Guid>? CheckedIn = null);

public sealed record StandingTableDto(Guid DivisionId, string Division, string? Group, IReadOnlyList<StandingRowDto> Rows);

public sealed record StandingRowDto(
    int Position,
    Guid ParticipantId,
    string Name,
    int Played,
    int Wins,
    int Draws,
    int Losses,
    int GoalsFor,
    int GoalsAgainst,
    int GoalDifference,
    int Points,
    TieBreaker? DecidedBy,
    bool UnresolvedTie,
    int PenaltyPoints);

public sealed record ScoreInput(int HomeGoals, int AwayGoals, Guid? ShootoutWinnerId, string? PublicReason, string? PrivateNote);

public sealed record WalkoverInput(Guid WinnerId, string PublicReason);

public sealed record VoidInput(string PublicReason);

public sealed record EvidenceLinkInput(string Url);

/// <summary>D16: kick-off typed as São Paulo wall-clock time ("2026-12-05T20:00"); null clears it.</summary>
public sealed record ScheduleInput(DateTime? LocalTime);

/// <summary>D16: who showed up when the pending walkover is confirmed.</summary>
public sealed record PendingWalkoverInput(Guid WinnerId);

/// <summary>D16 short tournament grid. Times are São Paulo wall-clock times.</summary>
public sealed record GridInput(DateTime Start, int IntervalMinutes, int Simultaneous, DateTime? PeriodEnd, bool Apply);

public sealed record GridMatchDto(Guid Id, string Home, string Away, int Round, string? GroupName);

public sealed record GridSlotDto(int Number, DateTimeOffset Start, DateTimeOffset End, IReadOnlyList<GridMatchDto> Matches);

public sealed record GridPlanDto(IReadOnlyList<GridSlotDto> Slots, DateTimeOffset End, bool Fits, IReadOnlyList<string> Issues, int MatchMinutes, bool Applied);

/// <summary>Fixed result (decided on 30/11/2026): double defeat 0 x 3 and 3 points lost by each player.</summary>
public sealed record CollusionInput(string PublicReason);

/// <summary>Anti-game ("segurar o resultado"): the offender loses 1 x 0.</summary>
public sealed record AntiGameInput(Guid OffenderId, string PublicReason);

/// <summary>Exclusion (repeat offence or withdrawal): every remaining match becomes a walkover for the opponent (DP-07).</summary>
public sealed record ExcludeInput(Guid ParticipantId, string PublicReason);

/// <summary>
/// Fixtures, results and standings (PRD §8). Results are append-only events (ADR-002); standings are always derived
/// from official results with the season's frozen rules. Each change is published automatically.
/// </summary>
public sealed class MatchService(IAppDbContext db, IImageProcessor images, TimeProvider clock, KnockoutService knockout)
{
    public async Task<IReadOnlyList<MatchDto>> GenerateFixturesAsync(Guid seasonId, Guid divisionId, CancellationToken ct)
    {
        var season = await LoadTrackedSeasonAsync(seasonId, ct);
        if (season.Status != SeasonStatus.InProgress)
        {
            throw new DomainValidationException("status", "O calendário é gerado depois do sorteio oficial confirmado.");
        }

        var division = season.Division(divisionId);
        if (await db.Matches.AnyAsync(m => m.DivisionId == divisionId, ct))
        {
            throw new DomainValidationException("fixtures", "Esta divisão já tem calendário.");
        }

        if (division.Config.Format == CompetitionFormat.Knockout)
        {
            // DP-23: knockout without groups starts from the drawn order.
            knockout.StartDirect(season, division, []);
        }
        else
        {
            db.Matches.AddRange(FixtureGenerator.FirstStage(season, division));
        }

        await db.SaveChangesAsync(ct);
        return await ListAsync(seasonId, ct);
    }

    public async Task<IReadOnlyList<MatchDto>> ListAsync(Guid seasonId, CancellationToken ct)
    {
        var season = await LoadSeasonAsync(seasonId, ct);
        var matches = await db.Matches.AsNoTracking().Where(m => m.SeasonId == seasonId)
            .OrderBy(m => m.Round).ThenBy(m => m.GroupName).ToListAsync(ct);
        return await ToDtosAsync(season, matches, ct);
    }

    public async Task<MatchDto> ConfirmAsync(Guid matchId, ScoreInput input, CancellationToken ct) =>
        await MutateAsync(matchId, (m, _, level) => m.Confirm(input.HomeGoals, input.AwayGoals, input.ShootoutWinnerId, input.PrivateNote, clock.GetUtcNow(), level(input)), ct);

    public async Task<MatchDto> CorrectAsync(Guid matchId, ScoreInput input, CancellationToken ct) =>
        await MutateAsync(matchId, (m, _, level) => m.Correct(input.HomeGoals, input.AwayGoals, input.ShootoutWinnerId, input.PublicReason ?? string.Empty, input.PrivateNote, clock.GetUtcNow(), level(input)), ct);

    public async Task<MatchDto> WalkoverAsync(Guid matchId, WalkoverInput input, CancellationToken ct) =>
        await MutateAsync(matchId, (m, season, _) => m.Walkover(input.WinnerId, season.Rules, input.PublicReason, clock.GetUtcNow()), ct);

    /// <summary>D16: sets (or clears) the kick-off of a match without result.</summary>
    public async Task<MatchDto> ScheduleAsync(Guid matchId, ScheduleInput input, CancellationToken ct)
    {
        var match = await db.Matches.FirstOrDefaultAsync(m => m.Id == matchId, ct) ?? throw new NotFoundException("Partida não encontrada.");
        var season = await LoadSeasonAsync(match.SeasonId, ct);
        if (season.Status != SeasonStatus.InProgress)
        {
            throw new DomainValidationException("status", "Horários só mudam com o campeonato em andamento.");
        }

        match.ScheduleAt(input.LocalTime is { } local ? LeagueTime.FromLocal(local) : null);
        await db.SaveChangesAsync(ct);
        return await GetAsync(season.Id, matchId, ct);
    }

    /// <summary>D16: one click turns a pending walkover into an official walkover (audited like every write).</summary>
    public async Task<MatchDto> ConfirmPendingWalkoverAsync(Guid matchId, PendingWalkoverInput input, CancellationToken ct) =>
        await MutateAsync(matchId, (m, season, _) => m.ConfirmPendingWalkover(input.WinnerId, season.Rules, season.Schedule.ToleranceMinutes, clock.GetUtcNow()), ct);

    /// <summary>
    /// D16 short tournament: places every match without result in a grid (preview), and sets the kick-offs when
    /// <see cref="GridInput.Apply"/> is true and the event fits.
    /// </summary>
    public async Task<GridPlanDto> GridAsync(Guid seasonId, GridInput input, CancellationToken ct)
    {
        var season = await LoadSeasonAsync(seasonId, ct);
        if (season.EventType != EventType.ShortTournament)
        {
            throw new DomainValidationException("eventType", "A grade automática é do tiro curto. Em eventos longos, marque o horário de cada partida.");
        }

        if (season.Status != SeasonStatus.InProgress)
        {
            throw new DomainValidationException("status", "A grade é montada depois do calendário gerado.");
        }

        var matches = await db.Matches.Where(m => m.SeasonId == seasonId).ToListAsync(ct);
        var open = matches.Where(m => m.State == MatchState.Scheduled).ToList();
        var order = open.Select((m, i) => new GridMatch(m.Id, m.HomeId, m.AwayId, m.Round + (m.Stage == MatchStage.Knockout ? 1000 : 0), i)).ToList();
        var schedule = season.Schedule;
        var plan = ShortEventGrid.Build(order,
            new GridSettings(LeagueTime.FromLocal(input.Start), schedule.MatchMinutes, input.IntervalMinutes, input.Simultaneous,
                input.PeriodEnd is { } end ? LeagueTime.FromLocal(end) : null),
            schedule.MaxIntervalMinutes);

        var applied = false;
        if (input.Apply)
        {
            if (!plan.Fits)
            {
                throw new DomainValidationException("grid", string.Join(' ', plan.Issues));
            }

            foreach (var (id, at) in plan.Times)
            {
                open.Single(m => m.Id == id).ScheduleAt(at);
            }

            await db.SaveChangesAsync(ct);
            applied = true;
        }

        var names = await NamesAsync(season, ct);
        var byId = open.ToDictionary(m => m.Id);
        return new GridPlanDto(
            [.. plan.Slots.Select(s => new GridSlotDto(s.Number, s.Start, s.End, [.. s.MatchIds.Select(id => byId[id]).Select(m =>
                new GridMatchDto(m.Id, names.GetValueOrDefault(m.HomeId, "?"), names.GetValueOrDefault(m.AwayId, "?"), m.Round, m.GroupName))]))],
            plan.End, plan.Fits, plan.Issues, schedule.MatchMinutes, applied);
    }

    public async Task<MatchDto> VoidAsync(Guid matchId, VoidInput input, CancellationToken ct) =>
        await MutateAsync(matchId, (m, _, _) => m.Void(input.PublicReason, clock.GetUtcNow()), ct);

    public async Task<MatchDto> CollusionAsync(Guid matchId, CollusionInput input, CancellationToken ct) =>
        await MutateAsync(matchId, (m, season, _) =>
        {
            var now = clock.GetUtcNow();
            m.DoubleDefeat(input.PublicReason, now);
            foreach (var player in new[] { m.HomeId, m.AwayId })
            {
                db.PointPenalties.Add(PointPenalty.Create(season.Id, m.DivisionId, player, m.Id, PointPenalty.CollusionPoints, input.PublicReason, now));
            }
        }, ct);

    public async Task<MatchDto> AntiGameAsync(Guid matchId, AntiGameInput input, CancellationToken ct) =>
        await MutateAsync(matchId, (m, _, _) => m.Forfeit(input.OffenderId, input.PublicReason, clock.GetUtcNow()), ct);

    /// <summary>Every scheduled match of the player becomes a walkover for the opponent, with the public reason.</summary>
    public async Task<IReadOnlyList<MatchDto>> ExcludeAsync(Guid seasonId, ExcludeInput input, CancellationToken ct)
    {
        var season = await LoadTrackedSeasonAsync(seasonId, ct);
        if (season.Status != SeasonStatus.InProgress)
        {
            throw new DomainValidationException("status", "Exclusão só com o campeonato em andamento.");
        }

        var division = season.Divisions.FirstOrDefault(d => d.Registrations.Any(r => r.ParticipantId == input.ParticipantId))
            ?? throw new DomainValidationException("participantId", "Jogador não inscrito neste campeonato.");
        var reason = $"Exclusão do campeonato: {input.PublicReason}";
        var matches = await db.Matches.Where(m => m.DivisionId == division.Id).ToListAsync(ct);
        var now = clock.GetUtcNow();
        foreach (var m in matches.Where(m => m.State == MatchState.Scheduled && (m.HomeId == input.ParticipantId || m.AwayId == input.ParticipantId)))
        {
            m.Walkover(m.HomeId == input.ParticipantId ? m.AwayId : m.HomeId, season.Rules, reason, now);
        }

        knockout.Advance(season, division, matches);
        await db.SaveChangesAsync(ct);
        return await ListAsync(seasonId, ct);
    }

    /// <summary>Generates the knockout of a "groups then knockout" division from the final group standings (DP-22).</summary>
    public async Task<IReadOnlyList<MatchDto>> GenerateKnockoutAsync(Guid seasonId, Guid divisionId, CancellationToken ct)
    {
        await knockout.GenerateAsync(seasonId, divisionId, ct);
        return await ListAsync(seasonId, ct);
    }

    public async Task<MatchDto> AddPhotoAsync(Guid matchId, Stream content, CancellationToken ct)
    {
        var match = await db.Matches.AsNoTracking().FirstOrDefaultAsync(m => m.Id == matchId, ct) ?? throw new NotFoundException("Partida não encontrada.");
        var processed = await images.ProcessAsync(content, AssetKind.ParticipantPhoto, ct);
        db.MatchEvidence.Add(MatchEvidence.Photo(matchId, processed.Content, clock.GetUtcNow()));
        await db.SaveChangesAsync(ct);
        return await GetAsync(match.SeasonId, matchId, ct);
    }

    /// <summary>D13: private screenshot of one player's Ultimate Team squad (only in Ultimate Team championships).</summary>
    public async Task<MatchDto> AddSquadPhotoAsync(Guid matchId, Guid participantId, Stream content, CancellationToken ct)
    {
        var match = await db.Matches.AsNoTracking().FirstOrDefaultAsync(m => m.Id == matchId, ct) ?? throw new NotFoundException("Partida não encontrada.");
        var modality = await db.Seasons.AsNoTracking().Where(s => s.Id == match.SeasonId).Select(s => s.Modality).FirstAsync(ct);
        if (modality != Modality.UltimateTeam)
        {
            throw new DomainValidationException("kind", "Print do elenco só existe em campeonatos de Ultimate Team.");
        }

        if (participantId != match.HomeId && participantId != match.AwayId)
        {
            throw new DomainValidationException("participantId", "O print do elenco deve ser de um dos jogadores da partida.");
        }

        var processed = await images.ProcessAsync(content, AssetKind.ParticipantPhoto, ct);
        db.MatchEvidence.Add(MatchEvidence.SquadPhoto(matchId, participantId, processed.Content, clock.GetUtcNow()));
        await db.SaveChangesAsync(ct);
        return await GetAsync(match.SeasonId, matchId, ct);
    }

    /// <summary>D17: private print of the Clubs match sheet (only when the championship uses individual statistics).</summary>
    public async Task<MatchDto> AddSheetPhotoAsync(Guid matchId, Stream content, CancellationToken ct)
    {
        var match = await db.Matches.AsNoTracking().FirstOrDefaultAsync(m => m.Id == matchId, ct) ?? throw new NotFoundException("Partida não encontrada.");
        var season = await db.Seasons.AsNoTracking().FirstAsync(s => s.Id == match.SeasonId, ct);
        if (!Griffy.Domain.Teams.SheetRules.IsOn(season))
        {
            throw new DomainValidationException("kind", "Print da súmula só existe em campeonatos de Clubs com estatísticas individuais.");
        }

        var processed = await images.ProcessAsync(content, AssetKind.ParticipantPhoto, ct);
        db.MatchEvidence.Add(MatchEvidence.SheetPhoto(matchId, processed.Content, clock.GetUtcNow()));
        await db.SaveChangesAsync(ct);
        return await GetAsync(match.SeasonId, matchId, ct);
    }

    public async Task<MatchDto> AddLinkAsync(Guid matchId, EvidenceLinkInput input, CancellationToken ct)
    {
        var match = await db.Matches.AsNoTracking().FirstOrDefaultAsync(m => m.Id == matchId, ct) ?? throw new NotFoundException("Partida não encontrada.");
        db.MatchEvidence.Add(MatchEvidence.Link(matchId, input.Url, clock.GetUtcNow()));
        await db.SaveChangesAsync(ct);
        return await GetAsync(match.SeasonId, matchId, ct);
    }

    /// <summary>Private evidence image (admin only; never published).</summary>
    public async Task<byte[]> EvidenceImageAsync(Guid evidenceId, CancellationToken ct) =>
        await db.MatchEvidence.AsNoTracking().Where(e => e.Id == evidenceId && e.Image != null).Select(e => e.Image!).FirstOrDefaultAsync(ct)
        ?? throw new NotFoundException("Evidência não encontrada.");

    public async Task<IReadOnlyList<StandingTableDto>> StandingsAsync(Guid seasonId, CancellationToken ct)
    {
        var season = await LoadSeasonAsync(seasonId, ct);
        var matches = await db.Matches.AsNoTracking().Where(m => m.SeasonId == seasonId && m.Stage != MatchStage.Knockout).ToListAsync(ct);
        var names = await NamesAsync(season, ct);
        var penalties = await db.PointPenalties.AsNoTracking().Where(x => x.SeasonId == seasonId && x.RevokedAt == null).ToListAsync(ct);
        return BuildStandings(season, matches, names, penalties);
    }

    /// <param name="penalties">Active point penalties of the season (subtracted in the division tables).</param>
    public static IReadOnlyList<StandingTableDto> BuildStandings(Season season, IReadOnlyList<Match> matches, IReadOnlyDictionary<Guid, string> names, IReadOnlyList<PointPenalty>? penalties = null)
    {
        var tables = new List<StandingTableDto>();
        foreach (var division in season.Divisions.OrderBy(d => d.Order))
        {
            IEnumerable<(string? Group, IReadOnlyCollection<Guid> Members)> sets = division.Config.HasGroups
                ? division.Groups.Select(g => ((string?)g.Name, (IReadOnlyCollection<Guid>)g.ParticipantIds))
                : [(null, division.Registrations.Select(r => r.ParticipantId).ToList())];

            foreach (var (group, members) in sets)
            {
                var results = matches.Where(m => m.DivisionId == division.Id && m.GroupName == group)
                    .Select(m => m.OfficialResult).OfType<MatchResult>().ToList();
                var rows = StandingsCalculator.Calculate(members, results, season.Rules, PenaltiesOf(penalties, division.Id)).Select(r => new StandingRowDto(
                    r.Position, r.ParticipantId, names.GetValueOrDefault(r.ParticipantId, "?"), r.Played, r.Wins, r.Draws, r.Losses,
                    r.GoalsFor, r.GoalsAgainst, r.GoalDifference, r.Points, r.DecidedBy, r.UnresolvedTie, r.PenaltyPoints)).ToList();
                tables.Add(new StandingTableDto(division.Id, division.Name, group, rows));
            }
        }

        return tables;
    }

    /// <summary>Active penalty points per player of one division.</summary>
    public static Dictionary<Guid, int> PenaltiesOf(IReadOnlyList<PointPenalty>? penalties, Guid divisionId) =>
        (penalties ?? []).Where(x => x.DivisionId == divisionId && x.IsActive)
            .GroupBy(x => x.ParticipantId).ToDictionary(g => g.Key, g => g.Sum(x => x.Points));

    private async Task<MatchDto> MutateAsync(Guid matchId, Action<Match, Season, Func<ScoreInput, bool>> change, CancellationToken ct)
    {
        var match = await db.Matches.FirstOrDefaultAsync(m => m.Id == matchId, ct) ?? throw new NotFoundException("Partida não encontrada.");
        var season = await LoadTrackedSeasonAsync(match.SeasonId, ct);
        if (season.Status != SeasonStatus.InProgress)
        {
            throw new DomainValidationException("status", "Campeonato encerrado: resultados só mudam por ação auditada.");
        }

        var division = season.Division(match.DivisionId);
        if (match.Stage != MatchStage.Knockout && division.Bracket.Count > 0)
        {
            throw new DomainValidationException("knockout", "O mata-mata já foi gerado com esta classificação: resultados da fase de grupos não mudam mais.");
        }

        // Tracked: the knockout progression may schedule (or rebuild unplayed) ties in the same save.
        var divisionMatches = await db.Matches.Where(m => m.DivisionId == division.Id).ToListAsync(ct);
        var tie = division.Bracket.FirstOrDefault(t => t.Id == match.TieId);
        bool Level(ScoreInput input) => KnockoutService.LevelOnAggregate(
            match, input.HomeGoals, input.AwayGoals, input.ShootoutWinnerId, tie, divisionMatches.Where(m => m.TieId == match.TieId).ToList());

        // Penalties tied to a punished result follow it: any later change (correction, WO, void) revokes them.
        var linked = await db.PointPenalties.Where(x => x.MatchId == match.Id && x.RevokedAt == null).ToListAsync(ct);
        change(match, season, Level);
        if (match.State != MatchState.DoubleDefeat)
        {
            linked.ForEach(x => x.Revoke(clock.GetUtcNow()));
        }

        if (match.Stage == MatchStage.Knockout)
        {
            knockout.Advance(season, division, divisionMatches);
        }

        await db.SaveChangesAsync(ct);
        return await GetAsync(season.Id, matchId, ct);
    }

    private async Task<MatchDto> GetAsync(Guid seasonId, Guid matchId, CancellationToken ct)
    {
        var season = await LoadSeasonAsync(seasonId, ct);
        var match = await db.Matches.AsNoTracking().FirstAsync(m => m.Id == matchId, ct);
        return (await ToDtosAsync(season, [match], ct))[0];
    }

    /// <summary>Tracked: the knockout progression may add ties (repechages, next stage) to the division bracket.</summary>
    private async Task<Season> LoadTrackedSeasonAsync(Guid seasonId, CancellationToken ct) =>
        await db.Seasons.FirstOrDefaultAsync(s => s.Id == seasonId, ct) ?? throw new NotFoundException("Campeonato não encontrado.");

    private async Task<Season> LoadSeasonAsync(Guid seasonId, CancellationToken ct) =>
        await db.Seasons.AsNoTracking().FirstOrDefaultAsync(s => s.Id == seasonId, ct) ?? throw new NotFoundException("Campeonato não encontrado.");

    private async Task<Dictionary<Guid, string>> NamesAsync(Season season, CancellationToken ct)
    {
        var ids = season.Divisions.SelectMany(d => d.Registrations).Select(r => r.ParticipantId).ToList();
        return await Competitors.NamesAsync(db, ids, ct);
    }

    private async Task<IReadOnlyList<MatchDto>> ToDtosAsync(Season season, IReadOnlyList<Match> matches, CancellationToken ct)
    {
        var registrations = season.Divisions.SelectMany(d => d.Registrations).ToDictionary(r => r.ParticipantId);
        var ids = registrations.Keys.ToList();
        var people = await db.Participants.AsNoTracking().Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
        var teams = season.Modality == Modality.Clubs
            ? await db.Teams.AsNoTracking().Where(t => ids.Contains(t.Id)).ToDictionaryAsync(t => t.Id, ct)
            : [];
        var photoIds = people.Values.Where(p => p.PhotoAssetId != null).Select(p => p.PhotoAssetId!.Value).ToList();
        var editionIds = registrations.Values.Where(r => r.ClubEditionId != null).Select(r => r.ClubEditionId!.Value).ToList();
        var clubs = await db.ClubEditions.AsNoTracking().Where(e => editionIds.Contains(e.Id))
            .Join(db.Clubs.AsNoTracking(), e => e.ClubId, c => c.Id, (e, c) => new { e.Id, c.Name, c.CrestAssetId })
            .ToDictionaryAsync(x => x.Id, ct);
        var assetIds = photoIds.Concat(clubs.Values.Where(c => c.CrestAssetId != null).Select(c => c.CrestAssetId!.Value))
            .Concat(teams.Values.Where(t => t.CrestAssetId != null).Select(t => t.CrestAssetId!.Value)).ToList();
        var assets = await db.Assets.AsNoTracking().Where(a => assetIds.Contains(a.Id)).ToDictionaryAsync(a => a.Id, a => a.StorageKey, ct);
        var platforms = await db.Platforms.AsNoTracking().ToDictionaryAsync(p => p.Id, p => p.Code, ct);
        var ultimateTeams = await Publishing.UltimateTeamIndex.BuildAsync(db, ct);
        var matchIds = matches.Select(m => m.Id).ToList();
        var evidence = await db.MatchEvidence.AsNoTracking().Where(e => matchIds.Contains(e.MatchId))
            .Select(e => new { e.Id, e.MatchId, IsPhoto = e.Image != null, e.Url, e.CreatedAt, e.ExpiresAt, e.Kind, e.ParticipantId }).ToListAsync(ct);
        var checkIns = await db.MatchCheckIns.AsNoTracking().Where(c => matchIds.Contains(c.MatchId)).ToListAsync(ct); // D18

        MatchSideDto Side(Guid id)
        {
            var person = people.GetValueOrDefault(id);
            var registration = registrations.GetValueOrDefault(id);
            var club = registration?.ClubEditionId is { } edition ? clubs.GetValueOrDefault(edition) : null;
            if (teams.GetValueOrDefault(id) is { } clubsTeam)
            {
                // D14: a Clubs team shows its crest as the picture and its abbreviation as the "club".
                var crestPath = clubsTeam.CrestAssetId is { } teamCrest ? assets.GetValueOrDefault(teamCrest) : null;
                return new MatchSideDto(id, clubsTeam.Name, registration is null ? "?" : platforms.GetValueOrDefault(registration.PlatformId, "?"),
                    crestPath, clubsTeam.ShortName, crestPath);
            }

            var team = ultimateTeams.Of(season, id);
            return new MatchSideDto(
                id,
                person?.DisplayName ?? "?",
                registration is null ? "?" : platforms.GetValueOrDefault(registration.PlatformId, "?"),
                person?.PhotoAssetId is { } photo ? assets.GetValueOrDefault(photo) : null,
                team?.Name ?? club?.Name,
                team is not null ? team.CrestPath : club?.CrestAssetId is { } crest ? assets.GetValueOrDefault(crest) : null);
        }

        // Tie ids ("R1-1") repeat across divisions, so the key includes the division.
        var ties = season.Divisions.SelectMany(d => d.Bracket.Select(t => (Key: (d.Id, t.Id), Tie: t))).ToDictionary(x => x.Key, x => x.Tie);
        var now = clock.GetUtcNow();
        return matches.Select(m =>
        {
            var current = m.HasOfficialResult ? m.Current : null;
            return new MatchDto(
                m.Id, m.DivisionId, m.Stage, m.GroupName, m.Round, m.Leg, m.Deadline, m.State, Side(m.HomeId), Side(m.AwayId),
                current?.HomeGoals, current?.AwayGoals, current?.ShootoutWinnerId,
                m.Events.Select(e => new ResultEventDto(e.Sequence, e.Type, e.HomeGoals, e.AwayGoals, e.ShootoutWinnerId, e.WalkoverWinnerId, e.PublicReason, e.PrivateNote, e.RecordedAt)).ToList(),
                evidence.Where(e => e.MatchId == m.Id).Select(e => new EvidenceDto(e.Id, e.IsPhoto, e.Url, e.CreatedAt, e.ExpiresAt, e.Kind, e.ParticipantId)).ToList(),
                m.TieId,
                ties.GetValueOrDefault((m.DivisionId, m.TieId ?? string.Empty))?.RoundName,
                ties.GetValueOrDefault((m.DivisionId, m.TieId ?? string.Empty))?.Legs ?? 1,
                m.ScheduledAt,
                m.IsWalkoverPending(now, season.Schedule.ToleranceMinutes),
                checkIns.Where(c => c.MatchId == m.Id).Select(c => c.CompetitorId).ToList());
        }).ToList();
    }
}
