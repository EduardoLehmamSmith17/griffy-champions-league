using Griffy.Domain.Common;
using Griffy.Domain.Competition;
using Griffy.Domain.Matches;

namespace Griffy.Domain.Teams;

public enum PlayerPosition
{
    Goalkeeper = 0,
    Defender = 1,
    Midfielder = 2,
    Forward = 3,
}

public enum RosterRole
{
    Player = 0,
    Captain = 1,
    ViceCaptain = 2,
}

/// <summary>
/// D14 squad parameters of a Clubs championship, frozen with the season. Every limit is optional: nothing is assumed
/// when the organizer leaves it empty.
/// </summary>
public sealed record ClubsRules(
    int? MinOnField = null,
    int? MinRoster = null,
    int? MaxRoster = null,
    bool GoalkeeperRequired = false,
    DateOnly? TransferWindowStart = null,
    DateOnly? TransferWindowEnd = null,
    bool IndividualStats = false)
{
    public const int MaxSquad = 40;

    public static ClubsRules Default { get; } = new();

    public ClubsRules Normalize(Validator v)
    {
        v.Require(MinOnField is null or >= 1 and <= 11, "clubsRules.minOnField", "Mínimo em campo deve ser de 1 a 11.");
        v.Require(MinRoster is null or >= 1 and <= MaxSquad, "clubsRules.minRoster", $"Elenco mínimo deve ser de 1 a {MaxSquad}.");
        v.Require(MaxRoster is null or >= 1 and <= MaxSquad, "clubsRules.maxRoster", $"Elenco máximo deve ser de 1 a {MaxSquad}.");
        v.Require(MinRoster is null || MaxRoster is null || MaxRoster >= MinRoster, "clubsRules.maxRoster", "Elenco máximo deve ser maior ou igual ao mínimo.");
        v.Require(MinOnField is null || MaxRoster is null || MaxRoster >= MinOnField, "clubsRules.minOnField", "O mínimo em campo não cabe no elenco máximo.");
        v.Require((TransferWindowStart is null) == (TransferWindowEnd is null), "clubsRules.transferWindow", "Informe o início e o fim da janela de transferências.");
        v.Require(TransferWindowStart is null || TransferWindowEnd >= TransferWindowStart, "clubsRules.transferWindow", "O fim da janela deve ser depois do início.");
        return this;
    }
}

/// <summary>
/// A player in a team's squad for one championship (D14). Leaving is a new state, never a deletion, so the history
/// of the player's teams and the eligibility of past matches stay intact.
/// </summary>
public sealed class RosterEntry
{
    private RosterEntry()
    {
    }

    public Guid Id { get; private set; }

    public Guid SeasonId { get; private set; }

    public Guid TeamId { get; private set; }

    public Guid ParticipantId { get; private set; }

    public PlayerPosition Position { get; private set; }

    public RosterRole Role { get; private set; }

    public DateTimeOffset JoinedAt { get; private set; }

    public DateTimeOffset? LeftAt { get; private set; }

    /// <summary>
    /// DP-57 (03/12/2026): the player came with a team that reached a final as a substitute (a slot passed on after a
    /// decline) while already active in another Pro Clubs championship. This entry does not hold the player under R1.
    /// </summary>
    public bool ParticipationExempt { get; private set; }

    public bool IsActive => LeftAt is null;

    public void ExemptFromParticipationRules() => ParticipationExempt = true;

    internal static RosterEntry Create(Guid seasonId, Guid teamId, Guid participantId, PlayerPosition position, DateTimeOffset now) =>
        new() { Id = Guid.CreateVersion7(), SeasonId = seasonId, TeamId = teamId, ParticipantId = participantId, Position = position, JoinedAt = now };

    internal void Leave(DateTimeOffset now) => LeftAt = now;

    internal void Set(PlayerPosition position, RosterRole role)
    {
        Position = position;
        Role = role;
    }
}

/// <summary>D14/D16 squad rules: who may join, leave, lead and play. Pure: callers load and save the entries.</summary>
public static class RosterRules
{
    /// <summary>
    /// Before the freeze the squad is free. After it, changes follow the transfer window when there is one (São Paulo
    /// dates, inclusive); without a window they are allowed and only the registration deadline limits who plays.
    /// </summary>
    public static void EnsureCanChange(Season season, ClubsRules rules, DateTimeOffset now)
    {
        if (season.Modality != Modality.Clubs)
        {
            throw new DomainValidationException("modality", "Elencos só existem em campeonatos de Clubs.");
        }

        if (season.Status is SeasonStatus.Finished or SeasonStatus.Archived)
        {
            throw new DomainValidationException("status", "Campeonato encerrado: o elenco não muda mais.");
        }

        if (season.IsFrozen && rules.TransferWindowStart is { } start && rules.TransferWindowEnd is { } end)
        {
            var today = DateOnly.FromDateTime(LeagueTime.ToLocal(now));
            if (today < start || today > end)
            {
                throw new DomainValidationException("transferWindow",
                    $"Fora da janela de transferências ({start:dd/MM/yyyy} a {end:dd/MM/yyyy}).");
            }
        }
    }

    /// <param name="seasonEntries">Every entry of the championship (all teams), active or not.</param>
    public static RosterEntry Add(Season season, ClubsRules rules, IReadOnlyList<RosterEntry> seasonEntries, Guid teamId, Guid participantId, PlayerPosition position, DateTimeOffset now)
    {
        EnsureCanChange(season, rules, now);
        if (!season.Divisions.SelectMany(d => d.Registrations).Any(r => r.ParticipantId == teamId))
        {
            throw new DomainValidationException("teamId", "O time não está inscrito neste campeonato.");
        }

        if (!Enum.IsDefined(position))
        {
            throw new DomainValidationException("position", "Posição inválida.");
        }

        var active = seasonEntries.Where(e => e.IsActive).ToList();
        if (active.FirstOrDefault(e => e.ParticipantId == participantId) is { } current)
        {
            throw new DomainValidationException("participantId", current.TeamId == teamId
                ? "O jogador já está neste elenco."
                : "R3: O jogador já está em outro time neste campeonato.");
        }

        if (rules.MaxRoster is { } max && active.Count(e => e.TeamId == teamId) >= max)
        {
            throw new DomainValidationException("maxRoster", $"Elenco completo: no máximo {max} jogadores.");
        }

        return RosterEntry.Create(season.Id, teamId, participantId, position, now);
    }

    public static void Remove(Season season, ClubsRules rules, IReadOnlyList<RosterEntry> teamEntries, RosterEntry entry, DateTimeOffset now)
    {
        EnsureCanChange(season, rules, now);
        if (!entry.IsActive)
        {
            throw new DomainValidationException("participantId", "O jogador já saiu do elenco.");
        }

        if (entry.Role == RosterRole.Captain)
        {
            throw new DomainValidationException("role", "Escolha outro capitão antes de tirar este jogador do elenco.");
        }

        if (season.IsFrozen && rules.MinRoster is { } min && teamEntries.Count(e => e.IsActive) <= min)
        {
            throw new DomainValidationException("minRoster", $"O elenco não pode ficar com menos de {min} jogadores.");
        }

        entry.Leave(now);
    }

    /// <summary>Changes position and role. A new captain (or vice) replaces the previous one, who becomes a player.</summary>
    public static void Update(IReadOnlyList<RosterEntry> teamEntries, RosterEntry entry, PlayerPosition position, RosterRole role)
    {
        if (!Enum.IsDefined(position) || !Enum.IsDefined(role))
        {
            throw new DomainValidationException("role", "Posição ou função inválida.");
        }

        if (!entry.IsActive)
        {
            throw new DomainValidationException("participantId", "O jogador já saiu do elenco.");
        }

        if (role != RosterRole.Player)
        {
            foreach (var other in teamEntries.Where(e => e.IsActive && e.Id != entry.Id && e.Role == role))
            {
                other.Set(other.Position, RosterRole.Player);
            }
        }

        entry.Set(position, role);
    }

    /// <summary>What blocks the freeze for one team (empty when the squad is ready).</summary>
    public static IReadOnlyList<string> Issues(string teamName, ClubsRules rules, IReadOnlyList<RosterEntry> teamEntries)
    {
        var active = teamEntries.Where(e => e.IsActive).ToList();
        var issues = new List<string>();
        if (rules.MinRoster is { } min && active.Count < min)
        {
            issues.Add($"{teamName}: elenco com {active.Count} jogador(es); o mínimo é {min}.");
        }

        if (rules.MaxRoster is { } max && active.Count > max)
        {
            issues.Add($"{teamName}: elenco com {active.Count} jogadores; o máximo é {max}.");
        }

        if (rules.GoalkeeperRequired && !active.Any(e => e.Position == PlayerPosition.Goalkeeper))
        {
            issues.Add($"{teamName}: o elenco precisa de um goleiro.");
        }

        if (!active.Any(e => e.Role == RosterRole.Captain))
        {
            issues.Add($"{teamName}: escolha o capitão.");
        }

        return issues;
    }

    /// <summary>
    /// D14/D16: a player can play a match only if registered by the deadline. Long event: up to
    /// <see cref="ScheduleSettings.RosterDeadlineHours"/> before the match (inclusive). Short tournament: up to the
    /// start of the event (first kick-off). A match without a time accepts players who joined before its result. A
    /// player who left before kick-off cannot play it.
    /// </summary>
    public static bool IsEligible(RosterEntry entry, Match match, EventType eventType, ScheduleSettings schedule, DateTimeOffset? eventStart)
    {
        var kickOff = match.ScheduledAt;
        DateTimeOffset? deadline = eventType == EventType.ShortTournament && eventStart is { } start
            ? start
            : kickOff?.AddHours(-schedule.RosterDeadlineHours);
        deadline ??= match.FirstRecordedAt;
        var joinedInTime = deadline is null || entry.JoinedAt <= deadline;
        var stillThere = entry.LeftAt is null || kickOff is null || entry.LeftAt > kickOff;
        return joinedInTime && stillThere;
    }
}
