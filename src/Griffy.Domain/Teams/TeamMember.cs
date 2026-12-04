using Griffy.Domain.Common;

namespace Griffy.Domain.Teams;

/// <summary>
/// Permanent squad of a Pro Clubs team (decided on 03/12/2026): the player is linked to the team in the register.
/// DP-58 (04/12/2026): a player may belong to several teams; R1 keeps him active in one championship per modality,
/// with one team (R3). Registering the team in a championship copies the current members (with captain and vice) into that
/// championship's squad (<see cref="RosterEntry"/>). Leaving is a state, never a deletion.
/// </summary>
public sealed class TeamMember
{
    private TeamMember()
    {
    }

    public Guid Id { get; private set; }

    public Guid TeamId { get; private set; }

    public Guid ParticipantId { get; private set; }

    public PlayerPosition Position { get; private set; }

    public RosterRole Role { get; private set; }

    public DateTimeOffset JoinedAt { get; private set; }

    public DateTimeOffset? LeftAt { get; private set; }

    public bool IsActive => LeftAt is null;

    internal void Leave(DateTimeOffset now) => LeftAt ??= now;

    internal void Set(PlayerPosition position, RosterRole role)
    {
        Position = position;
        Role = role;
    }

    internal static TeamMember Create(Guid teamId, Guid participantId, PlayerPosition position, DateTimeOffset now) =>
        new() { Id = Guid.CreateVersion7(), TeamId = teamId, ParticipantId = participantId, Position = position, JoinedAt = now };
}

/// <summary>Rules of the permanent squads. Pure: callers load and save the members.</summary>
public static class TeamMembership
{
    /// <summary>
    /// Adds the player to a team (DP-58: several teams allowed). Already active there: only the position changes.
    /// Returns the new member, or null when nothing was created.
    /// </summary>
    /// <param name="playerMembers">Every membership of this player, active or not.</param>
    public static TeamMember? Join(IReadOnlyList<TeamMember> playerMembers, Guid participantId, Guid teamId, PlayerPosition position, DateTimeOffset now)
    {
        EnsurePosition(position);
        if (playerMembers.FirstOrDefault(m => m.IsActive && m.TeamId == teamId) is { } current)
        {
            current.Set(position, current.Role);
            return null;
        }

        return TeamMember.Create(teamId, participantId, position, now);
    }

    /// <summary>
    /// Makes the player's active teams exactly <paramref name="teamIds"/>: leaves the others, joins the new ones and
    /// sets the position everywhere. Returns the new members.
    /// </summary>
    /// <param name="playerMembers">Every membership of this player, active or not.</param>
    public static IReadOnlyList<TeamMember> Sync(IReadOnlyList<TeamMember> playerMembers, Guid participantId, IReadOnlyCollection<Guid> teamIds, PlayerPosition position, DateTimeOffset now)
    {
        EnsurePosition(position);
        foreach (var member in playerMembers.Where(m => m.IsActive && !teamIds.Contains(m.TeamId)))
        {
            member.Leave(now);
        }

        var added = new List<TeamMember>();
        foreach (var teamId in teamIds.Distinct())
        {
            if (Join(playerMembers, participantId, teamId, position, now) is { } member)
            {
                added.Add(member);
            }
        }

        return added;
    }

    /// <summary>The player leaves the team (kept as history).</summary>
    public static void Leave(TeamMember member, DateTimeOffset now) => member.Leave(now);

    private static void EnsurePosition(PlayerPosition position)
    {
        if (!Enum.IsDefined(position))
        {
            throw new DomainValidationException("position", "Posição inválida.");
        }
    }

    /// <summary>Changes position and role. A new captain (or vice) replaces the previous one, who becomes a player.</summary>
    public static void Update(IReadOnlyList<TeamMember> teamMembers, TeamMember member, PlayerPosition position, RosterRole role)
    {
        if (!Enum.IsDefined(position) || !Enum.IsDefined(role))
        {
            throw new DomainValidationException("role", "Posição ou função inválida.");
        }

        if (!member.IsActive)
        {
            throw new DomainValidationException("participantId", "O jogador já saiu do time.");
        }

        if (role != RosterRole.Player)
        {
            foreach (var other in teamMembers.Where(m => m.IsActive && m.Id != member.Id && m.Role == role))
            {
                other.Set(other.Position, RosterRole.Player);
            }
        }

        member.Set(position, role);
    }

    /// <summary>
    /// Copies the team's current squad into a championship that has no squad for it yet (registration of the team).
    /// Players already in another team of that championship are skipped. Captain and vice keep their roles.
    /// </summary>
    /// <param name="seasonEntries">Every entry of the championship (all teams), active or not.</param>
    public static IReadOnlyList<RosterEntry> SeedRoster(
        Competition.Season season, ClubsRules rules, IReadOnlyList<RosterEntry> seasonEntries, Guid teamId, IReadOnlyList<TeamMember> teamMembers, DateTimeOffset now)
    {
        if (seasonEntries.Any(e => e.TeamId == teamId))
        {
            return [];
        }

        var added = new List<RosterEntry>();
        var entries = seasonEntries.ToList();
        foreach (var member in teamMembers.Where(m => m.IsActive).OrderByDescending(m => m.Role == RosterRole.Captain).ThenBy(m => m.JoinedAt))
        {
            if (entries.Any(e => e.IsActive && e.ParticipantId == member.ParticipantId)
                || (rules.MaxRoster is { } max && added.Count >= max))
            {
                continue;
            }

            var entry = RosterRules.Add(season, rules, entries, teamId, member.ParticipantId, member.Position, now);
            if (member.Role != RosterRole.Player)
            {
                RosterRules.Update(added, entry, member.Position, member.Role);
            }

            added.Add(entry);
            entries.Add(entry);
        }

        return added;
    }
}
