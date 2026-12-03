using Griffy.Application.Common;
using Griffy.Domain.Competition;
using Griffy.Domain.Competition.Engine;
using Griffy.Domain.Honours;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Publishing;

/// <summary>
/// Hall of Fame (hall-of-fame.json, PRD §11): rankings summing every game version with the championships that
/// compose each total, the podium of every finished championship and the public history of revoked titles.
/// Contract: packages/contracts (honours schema) and fixtures/hall-of-fame.example.json.
/// </summary>
public sealed record PublicHallOfFame(
    int SchemaVersion,
    DateTimeOffset GeneratedAt,
    int RankingMinimumMatches,
    IReadOnlyList<PublicRanking> Rankings,
    IReadOnlyList<PublicPodium> Podiums,
    IReadOnlyList<PublicRevokedTitle> Revoked)
{
    public const int CurrentSchemaVersion = 1;
    public const string Key = "hall-of-fame.json";
}

public sealed record PublicRanking(string Key, IReadOnlyList<PublicRankingEntry> Entries);

public sealed record PublicRankingEntry(int Position, Guid ParticipantId, decimal Value, IReadOnlyList<int> Tiebreak, IReadOnlyList<PublicRankingPart> Composition);

public sealed record PublicRankingPart(string Label, string Value);

public sealed record PublicPodium(
    string Season,
    string Division,
    string GameVersion,
    string Category,
    int Weight,
    bool HadFinal,
    Guid ChampionId,
    Guid? RunnerUpId,
    Guid? ThirdId,
    string Source,
    string? PublicReason,
    DateTimeOffset RecordedAt);

public sealed record PublicRevokedTitle(string Season, string Division, int Position, Guid ParticipantId, DateTimeOffset RevokedAt, string Reason);

/// <summary>Rivalries (rivalries.json): every pair that met, with the numbers behind each label (PRD §10).</summary>
public sealed record PublicRivalries(int SchemaVersion, DateTimeOffset GeneratedAt, int MinimumMatches, int DominancePercent, IReadOnlyList<PublicRivalry> Rivalries)
{
    public const int CurrentSchemaVersion = 1;
    public const string Key = "rivalries.json";
}

public sealed record PublicScore(int A, int B);

public sealed record PublicScoreCount(int A, int B, int Count);

public sealed record PublicRivalry(
    Guid PlayerA,
    Guid PlayerB,
    int Matches,
    int WinsA,
    int WinsB,
    int Draws,
    int GoalsA,
    int GoalsB,
    IReadOnlyList<PublicScore> Recent,
    PublicScore? BiggestWinA,
    PublicScore? BiggestWinB,
    IReadOnlyList<PublicScoreCount> FrequentScores,
    IReadOnlyList<string> Seasons,
    IReadOnlyList<string> GameVersions,
    string? Label,
    Guid? Dominant);

public static class PublicHonoursBuilder
{
    /// <summary>
    /// Official championships that count for history: real, not archived, not drafts, not friendlies (DP-12). Clubs
    /// championships (team competitors) stay out of the individual history until DP-31 is decided.
    /// </summary>
    private static async Task<List<Season>> CareerSeasonsAsync(IAppDbContext db, bool includeDemo, CancellationToken ct) =>
        await db.Seasons.AsNoTracking()
            .Where(s => (includeDemo || !s.IsDemo) && s.ArchivedAt == null && s.Category != CompetitionCategory.Friendly && s.Modality != Modality.Clubs
                && (s.Status == SeasonStatus.InProgress || s.Status == SeasonStatus.Finished))
            .ToListAsync(ct);

    public static async Task<PublicHallOfFame> BuildHallOfFameAsync(IAppDbContext db, DateTimeOffset now, CancellationToken ct, bool includeDemo = false)
    {
        var settings = await db.LeagueSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Id == LeagueSettings.SingletonId, ct) ?? LeagueSettings.Default();
        var seasons = await CareerSeasonsAsync(db, includeDemo, ct);
        var demoSeasons = await db.Seasons.AsNoTracking()
            .Where(s => (!includeDemo && (s.IsDemo || s.ArchivedAt != null)) || s.Modality == Modality.Clubs) // DP-31: team titles stay out
            .Select(s => s.Id).ToHashSetAsync(ct);
        var demoPeople = includeDemo ? [] : await db.Participants.AsNoTracking().Where(p => p.IsDemo).Select(p => p.Id).ToHashSetAsync(ct);

        var titles = (await db.TitleRecords.AsNoTracking().OrderBy(t => t.RecordedAt).ToListAsync(ct))
            .Where(t => (t.SeasonId is null || !demoSeasons.Contains(t.SeasonId.Value)) && !demoPeople.Contains(t.ParticipantId))
            .ToList();
        var active = titles.Where(t => t.IsActive).ToList();

        var seasonIds = seasons.Select(s => s.Id).ToList();
        var matches = await db.Matches.AsNoTracking().Where(m => seasonIds.Contains(m.SeasonId)).ToListAsync(ct);
        var participations = new List<Participation>();
        foreach (var season in seasons)
        {
            var label = $"{season.Name} · {season.Edition}";
            var stats = StatsCalculator.Players(PublicStatsBuilder.ToStatMatches(season, matches.Where(m => m.SeasonId == season.Id), demoPeople))
                .ToDictionary(p => p.ParticipantId);
            participations.AddRange(season.Divisions.SelectMany(d => d.Registrations)
                .Where(r => !demoPeople.Contains(r.ParticipantId))
                .Select(r => new Participation(r.ParticipantId, label, stats.GetValueOrDefault(r.ParticipantId))));
        }

        var honours = active.Select(t => new Honour(t.ParticipantId, t.SeasonLabel, t.DivisionName, t.Position, t.Weight, t.HadFinal)).ToList();
        var rankings = HallOfFame.Compute(honours, participations, settings.RankingMinimumMatches)
            .Select(r => new PublicRanking(r.Key, r.Entries.Select(e => new PublicRankingEntry(
                e.Position, e.ParticipantId, e.Value, e.Tiebreak, e.Composition.Select(c => new PublicRankingPart(c.SeasonLabel, c.Value)).ToList())).ToList()))
            .ToList();

        var podiums = active
            .GroupBy(t => (t.SeasonLabel, t.DivisionName, t.SeasonId, t.DivisionId))
            .Where(g => g.Any(t => t.Position == 1))
            .Select(g =>
            {
                var first = g.Single(t => t.Position == 1);
                return new PublicPodium(
                    g.Key.SeasonLabel, g.Key.DivisionName, first.GameVersion, first.Category.ToString(), first.Weight, first.HadFinal,
                    first.ParticipantId, g.FirstOrDefault(t => t.Position == 2)?.ParticipantId, g.FirstOrDefault(t => t.Position == 3)?.ParticipantId,
                    first.Source.ToString(), first.PublicReason, first.RecordedAt);
            })
            .OrderByDescending(p => p.RecordedAt)
            .ToList();

        var revoked = titles.Where(t => !t.IsActive)
            .Select(t => new PublicRevokedTitle(t.SeasonLabel, t.DivisionName, t.Position, t.ParticipantId, t.RevokedAt!.Value, t.RevokedReason ?? string.Empty))
            .OrderByDescending(t => t.RevokedAt)
            .ToList();

        return new PublicHallOfFame(PublicHallOfFame.CurrentSchemaVersion, now, settings.RankingMinimumMatches, rankings, podiums, revoked);
    }

    public static async Task<PublicRivalries> BuildRivalriesAsync(IAppDbContext db, DateTimeOffset now, CancellationToken ct, bool includeDemo = false)
    {
        var settings = await db.LeagueSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Id == LeagueSettings.SingletonId, ct) ?? LeagueSettings.Default();
        var seasons = await CareerSeasonsAsync(db, includeDemo, ct);
        var versions = await db.GameVersions.AsNoTracking().ToDictionaryAsync(v => v.Id, v => v.Name, ct);
        var demoPeople = includeDemo ? [] : await db.Participants.AsNoTracking().Where(p => p.IsDemo).Select(p => p.Id).ToHashSetAsync(ct);
        var bySeason = seasons.ToDictionary(s => s.Id);
        var seasonIds = bySeason.Keys.ToList();
        var matches = await db.Matches.AsNoTracking().Where(m => seasonIds.Contains(m.SeasonId)).ToListAsync(ct);

        var games = matches
            .Where(m => m.OfficialResult is { BothLose: false } && !demoPeople.Contains(m.HomeId) && !demoPeople.Contains(m.AwayId))
            .Select(m => new H2HMatch(m.Id, m.HomeId, m.AwayId, m.OfficialResult!.HomeGoals, m.OfficialResult.AwayGoals, m.FirstRecordedAt!.Value,
                m.SeasonId, versions.GetValueOrDefault(bySeason[m.SeasonId].GameVersionId, "?")));

        var rivalries = HeadToHead.Compute(games, settings.RivalryMinimumMatches).Select(r => new PublicRivalry(
            r.PlayerA, r.PlayerB, r.Matches, r.WinsA, r.WinsB, r.Draws, r.GoalsA, r.GoalsB,
            r.Recent.Select(s => new PublicScore(s.GoalsA, s.GoalsB)).ToList(),
            r.BiggestWinA is { } a ? new PublicScore(a.GoalsA, a.GoalsB) : null,
            r.BiggestWinB is { } b ? new PublicScore(b.GoalsA, b.GoalsB) : null,
            r.FrequentScores.Select(f => new PublicScoreCount(f.Score.GoalsA, f.Score.GoalsB, f.Count)).ToList(),
            r.Seasons.Select(id => $"{bySeason[id].Name} · {bySeason[id].Edition}").ToList(),
            r.GameVersions,
            r.Label == RivalryLabel.None ? null : r.Label.ToString(),
            r.Dominant)).ToList();

        return new PublicRivalries(PublicRivalries.CurrentSchemaVersion, now, settings.RivalryMinimumMatches, HeadToHead.DominancePercent, rivalries);
    }
}
