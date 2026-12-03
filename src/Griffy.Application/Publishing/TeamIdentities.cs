using Griffy.Application.Common;
using Griffy.Domain.Competition;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Publishing;

/// <summary>What a competitor plays with: the real club or the Ultimate Team (name, crest, colour).</summary>
public sealed record TeamIdentity(string Name, string? CrestPath, string PrimaryColor);

/// <summary>
/// Ultimate Team identities (D13) by player and game version, shared by the public read models, the match list and the
/// people index, so every screen shows the same team. Players without a team keep only their name (monogram).
/// </summary>
public sealed class UltimateTeamIndex
{
    /// <summary>Neutral colour of the monogram (Ultimate Team crests have no catalog colour).</summary>
    public const string DefaultColor = "#C9A45C";

    private readonly Dictionary<(Guid Participant, Guid Version), TeamIdentity> _teams;

    private UltimateTeamIndex(Dictionary<(Guid, Guid), TeamIdentity> teams) => _teams = teams;

    public static UltimateTeamIndex Empty { get; } = new([]);

    public static async Task<UltimateTeamIndex> BuildAsync(IAppDbContext db, CancellationToken ct)
    {
        var teams = await db.UltimateTeams.AsNoTracking().ToListAsync(ct);
        if (teams.Count == 0)
        {
            return Empty;
        }

        var crestIds = teams.Where(t => t.CrestAssetId != null).Select(t => t.CrestAssetId!.Value).ToList();
        var crests = await db.Assets.AsNoTracking().Where(a => crestIds.Contains(a.Id)).ToDictionaryAsync(a => a.Id, a => a.StorageKey, ct);
        return new UltimateTeamIndex(teams.ToDictionary(
            t => (t.ParticipantId, t.GameVersionId),
            t => new TeamIdentity(t.Name, t.CrestAssetId is { } crest ? crests.GetValueOrDefault(crest) : null, DefaultColor)));
    }

    public TeamIdentity? Of(Guid participantId, Guid gameVersionId) => _teams.GetValueOrDefault((participantId, gameVersionId));

    /// <summary>The team of a player in a championship: only Ultimate Team championships have one here.</summary>
    public TeamIdentity? Of(Season season, Guid participantId) =>
        season.Modality == Modality.UltimateTeam ? Of(participantId, season.GameVersionId) : null;

    public IEnumerable<(Guid ParticipantId, Guid GameVersionId, TeamIdentity Team)> All =>
        _teams.Select(t => (t.Key.Participant, t.Key.Version, t.Value));
}
