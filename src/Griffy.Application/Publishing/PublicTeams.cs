using Griffy.Application.Common;
using Griffy.Domain.Competition;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Publishing;

/// <summary>
/// D14 Clubs teams (teams.json): identity and the squad of each published championship. Only teams registered in a
/// published (non-demo) championship appear; demo players never do. Contract: packages/contracts (teams schema).
/// </summary>
public sealed record PublicTeams(int SchemaVersion, DateTimeOffset GeneratedAt, IReadOnlyList<PublicTeam> Teams)
{
    public const int CurrentSchemaVersion = 1;
    public const string Key = "teams.json";
}

public sealed record PublicTeam(
    Guid Id,
    string Name,
    string ShortName,
    string PrimaryColor,
    string? SecondaryColor,
    PublicPlatform Platform,
    string? CrestPath,
    IReadOnlyList<PublicTeamSeason> Seasons);

public sealed record PublicTeamSeason(Guid SeasonId, IReadOnlyList<PublicRosterPlayer> Roster);

public sealed record PublicRosterPlayer(Guid ParticipantId, string Position, string Role);

public static class PublicTeamsBuilder
{
    public static async Task<PublicTeams> BuildAsync(IAppDbContext db, DateTimeOffset now, CancellationToken ct)
    {
        var seasons = await db.Seasons.AsNoTracking()
            .Where(s => s.Modality == Modality.Clubs && !s.IsDemo && s.ArchivedAt == null && s.Status != SeasonStatus.Draft)
            .OrderByDescending(s => s.CreatedAt)
            .ToListAsync(ct);
        var registered = seasons.SelectMany(s => s.Divisions.SelectMany(d => d.Registrations).Select(r => (Season: s.Id, Team: r.ParticipantId))).ToList();
        var teamIds = registered.Select(r => r.Team).Distinct().ToList();
        var teams = await db.Teams.AsNoTracking().Where(t => teamIds.Contains(t.Id) && !t.IsDemo).OrderBy(t => t.Name).ToListAsync(ct);
        var seasonIds = seasons.Select(s => s.Id).ToList();
        var demoPlayers = await db.Participants.AsNoTracking().Where(p => p.IsDemo).Select(p => p.Id).ToHashSetAsync(ct);
        var entries = (await db.RosterEntries.AsNoTracking().Where(e => seasonIds.Contains(e.SeasonId) && e.LeftAt == null).ToListAsync(ct))
            .Where(e => !demoPlayers.Contains(e.ParticipantId)).ToList();
        var platforms = await db.Platforms.AsNoTracking().ToDictionaryAsync(p => p.Id, ct);
        var crests = await Competitors.ImagesAsync(db, teams.Select(t => t.Id), ct);

        var list = teams.Select(t => new PublicTeam(
            t.Id,
            t.Name,
            t.ShortName,
            t.PrimaryColor,
            t.SecondaryColor,
            platforms.TryGetValue(t.PlatformId, out var p) ? new PublicPlatform(p.Code, p.Name) : new PublicPlatform("?", "?"),
            crests.GetValueOrDefault(t.Id),
            seasons.Where(s => registered.Contains((s.Id, t.Id)))
                .Select(s => new PublicTeamSeason(s.Id, entries.Where(e => e.SeasonId == s.Id && e.TeamId == t.Id)
                    .OrderBy(e => e.Role == Domain.Teams.RosterRole.Player ? 1 : 0).ThenBy(e => e.Position).ThenBy(e => e.JoinedAt)
                    .Select(e => new PublicRosterPlayer(e.ParticipantId, e.Position.ToString(), e.Role.ToString())).ToList()))
                .ToList())).ToList();
        return new PublicTeams(PublicTeams.CurrentSchemaVersion, now, list);
    }
}
