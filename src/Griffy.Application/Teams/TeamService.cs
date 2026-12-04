using Griffy.Application.Assets;
using Griffy.Application.Common;
using Griffy.Domain.Assets;
using Griffy.Domain.Common;
using Griffy.Domain.Competition;
using Griffy.Domain.Teams;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Teams;

public sealed record TeamDto(
    Guid Id,
    string Name,
    string ShortName,
    string PrimaryColor,
    string? SecondaryColor,
    Guid PlatformId,
    string? CrestPath,
    bool IsDemo,
    bool IsArchived);

/// <summary>Colors are optional since 03/12/2026 (not asked in the admin): the monogram uses the league gold.</summary>
public sealed record TeamInput(string Name, string ShortName, string? PrimaryColor, string? SecondaryColor, Guid PlatformId, bool IsDemo)
{
    public const string DefaultColor = "#C9A45C";

    public TeamData ToData() => new(Name, ShortName, string.IsNullOrWhiteSpace(PrimaryColor) ? DefaultColor : PrimaryColor, SecondaryColor, PlatformId, IsDemo);
}

/// <summary>A player of a Pro Clubs team's permanent squad.</summary>
public sealed record TeamMemberDto(Guid Id, Guid TeamId, Guid ParticipantId, string Name, string? PhotoPath, PlayerPosition Position, RosterRole Role, DateTimeOffset JoinedAt);

/// <summary>Links the player to a Pro Clubs team (null = no team).</summary>
/// <summary>DP-58: every Pro Clubs team of the player (empty leaves them all).</summary>
public sealed record ProClubsInput(IReadOnlyList<Guid> TeamIds, PlayerPosition Position);

public sealed record RosterEntryDto(
    Guid Id,
    Guid TeamId,
    Guid ParticipantId,
    string Name,
    string? PhotoPath,
    PlayerPosition Position,
    RosterRole Role,
    DateTimeOffset JoinedAt,
    DateTimeOffset? LeftAt);

public sealed record RosterAddInput(Guid ParticipantId, PlayerPosition Position);

public sealed record RosterUpdateInput(PlayerPosition Position, RosterRole Role);

/// <summary>D14/D16: who of the squad can play one match (registered by the deadline and still in the team).</summary>
public sealed record MatchEligibilityDto(Guid MatchId, Guid TeamId, IReadOnlyList<Guid> Eligible, IReadOnlyList<Guid> NotEligible);

/// <summary>A team of the player in one championship (D14 history).</summary>
public sealed record TeamHistoryDto(Guid SeasonId, string Season, Guid TeamId, string Team, RosterRole Role, DateTimeOffset JoinedAt, DateTimeOffset? LeftAt);

/// <summary>D14 teams (Clubs) and their squads per championship, registered by the organizer (links come in M7).</summary>
public sealed class TeamService(IAppDbContext db, AssetService assets, TimeProvider clock, Griffy.Application.Competitions.ParticipationGuard guard)
{
    public async Task<IReadOnlyList<TeamDto>> ListAsync(CancellationToken ct) =>
        await ToDtosAsync(await db.Teams.AsNoTracking().OrderBy(t => t.Name).ToListAsync(ct), ct);

    public async Task<TeamDto> CreateAsync(TeamInput input, CancellationToken ct)
    {
        await EnsurePlatformAsync(input.PlatformId, ct);
        var team = Team.Create(input.ToData(), clock.GetUtcNow());
        await EnsureUniqueNameAsync(team, ct);
        db.Teams.Add(team);
        await db.SaveChangesAsync(ct);
        return (await ToDtosAsync([team], ct))[0];
    }

    public async Task<TeamDto> UpdateAsync(Guid id, TeamInput input, CancellationToken ct)
    {
        var team = await FindAsync(id, ct);
        await EnsurePlatformAsync(input.PlatformId, ct);
        if (input.PlatformId != team.PlatformId && await IsInOpenChampionshipAsync(id, ct))
        {
            throw new DomainValidationException("platformId", "O time está num campeonato congelado: a plataforma não muda mais.");
        }

        team.Update(input.ToData());
        await EnsureUniqueNameAsync(team, ct);
        await db.SaveChangesAsync(ct);
        return (await ToDtosAsync([team], ct))[0];
    }

    public async Task<TeamDto> UploadCrestAsync(Guid id, Stream content, CancellationToken ct)
    {
        var team = await FindAsync(id, ct);
        var asset = await assets.UploadAsync(content, AssetKind.ClubCrest, ct);
        team.SetCrest(asset.Id);
        await db.SaveChangesAsync(ct);
        return (await ToDtosAsync([team], ct))[0];
    }

    public async Task<TeamDto> RemoveCrestAsync(Guid id, CancellationToken ct)
    {
        var team = await FindAsync(id, ct);
        team.SetCrest(null);
        await db.SaveChangesAsync(ct);
        return (await ToDtosAsync([team], ct))[0];
    }

    /// <summary>Soft delete: the team leaves the lists and stays in the history of past championships.</summary>
    public async Task<TeamDto> ArchiveAsync(Guid id, bool archive, CancellationToken ct)
    {
        var team = await FindAsync(id, ct);
        if (archive)
        {
            team.Archive(clock.GetUtcNow());
        }
        else
        {
            team.Restore();
        }

        await db.SaveChangesAsync(ct);
        return (await ToDtosAsync([team], ct))[0];
    }

    public async Task<IReadOnlyList<RosterEntryDto>> RosterAsync(Guid seasonId, CancellationToken ct)
    {
        var entries = await db.RosterEntries.AsNoTracking().Where(e => e.SeasonId == seasonId).OrderBy(e => e.JoinedAt).ToListAsync(ct);
        return await ToDtosAsync(entries, ct);
    }

    public async Task<IReadOnlyList<RosterEntryDto>> AddAsync(Guid seasonId, Guid teamId, RosterAddInput input, CancellationToken ct)
    {
        var (season, rules) = await LoadSeasonAsync(seasonId, ct);
        var participant = await db.Participants.AsNoTracking().FirstOrDefaultAsync(p => p.Id == input.ParticipantId, ct)
            ?? throw new DomainValidationException("participantId", "Jogador não encontrado.");
        if (participant.ArchivedAt is not null)
        {
            throw new DomainValidationException("participantId", "Jogador arquivado. Restaure o cadastro antes.");
        }

        if (participant.IsDemo && !season.IsDemo)
        {
            throw new DomainValidationException("participantId", "Jogadores de demonstração só jogam campeonatos de demonstração.");
        }

        var entries = await db.RosterEntries.Where(e => e.SeasonId == seasonId).ToListAsync(ct);
        db.RosterEntries.Add(RosterRules.Add(season, rules, entries, teamId, input.ParticipantId, input.Position, clock.GetUtcNow()));
        await guard.EnsureAsync(season, ct); // R1/R3 (D21)
        await db.SaveChangesAsync(ct);
        return await RosterAsync(seasonId, ct);
    }

    public async Task<IReadOnlyList<RosterEntryDto>> UpdateEntryAsync(Guid seasonId, Guid entryId, RosterUpdateInput input, CancellationToken ct)
    {
        var entries = await db.RosterEntries.Where(e => e.SeasonId == seasonId).ToListAsync(ct);
        var entry = entries.FirstOrDefault(e => e.Id == entryId) ?? throw new NotFoundException("Jogador não encontrado no elenco.");
        var (season, rules) = await LoadSeasonAsync(seasonId, ct);
        RosterRules.EnsureCanChange(season, rules, clock.GetUtcNow());
        RosterRules.Update(entries.Where(e => e.TeamId == entry.TeamId).ToList(), entry, input.Position, input.Role);
        await db.SaveChangesAsync(ct);
        return await RosterAsync(seasonId, ct);
    }

    public async Task<IReadOnlyList<RosterEntryDto>> RemoveAsync(Guid seasonId, Guid entryId, CancellationToken ct)
    {
        var entries = await db.RosterEntries.Where(e => e.SeasonId == seasonId).ToListAsync(ct);
        var entry = entries.FirstOrDefault(e => e.Id == entryId) ?? throw new NotFoundException("Jogador não encontrado no elenco.");
        var (season, rules) = await LoadSeasonAsync(seasonId, ct);
        RosterRules.Remove(season, rules, entries.Where(e => e.TeamId == entry.TeamId).ToList(), entry, clock.GetUtcNow());
        await guard.EnsureAsync(season, ct);
        await db.SaveChangesAsync(ct);
        return await RosterAsync(seasonId, ct);
    }

    /// <summary>D14/D16 eligibility of both squads for every match of the championship.</summary>
    public async Task<IReadOnlyList<MatchEligibilityDto>> EligibilityAsync(Guid seasonId, CancellationToken ct)
    {
        var (season, _) = await LoadSeasonAsync(seasonId, ct);
        var matches = await db.Matches.AsNoTracking().Where(m => m.SeasonId == seasonId).ToListAsync(ct);
        var entries = await db.RosterEntries.AsNoTracking().Where(e => e.SeasonId == seasonId).ToListAsync(ct);
        var eventStart = matches.Where(m => m.ScheduledAt != null).Select(m => m.ScheduledAt).Min();
        var result = new List<MatchEligibilityDto>();
        foreach (var match in matches)
        {
            foreach (var team in new[] { match.HomeId, match.AwayId })
            {
                var squad = entries.Where(e => e.TeamId == team && (e.IsActive || e.LeftAt > (match.ScheduledAt ?? DateTimeOffset.MinValue))).ToList();
                var eligible = squad.Where(e => RosterRules.IsEligible(e, match, season.EventType, season.Schedule, eventStart)).Select(e => e.ParticipantId).ToList();
                result.Add(new MatchEligibilityDto(match.Id, team, eligible, [.. squad.Select(e => e.ParticipantId).Except(eligible)]));
            }
        }

        return result;
    }

    /// <summary>Active members of every Pro Clubs team (permanent squads).</summary>
    public async Task<IReadOnlyList<TeamMemberDto>> MembersAsync(CancellationToken ct)
    {
        var members = await db.TeamMembers.AsNoTracking().Where(m => m.LeftAt == null).OrderBy(m => m.JoinedAt).ToListAsync(ct);
        var ids = members.Select(m => m.ParticipantId).ToList();
        var names = await Competitors.NamesAsync(db, ids, ct);
        var photos = await Competitors.ImagesAsync(db, ids, ct);
        return members.Select(m => new TeamMemberDto(m.Id, m.TeamId, m.ParticipantId, names.GetValueOrDefault(m.ParticipantId, "?"),
            photos.GetValueOrDefault(m.ParticipantId), m.Position, m.Role, m.JoinedAt)).ToList();
    }

    /// <summary>Sets the Pro Clubs teams of the player (DP-58: several teams; R1 keeps one championship per modality).</summary>
    public async Task<IReadOnlyList<TeamMemberDto>> AssignAsync(Guid participantId, ProClubsInput input, CancellationToken ct)
    {
        var participant = await db.Participants.AsNoTracking().FirstOrDefaultAsync(p => p.Id == participantId, ct)
            ?? throw new NotFoundException("Participante não encontrado.");
        var teamIds = (input.TeamIds ?? []).Distinct().ToList();
        if (teamIds.Count > 20)
        {
            throw new DomainValidationException("teamIds", "No máximo 20 times por jogador.");
        }

        var mine = await db.TeamMembers.Where(m => m.ParticipantId == participantId).ToListAsync(ct);
        var current = mine.Where(m => m.IsActive).Select(m => m.TeamId).ToHashSet();
        foreach (var teamId in teamIds.Where(id => !current.Contains(id)))
        {
            var team = await FindAsync(teamId, ct);
            if (team.ArchivedAt is not null)
            {
                throw new DomainValidationException("teamIds", $"Time {team.Name} arquivado. Restaure o time antes.");
            }

            if (participant.IsDemo != team.IsDemo)
            {
                throw new DomainValidationException("teamIds", "Jogador e time precisam ser os dois de demonstração ou os dois reais.");
            }
        }

        foreach (var member in TeamMembership.Sync(mine, participantId, teamIds, input.Position, clock.GetUtcNow()))
        {
            db.TeamMembers.Add(member);
        }

        await db.SaveChangesAsync(ct);
        return await MembersAsync(ct);
    }

    public async Task<IReadOnlyList<TeamMemberDto>> UpdateMemberAsync(Guid teamId, Guid memberId, RosterUpdateInput input, CancellationToken ct)
    {
        var members = await db.TeamMembers.Where(m => m.TeamId == teamId && m.LeftAt == null).ToListAsync(ct);
        var member = members.FirstOrDefault(m => m.Id == memberId) ?? throw new NotFoundException("Jogador não encontrado no time.");
        TeamMembership.Update(members, member, input.Position, input.Role);
        await db.SaveChangesAsync(ct);
        return await MembersAsync(ct);
    }

    /// <summary>
    /// Registration of teams in a Clubs championship (decided on 03/12/2026): each newly registered team brings its
    /// current permanent squad, with captain and vice. Teams that already have a squad there are left alone.
    /// </summary>
    /// <param name="substituteTeams">
    /// DP-57: teams that reached a final through a slot passed on to them. Their players who already play another
    /// Pro Clubs championship are allowed in both (exempt from R1 in this one).
    /// </param>
    public async Task SeedRostersAsync(Guid seasonId, CancellationToken ct, IReadOnlySet<Guid>? substituteTeams = null)
    {
        var season = await db.Seasons.AsNoTracking().FirstOrDefaultAsync(s => s.Id == seasonId, ct);
        if (season is null || season.Modality != Modality.Clubs || season.Status is SeasonStatus.Finished or SeasonStatus.Archived)
        {
            return;
        }

        var rules = season.ClubsRules ?? ClubsRules.Default;
        var teamIds = season.Divisions.SelectMany(d => d.Registrations).Select(r => r.ParticipantId).ToList();
        var entries = await db.RosterEntries.Where(e => e.SeasonId == seasonId).ToListAsync(ct);
        var members = await db.TeamMembers.AsNoTracking().Where(m => teamIds.Contains(m.TeamId) && m.LeftAt == null).ToListAsync(ct);
        var now = clock.GetUtcNow();
        var seeded = new List<RosterEntry>();
        foreach (var teamId in teamIds)
        {
            foreach (var entry in TeamMembership.SeedRoster(season, rules, entries, teamId, members.Where(m => m.TeamId == teamId).ToList(), now))
            {
                db.RosterEntries.Add(entry);
                entries.Add(entry);
                seeded.Add(entry);
            }
        }

        // DP-58: a player of several teams plays one championship per modality. Copying a squad skips whoever is already
        // active in another championship of this modality, except in a team that got a passed-on final slot (DP-57).
        var elsewhere = await guard.ActiveElsewhereAsync(season.Modality, seeded.Select(e => e.ParticipantId).Distinct().ToList(), new HashSet<Guid> { season.Id }, ct);
        foreach (var entry in seeded.Where(e => elsewhere.ContainsKey(e.ParticipantId)))
        {
            if (substituteTeams?.Contains(entry.TeamId) == true)
            {
                entry.ExemptFromParticipationRules();
            }
            else
            {
                db.RosterEntries.Remove(entry);
            }
        }

        await guard.EnsureAsync(season, ct); // copied squads follow R1/R3 like any registration
        await db.SaveChangesAsync(ct);
    }

    /// <summary>D14: every team of the player, championship by championship.</summary>
    public async Task<IReadOnlyList<TeamHistoryDto>> HistoryAsync(Guid participantId, CancellationToken ct)
    {
        var entries = await db.RosterEntries.AsNoTracking().Where(e => e.ParticipantId == participantId).OrderByDescending(e => e.JoinedAt).ToListAsync(ct);
        var seasonIds = entries.Select(e => e.SeasonId).Distinct().ToList();
        var seasons = await db.Seasons.AsNoTracking().Where(s => seasonIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => $"{s.Name} · {s.Edition}", ct);
        var names = await Competitors.NamesAsync(db, entries.Select(e => e.TeamId), ct);
        return entries.Select(e => new TeamHistoryDto(e.SeasonId, seasons.GetValueOrDefault(e.SeasonId, "?"), e.TeamId, names.GetValueOrDefault(e.TeamId, "?"), e.Role, e.JoinedAt, e.LeftAt)).ToList();
    }

    private async Task<(Season Season, ClubsRules Rules)> LoadSeasonAsync(Guid seasonId, CancellationToken ct)
    {
        var season = await db.Seasons.AsNoTracking().FirstOrDefaultAsync(s => s.Id == seasonId, ct) ?? throw new NotFoundException("Campeonato não encontrado.");
        if (season.Modality != Modality.Clubs)
        {
            throw new DomainValidationException("modality", "Elencos só existem em campeonatos de Clubs.");
        }

        return (season, season.ClubsRules ?? ClubsRules.Default);
    }

    private async Task<bool> IsInOpenChampionshipAsync(Guid teamId, CancellationToken ct)
    {
        var seasons = await db.Seasons.AsNoTracking()
            .Where(s => s.Modality == Modality.Clubs && s.FrozenAt != null && s.Status != SeasonStatus.Finished && s.Status != SeasonStatus.Archived)
            .ToListAsync(ct);
        return seasons.Any(s => s.Divisions.SelectMany(d => d.Registrations).Any(r => r.ParticipantId == teamId));
    }

    private async Task EnsurePlatformAsync(Guid platformId, CancellationToken ct)
    {
        if (!await db.Platforms.AnyAsync(p => p.Id == platformId, ct))
        {
            throw new DomainValidationException("platformId", "Plataforma não encontrada.");
        }
    }

    private async Task EnsureUniqueNameAsync(Team team, CancellationToken ct)
    {
        if (await db.Teams.AnyAsync(t => t.Id != team.Id && t.Name == team.Name, ct))
        {
            throw new DomainValidationException("name", "Já existe um time com esse nome.");
        }
    }

    private async Task<Team> FindAsync(Guid id, CancellationToken ct) =>
        await db.Teams.FirstOrDefaultAsync(t => t.Id == id, ct) ?? throw new NotFoundException("Time não encontrado.");

    private async Task<IReadOnlyList<TeamDto>> ToDtosAsync(IReadOnlyList<Team> teams, CancellationToken ct)
    {
        var crests = await Competitors.ImagesAsync(db, teams.Select(t => t.Id), ct);
        return teams.Select(t => new TeamDto(t.Id, t.Name, t.ShortName, t.PrimaryColor, t.SecondaryColor, t.PlatformId,
            crests.GetValueOrDefault(t.Id), t.IsDemo, t.ArchivedAt is not null)).ToList();
    }

    private async Task<IReadOnlyList<RosterEntryDto>> ToDtosAsync(IReadOnlyList<RosterEntry> entries, CancellationToken ct)
    {
        var ids = entries.Select(e => e.ParticipantId).ToList();
        var names = await Competitors.NamesAsync(db, ids, ct);
        var photos = await Competitors.ImagesAsync(db, ids, ct);
        return entries.Select(e => new RosterEntryDto(e.Id, e.TeamId, e.ParticipantId, names.GetValueOrDefault(e.ParticipantId, "?"),
            photos.GetValueOrDefault(e.ParticipantId), e.Position, e.Role, e.JoinedAt, e.LeftAt)).ToList();
    }
}
