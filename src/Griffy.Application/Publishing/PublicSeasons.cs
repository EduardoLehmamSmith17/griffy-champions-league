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
    IReadOnlyList<PublicDivision> Divisions,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    string? Modality = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    PublicSquadRules? SquadRules = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    PublicSchedule? Schedule = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    PublicClubsRules? ClubsRules = null);

/// <summary>D16 event type and schedule rules. Left out for MVP 1 championships (multi-day real clubs with defaults).</summary>
/// <param name="CheckInMinutes">D18: present only when the championship uses check-in.</param>
/// <param name="CompetitorResults">D18: present (true) only when captains/participants send results.</param>
public sealed record PublicSchedule(
    string EventType,
    int ToleranceMinutes,
    int MaxIntervalMinutes,
    int MatchMinutes,
    int RosterDeadlineHours,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    int? CheckInMinutes = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    bool? CompetitorResults = null);

/// <summary>D14 squad parameters of a Clubs championship (null limits mean "no limit").</summary>
/// <param name="IndividualStats">D17: true when the championship publishes individual statistics (left out otherwise).</param>
public sealed record PublicClubsRules(
    int? MinOnField,
    int? MinRoster,
    int? MaxRoster,
    bool GoalkeeperRequired,
    DateOnly? TransferWindowStart,
    DateOnly? TransferWindowEnd,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    bool? IndividualStats = null);

/// <summary>
/// D13 squad restrictions of an Ultimate Team championship. <see cref="PublicSeason.Modality"/> and this block are left
/// out of the JSON for real clubs, so data of MVP 1 championships keeps exactly the same shape.
/// </summary>
public sealed record PublicSquadRules(
    int? MaxSquadOverall,
    int? MaxPlayersAboveOverall,
    int? AboveOverall,
    string? Rarity,
    string? League,
    string? Nationality,
    string? FreeText);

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
    IReadOnlyList<PublicGroup> Groups,
    IReadOnlyList<PublicBracketTie> Bracket,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    PublicPrize? Prize = null);

/// <summary>
/// Prize money of a division in cents (entry fee × entrants; champion 50%, runner-up 30%, administration 20%).
/// Left out of the JSON when the division has no entry fee.
/// </summary>
public sealed record PublicPrize(int EntryFeeCents, int TotalCents, int ChampionCents, int RunnerUpCents, int AdministrationCents);

/// <summary>
/// One knockout tie for the bracket tree: who plays (when known), the aggregate (extra time included) and the
/// winner, all calculated by the engine (DP-22, DP-05, DP-08).
/// </summary>
public sealed record PublicBracketTie(
    string Id,
    string RoundName,
    int RoundOrder,
    int Legs,
    Guid? HomeId,
    Guid? AwayId,
    int? HomeGoals,
    int? AwayGoals,
    Guid? ShootoutWinnerId,
    Guid? WinnerId);

/// <summary>Groups as drawn (empty until the official draw is confirmed).</summary>
public sealed record PublicGroup(string Name, IReadOnlyList<string> Platforms, IReadOnlyList<Guid> ParticipantIds);

public sealed record PublicPlatformMerge(IReadOnlyList<string> Platforms, string PublicReason);

/// <summary>A registration. <see cref="ClubDefinedByOrganizer"/> is always true when a club was chosen manually (D7).</summary>
public sealed record PublicEntrant(Guid ParticipantId, string DisplayName, string Platform, string? Club, bool ClubDefinedByOrganizer, string? CrestPath);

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
        var participants = await Competitors.AllNamesAsync(db, includeDemo: false, ct);
        var clubEditionIds = seasons.SelectMany(s => s.Divisions).SelectMany(d => d.Registrations)
            .Where(r => r.ClubEditionId != null).Select(r => r.ClubEditionId!.Value).Distinct().ToList();
        var clubRows = await db.ClubEditions.AsNoTracking().Where(e => clubEditionIds.Contains(e.Id))
            .Join(db.Clubs.AsNoTracking(), e => e.ClubId, c => c.Id, (e, c) => new { e.Id, c.Name, c.CrestAssetId })
            .ToListAsync(ct);
        var clubNames = clubRows.ToDictionary(x => x.Id, x => x.Name);
        var crestIds = clubRows.Where(c => c.CrestAssetId != null).Select(c => c.CrestAssetId!.Value).ToList();
        var crestKeys = await db.Assets.AsNoTracking().Where(x => crestIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.StorageKey, ct);
        var crests = clubRows.Where(c => c.CrestAssetId != null && crestKeys.ContainsKey(c.CrestAssetId.Value)).ToDictionary(c => c.Id, c => crestKeys[c.CrestAssetId!.Value]);
        var ultimateTeams = await UltimateTeamIndex.BuildAsync(db, ct);
        var teamCrests = await Competitors.ImagesAsync(db,
            seasons.Where(s => s.Modality == Modality.Clubs).SelectMany(s => s.Divisions).SelectMany(d => d.Registrations).Select(r => r.ParticipantId), ct);
        var seasonIds = seasons.Select(s => s.Id).ToList();
        var knockoutMatches = await db.Matches.AsNoTracking()
            .Where(m => seasonIds.Contains(m.SeasonId) && m.Stage == Griffy.Domain.Matches.MatchStage.Knockout)
            .ToListAsync(ct);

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
                    .Select(r => s.Modality == Modality.Clubs
                        ? new PublicEntrant(r.ParticipantId, participants[r.ParticipantId], platforms.GetValueOrDefault(r.PlatformId, "?"), null, false, teamCrests.GetValueOrDefault(r.ParticipantId))
                        : ultimateTeams.Of(s, r.ParticipantId) is { } team
                        ? new PublicEntrant(r.ParticipantId, participants[r.ParticipantId], platforms.GetValueOrDefault(r.PlatformId, "?"), team.Name, false, team.CrestPath)
                        : new PublicEntrant(
                            r.ParticipantId,
                            participants[r.ParticipantId],
                            platforms.GetValueOrDefault(r.PlatformId, "?"),
                            r.ClubEditionId is { } club ? clubNames.GetValueOrDefault(club) : null,
                            r.ClubSource == ClubSource.Organizer,
                            r.ClubEditionId is { } crestOf ? crests.GetValueOrDefault(crestOf) : null))
                    .OrderBy(e => e.DisplayName, StringComparer.Ordinal)
                    .ToList(),
                d.Groups.Select(g => new PublicGroup(g.Name, g.Platforms, g.ParticipantIds)).ToList(),
                Bracket(d, knockoutMatches.Where(m => m.DivisionId == d.Id).ToList()),
                Prize(d))).ToList(),
            s.Modality == Modality.RealClubs ? null : s.Modality.ToString(),
            s.SquadRules is { IsEmpty: false } q
                ? new PublicSquadRules(q.MaxSquadOverall, q.MaxPlayersAboveOverall, q.AboveOverall, q.Rarity, q.League, q.Nationality, q.FreeText)
                : null,
            Schedule(s),
            s.ClubsRules is { } c
                ? new PublicClubsRules(c.MinOnField, c.MinRoster, c.MaxRoster, c.GoalkeeperRequired, c.TransferWindowStart, c.TransferWindowEnd, c.IndividualStats ? true : null)
                : null)).ToList();

        var current = seasons.FirstOrDefault(s => s.Status is not SeasonStatus.Archived and not SeasonStatus.Finished)?.Id;
        return (new PublicSeasons(PublicSeasons.CurrentSchemaVersion, now, list), current);
    }

    private static PublicSchedule? Schedule(Season s) =>
        s.Modality == Modality.RealClubs && s.EventType == EventType.MultiDay && s.ScheduleOverrides is null
            ? null
            : new PublicSchedule(s.EventType.ToString(), s.Schedule.ToleranceMinutes, s.Schedule.MaxIntervalMinutes, s.Schedule.MatchMinutes, s.Schedule.RosterDeadlineHours,
                s.Schedule.CheckInMinutes > 0 ? s.Schedule.CheckInMinutes : null, s.Schedule.CompetitorResults ? true : null);

    private static PublicPrize? Prize(Division division) =>
        Griffy.Domain.Competition.Engine.PrizeSplit.Calculate(division.Config.EntryFeeCents, division.Registrations.Count) is { } p
            ? new PublicPrize(p.EntryFeeCents, p.TotalCents, p.ChampionCents, p.RunnerUpCents, p.AdministrationCents)
            : null;

    public static List<PublicBracketTie> Bracket(Division division, List<Griffy.Domain.Matches.Match> matches)
    {
        if (division.Bracket.Count == 0)
        {
            return [];
        }

        var legs = Griffy.Application.Matches.KnockoutService.Legs(division.Bracket, matches);
        var states = Griffy.Domain.Competition.Engine.BracketProgress.Resolve(division.Bracket, legs);
        return division.Bracket.OrderBy(t => t.RoundOrder).ThenBy(t => t.Id, StringComparer.Ordinal).Select(t =>
        {
            var state = states[t.Id];
            var played = legs[t.Id].Legs;
            int? Goals(Guid? id) => id is { } who && played.Count > 0
                ? played.Sum(l => l.Home == who ? l.HomeGoals : l.Away == who ? l.AwayGoals : 0)
                : null;
            return new PublicBracketTie(t.Id, t.RoundName, t.RoundOrder, t.Legs, state.Home, state.Away, Goals(state.Home), Goals(state.Away),
                legs[t.Id].ShootoutWinner, state.Winner);
        }).ToList();
    }
}
