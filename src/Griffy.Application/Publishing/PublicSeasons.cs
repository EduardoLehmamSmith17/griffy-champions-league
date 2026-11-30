using Griffy.Application.Common;
using Griffy.Domain.Competition;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Publishing;

/// <summary>
/// Public read model of championships (seasons.json). Contract: packages/contracts (seasons schema) and
/// fixtures/seasons.example.json. Drafts and demo seasons are never published.
/// </summary>
public sealed record PublicSeasons(int SchemaVersion, DateTimeOffset GeneratedAt, IReadOnlyList<PublicSeason> Seasons)
{
    public const int CurrentSchemaVersion = 1;
    public const string Key = "seasons.json";
}

public sealed record PublicSeason(
    Guid Id,
    string Name,
    string Edition,
    string GameVersion,
    string Status,
    string Category,
    DateTimeOffset? FrozenAt,
    string? RulesHash,
    PublicRules Rules,
    IReadOnlyList<PublicDivision> Divisions);

public sealed record PublicRules(int PointsWin, int PointsDraw, int PointsLoss, IReadOnlyList<string> TieBreakers, int WalkoverWinnerGoals, int WalkoverLoserGoals);

public sealed record PublicDivision(
    Guid Id,
    string Name,
    string Format,
    bool HomeAndAway,
    string FirstStagePolicy,
    int TargetGroupSize,
    int QualifiersPerGroup,
    bool TwoLeggedKnockout,
    bool SingleLegFinal,
    bool ThirdPlaceMatch,
    string ClubAllocation,
    int TitleWeight,
    IReadOnlyList<PublicPlatformMerge> PlatformMerges,
    IReadOnlyList<PublicEntrant> Entrants,
    IReadOnlyList<PublicGroup> Groups);

/// <summary>Groups as drawn (empty until the official draw is confirmed).</summary>
public sealed record PublicGroup(string Name, IReadOnlyList<string> Platforms, IReadOnlyList<Guid> ParticipantIds);

public sealed record PublicPlatformMerge(IReadOnlyList<string> Platforms, string PublicReason);

/// <summary>A registration. <see cref="ClubDefinedByOrganizer"/> is always true when a club was chosen manually (D7).</summary>
public sealed record PublicEntrant(Guid ParticipantId, string DisplayName, string Platform, string? Club, bool ClubDefinedByOrganizer);

public static class PublicSeasonsBuilder
{
    public static async Task<(PublicSeasons Seasons, Guid? Current)> BuildAsync(IAppDbContext db, DateTimeOffset now, CancellationToken ct)
    {
        var seasons = await db.Seasons.AsNoTracking()
            .Where(s => !s.IsDemo && s.ArchivedAt == null && s.Status != SeasonStatus.Draft)
            .OrderByDescending(s => s.CreatedAt)
            .ToListAsync(ct);
        var versions = await db.GameVersions.AsNoTracking().ToDictionaryAsync(v => v.Id, v => v.Name, ct);
        var platforms = await db.Platforms.AsNoTracking().ToDictionaryAsync(p => p.Id, p => p.Code, ct);
        var participants = await db.Participants.AsNoTracking().Where(p => !p.IsDemo).ToDictionaryAsync(p => p.Id, p => p.DisplayName, ct);
        var clubEditionIds = seasons.SelectMany(s => s.Divisions).SelectMany(d => d.Registrations)
            .Where(r => r.ClubEditionId != null).Select(r => r.ClubEditionId!.Value).Distinct().ToList();
        var clubNames = await db.ClubEditions.AsNoTracking().Where(e => clubEditionIds.Contains(e.Id))
            .Join(db.Clubs.AsNoTracking(), e => e.ClubId, c => c.Id, (e, c) => new { e.Id, c.Name })
            .ToDictionaryAsync(x => x.Id, x => x.Name, ct);

        var list = seasons.Select(s => new PublicSeason(
            s.Id,
            s.Name,
            s.Edition,
            versions.GetValueOrDefault(s.GameVersionId, "?"),
            s.Status.ToString(),
            s.Category.ToString(),
            s.FrozenAt,
            s.FrozenConfigHash,
            new PublicRules(s.Rules.PointsWin, s.Rules.PointsDraw, s.Rules.PointsLoss, s.Rules.TieBreakers.Select(t => t.ToString()).ToList(),
                s.Rules.WalkoverWinnerGoals, s.Rules.WalkoverLoserGoals),
            s.Divisions.OrderBy(d => d.Order).Select(d => new PublicDivision(
                d.Id,
                d.Name,
                d.Config.Format.ToString(),
                d.Config.HomeAndAway,
                d.Config.FirstStagePolicy.ToString(),
                d.Config.TargetGroupSize,
                d.Config.QualifiersPerGroup,
                d.Config.Knockout.TwoLeggedRounds,
                d.Config.Knockout.SingleLegFinal,
                d.Config.Knockout.ThirdPlaceMatch,
                d.Config.ClubAllocation.ToString(),
                d.TitleWeight,
                d.PlatformMerges.Select(m => new PublicPlatformMerge(m.PlatformIds.Select(id => platforms.GetValueOrDefault(id, "?")).ToList(), m.PublicReason)).ToList(),
                d.Registrations
                    .Where(r => participants.ContainsKey(r.ParticipantId))
                    .Select(r => new PublicEntrant(
                        r.ParticipantId,
                        participants[r.ParticipantId],
                        platforms.GetValueOrDefault(r.PlatformId, "?"),
                        r.ClubEditionId is { } club ? clubNames.GetValueOrDefault(club) : null,
                        r.ClubSource == ClubSource.Organizer))
                    .OrderBy(e => e.DisplayName, StringComparer.Ordinal)
                    .ToList(),
                d.Groups.Select(g => new PublicGroup(g.Name, g.Platforms, g.ParticipantIds)).ToList())).ToList())).ToList();

        var current = seasons.FirstOrDefault(s => s.Status is not SeasonStatus.Archived and not SeasonStatus.Finished)?.Id;
        return (new PublicSeasons(PublicSeasons.CurrentSchemaVersion, now, list), current);
    }
}
